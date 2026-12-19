# Changelog

User-visible changes per release. Pre-1.0: a minor release may break, a patch release never does
([compatibility policy](architecture.md#compatibility-policy)); every breaking change also has a migration note in
[docs/guide.md#upgrading-between-versions](../guide.md#upgrading-between-versions). Release status: [README](../../README.md#what-this-release-does-not-claim).

## Unreleased (0.6.0)

- **Breaking: pluggable client composition.** The IndexedDB replica moved from `Bit.Bsync.Blazor` to the new package
  `Bit.Bsync.Storage.IndexedDb` (`UseIndexedDb`, `AddBrowserSyncCollection` and the IndexedDB stores; the browser's
  attachment storage is in `Bit.Bsync.Attachments.Browser`, below; `BitBsyncBlazor.UseIndexedDb` is `BitBsyncStorageIndexedDb.UseIndexedDb`, and its browser modules are
  `_content/Bit.Bsync.Storage.IndexedDb/bit-bsync-*.js`). `Bit.Bsync.Blazor` keeps the components, the server-connected
  collection and the browser coordination, now independent of the storage and no longer referencing
  `Bit.Bsync.Attachments`: `UseBrowserLifecycle()` (sync when the network returns or the tab is shown) and
  `UseBrowserTabCoordination()` (one tab replicates under a Web Locks lease, tabs share changes over a BroadcastChannel)
  work with `UseBlazeDb`, `UseBsqlite` or a storage of your own, which previously got neither, and so does
  `UseBrowserPersistence(requestOnOpen)` (the origin's storage estimate and persistent storage in `BsyncStatus`, with
  `BsyncBrowserStorage` to ask at a moment of the app's choosing), which replaces the IndexedDB store's own
  `RequestPersistenceAsync`/`EstimateStorageAsync` and fills only what a storage leaves unset. `BsyncIndexedDbReplicaLease`
  is `BsyncBrowserReplicaLease`; lease and channel names are unchanged. `UseIndexedDb(o => ...)` takes
  `BsyncIndexedDbOptions`: `EncryptionKey` (was the parameter), and `TabCoordination`, `Lifecycle` and
  `RequestPersistence` to opt out of what it adds by default (with `RequestPersistence` off it still reports whether
  storage is persistent, without asking); `BsyncBlazeDbOptions.RequestPersistence` does the same for
  BlazeDb (Firefox may prompt for persistence). `BsyncClientBuilder.AddSessionFeature(IBsyncSessionFeature)` adds a
  storage-independent session feature of your own, `RemoveSessionFeature` removes one, and `AllowInWebHost()` (or
  `AddLocalSyncCollection(..., allowInWebHost: true)`) lets a single-user app that hosts its UI on a local web server
  register local replicas. `Bit.Bsync.Storage.Sqlite` no longer references `Bit.Bsync.Attachments`:
  `BsyncSqliteAttachments.OpenAsync(directory, account, http)` is
  `BsyncFileAttachments.OpenAsync(directory, await BsyncSqliteOrchestrationStore.OpenAsync(Path.Combine(directory, "attachments.db"), account), http)`
  in `Bit.Bsync.Attachments`, which takes any orchestration store. A store or cache of your own gets what the built-in
  ones had through internals: `BsyncRecordUpdate<T>.Pure`, `ResultUnused` and `Adopt` are public (read-only), and so are
  `IBsyncPlainBlobCache` and `IBsyncImportStagingCollector`.
- **Breaking: every package is optional.** Offline packages (`BsyncOfflinePackageManager`, manifests, package sets,
  snapshots, readiness and preparation status) moved from `Bit.Bsync.Offline` to `Bit.Bsync.Attachments`, and
  `Bit.Bsync.Offline` no longer references `Bit.Bsync.Attachments`: workflows, read models, background dispatch and the
  diagnostics export need only `Bsync`, and an app that keeps files references `Bit.Bsync.Attachments` itself. Blob
  maintenance reads package manifests directly; the static reader `Bit.Bsync.Offline` registered when it loaded is gone.
  `Bit.Bsync.Server.AspNetCore` no longer references `Bit.Bsync.Attachments` either: `BsyncBlobCodes`,
  `IBsyncMultipartUploadProtocol`, `BsyncMultipartUploadSession`, `BsyncMultipartPartTicket` and
  `BsyncMultipartPartReceipt` moved to `Bsync`, with type forwards in `Bit.Bsync.Attachments`. `Bit.Bsync.Maui`
  references `Bit.Bsync.Attachments` itself. Stored data and the diagnostics report format do not change.
- **Breaking: the browser's attachment storage is its own package.** `BsyncBrowserAttachments`, `BsyncBrowserBlobStore`,
  `BsyncBrowserBlobCacheLock`, `BsyncBrowserBlobEncryption` and `BsyncBrowserStorageEstimate` moved from
  `Bit.Bsync.Storage.IndexedDb` to the new package `Bit.Bsync.Attachments.Browser` (it references `Bit.Bsync.Attachments`
  and `Bit.Bsync.Storage.IndexedDb`), and their browser modules with them: `bit-bsync-blobs.js` and
  `bit-bsync-blob-encryption.js` are under `_content/Bit.Bsync.Attachments.Browser/`, which a PWA caches too.
  `Bit.Bsync.Storage.IndexedDb` no longer references `Bit.Bsync.Attachments`, so an IndexedDB app without files takes
  neither the attachments package nor its scripts. The namespace, stored blobs and database names do not change.
- **Pluggable, and complete per storage.** `UseBrowserPersistence(requestOnOpen)` (Bit.Bsync.Blazor) reports the
  browser's storage estimate and persistent storage for any replica storage and fills only what the storage leaves unset;
  `BsyncBrowserStorage` asks at a moment of the app's choosing. `UseIndexedDb` adds it (its `RequestPersistence` picks
  the mode), so `BsyncIndexedDbLocalStore.RequestPersistenceAsync`/`EstimateStorageAsync` are gone.
  `UseBrowserTabCoordination()` keeps a lease and channel the storage set itself. BlazeDb: `BsyncBlazeDbOrchestrationStore`
  and `AddBsyncOrchestrationTables()` keep orchestration metadata (attachments, offline packages, workflows, read models,
  the account catalog) in a BlazeDb database (table `bsync_orchestration`); `BsyncBlazeDbOptions.MultiTab` lets every
  browser tab use an account's replica (the tab holding BlazeDb's writer lock replicates and applies the others' writes
  when the rows they read are unchanged; another takes over when it closes). Server: `BsyncServerCollection<T>.Storage`
  keeps one collection's feeds elsewhere (`BsyncInMemoryServerStorage`, `BitBsyncServerPostgreSql.CreateStorage`,
  `BitBsyncServerSqlServer.CreateStorage`), `DecorateAuthority` wraps a collection's authority once for the endpoints,
  the container and retention alike, `BsyncEndpointOptions.Hints`/`PullBatches`/`PushBatches`/`PullStream` leave optional
  routes out (clients fall back), PostgreSQL's `NotifyChannel`/`CrossInstanceHints` choose or turn off `LISTEN`/`NOTIFY`,
  and SQL Server takes a connection factory (`CreateConnection`, `UseSqlServer(sp => new SqlConnection(...))`, and
  constructors of the replica audit, outboxes and change-tracking capture) for Entra ID tokens or a `SqlCredential`.
  Attachments: `BsyncAttachments.MaintainPinsAsync` releases the pins of imports no document references any more (a
  discarded draft, a crash before the save), and a file known to be on the server is trusted for
  `UploadConfirmationValidity` only, then confirmed again, so a file the server collected meanwhile is uploaded again
  instead of a document being pushed that names it. A blob cache of your own gets what the built-in ones had through
  concrete-type checks: `IBsyncRetiredContentCollector` (retired bytes reclaimed), `IBsyncBlobStorageOverhead` (stored
  overhead reserved) and `IBsyncBlobCacheRotation` (`RotateEncryptionAsync`, now also over
  `BsyncChunkedEncryptedBlobCache`). `IBsyncBlobTransport` replaces HTTP for blob transfer (`BsyncBlobTransferManager`,
  `BsyncAttachments`, `BsyncFileAttachments.OpenAsync` and `BsyncBrowserAttachments.OpenAsync` take one; a
  `BsyncTransportException` maps as HTTP statuses do); `BsyncAttachments.Transfer` throws for a custom transport, use
  `Transport`.
- **Fixed: browser attachments in WebKit.** A chunked file of 1 MiB or more read back short (`EndOfStreamException`)
  in Safari/WebKit: WebKit frees the data of a Blob read from IndexedDB, and of an object stored from the Blob of its
  partial pieces, once another Blob sharing that data is garbage-collected. The browser blob store now keeps one Blob
  handle per stored object for as long as the page reads it (the Blob it stored, after a verified commit) and drops it
  when the object is removed or the store cleared; the handles hold no bytes in memory. The browser chunk
  qualification counts only unbounded cursors over the payload store as inventory scans, so the bounded cursor that
  completes a chunk from its partial pieces no longer fails it.
- **Fixed: a pooled EF Core context kept a connection open after a caller's transaction.** The EF Core authority moves a
  context of the factory to the caller's connection for a write in the caller's transaction and back afterwards; a
  context configured with a connection string came back not owning the connection it then created, so disposing it or
  returning it to its pool never closed that connection, and every pooled context that had served a caller's
  transaction held one open for good. It owns it again, as before the move.
- **Fixed: the browser storage estimate in Native AOT apps.** `BsyncBrowserStorage.EstimateAsync` and
  `BsyncBrowserBlobStore.EstimateStorageAsync` read their JS result as a `JsonElement` instead of `long[]`, whose
  converter reflection-based System.Text.Json cannot build in a Native AOT app.
- **Breaking (preparing the move into bitplatform, [port plan](bitplatform-port-plan.md)):** every type is in the
  namespace `Bit.Bsync` and starts with `Bsync` (`SyncSession` is `BsyncSession`, `ISyncCollection<T>` is
  `IBsyncCollection<T>`, `Checkpoint` is `BsyncCheckpoint`; the full table is [docs/bitplatform-rename-map.md](bitplatform-rename-map.md)).
  Registration moved to `BitBsync.AddBitBsyncServices` (was `AddBsync`), `BitBsyncServer.AddBitBsyncServerServices`
  (was `AddBsyncServer`) and `BitBsyncServerAspNetCore.MapBitBsync`, `MapBitBsyncCollection(s)`, `MapBitBsyncAdmin`,
  `MapBitBsyncBlobs`, `MapBitBsyncMultipartUploads` and `AddBitBsyncWorkflowWorker`. Source-generated JSON metadata
  properties follow the type names (`Default.BsyncPullRequest`). The `[BsyncDocument]`, `[BsyncIndexed]`,
  `[BsyncMergeAsSet]` and `[BsyncMergeAsCounter]` attributes replace the `Sync...` ones; generated members keep their
  names. Stored data, the wire protocol and telemetry names are unchanged: existing replicas, servers and dashboards
  keep working.
- **Breaking:** the conformance kit is the package `Bsync.Testing` (it was part of `Bsync`).
- **Extension points (port plan, "extension points"):** `BsyncReplicaStorage` is the base class for a client store of your
  own: implement `IBsyncReplicaStore<T>` (the store contract plus `GetReplicaIdentityAsync`) and `OpenStoreAsync`, and
  optionally deletion, persistence reporting (`CreateReplicaAsync`) and a lease or peer channel (`ConfigureSession`); the
  base class uses the replica's incarnation as its node id and disposes a store it could not complete. The IndexedDB,
  SQLite and Bsqlite storages are built on it, unchanged in behaviour, and their stores implement `IBsyncReplicaStore<T>`.
  `BsyncClientBuilder.UseTransport(IBsyncClientTransport)` replicates through a transport of your own (an in-process
  authority, another protocol) instead of `UseHttp`. [docs/extending.md](../extending.md) describes every extension point,
  the suite that proves it and its pitfalls.
- **BlazeDb store (O19):** new package `Bit.Bsync.Storage.BlazeDb`. `bsync.UseBlazeDb(...)` keeps each account's replicas
  in a Bit.BlazeDb database of their own (`bsync_records`, `bsync_index`, `bsync_meta`): OPFS, or IndexedDB where OPFS
  cannot be written, in the browser, files under a directory elsewhere, in memory for tests, optionally encrypted at rest
  with BlazeDb's AES-GCM storage. Every write waits for BlazeDb's flush before it is acknowledged, and a write whose flush
  fails is taken back (`BsyncBlazeDbDurability.Background` acknowledges at the in-memory commit). One tab or process holds
  an account's replica at a time (BlazeDb's single writer); another gets `BsyncLocalStoreUnavailableException`
  (`blocked`) after `LockTimeout`. `BsyncBlazeDbLocalStore<T>` and `AddBsyncReplicaTables()` keep replicas in a BlazeDb
  database the app opens itself.
- **Packages target `net11.0` and `net10.0`.** Dependencies take the matching 10.x or 11.x line. Encrypted SQLite works
  on both: the SQLCipher bundle (`SQLitePCLRaw.bundle_e_sqlcipher` 2.1.11) is tested with SQLitePCLRaw 2.x on `net10.0`
  and with the 3.x core that Microsoft.Data.Sqlite 11 brings on `net11.0`.
- **`Bsync.Maui` ships its platform builds** (`net10.0`/`net11.0` for Android, iOS and Mac Catalyst) next to the
  platform-neutral ones; the Android floor is API 24. On iOS and Mac Catalyst 27 the processing task is submitted with
  the completion-handler API.
- **Fix (Android, found on the emulator, O17):** a long-running (`ForegroundNotification`, priority 1 or more) run that
  Android 12 and later refused a foreground service, for example a retry after its backoff while the app is in the
  background, threw from `BsyncSyncWorker`, and WorkManager then marked the account's unique work failed and never retried
  it; only the next foreground reconciliation recovered the request. The worker now runs it as ordinary work with the
  25-second budget, and returns retry instead of throwing for any other error too.
- **Fix (Android, .NET MAUI 10):** `Bit.Bsync.Maui` for `net10.0-android` references WorkManager 2.10.3 (was 2.11.2.1),
  whose AndroidX Lifecycle 2.9.2 is the line .NET MAUI 10 pins; 2.11 made a MAUI 10 app resolve Lifecycle 2.11 under
  MAUI's 2.9 bindings (NU1608, an error with warnings as errors). `net11.0-android` keeps 2.11.2.1 (MAUI 11 is on
  Lifecycle 2.11).
- **Native background sync in a MAUI app (O17):** the MAUI sample targets Android, iOS and Mac Catalyst besides Windows
  and wires background sync into its own startup (`NotesBackgroundSync`, `MainApplication.OnCreate`,
  `AppDelegate.FinishedLaunching`); [the recipe](../guide.md#background-sync-in-an-existing-maui-app). WorkManager
  background sync is qualified on the Android emulator (API 36); physical devices, iOS and Mac Catalyst are not.
- **Browser modules** are TypeScript compiled to `_content/Bsync.Blazor/bit-bsync-*.js` (minified in Release).
- **Generator:** built against Roslyn 4.8, with analyzer release tracking for BSYNC001 to BSYNC005.
- **Tests:** MSTest replaces xunit.
- **Fix (SQLite replicas):** deleting an account's replica registered with `UseSqlite` (sign-out on a shared device)
  closed every SQLite connection of the process (`SqliteConnection.ClearAllPools`), including those other replicas and the
  application's own SQLite or EF Core work were using at that moment, which could fail them mid-transaction ("cannot start
  a transaction within a transaction", a disposed `sqlite3` handle). It now closes only that file's pooled connections.
- **Fix (SQLite stores):** a pooled connection that went back to the pool with a transaction still open (raw `BEGIN` on
  a connection with the same connection string) made the store's next write fail. The store now rolls back such an
  orphaned transaction when it takes the connection from the pool.
- **Fix (Retry-After):** a server's `Retry-After` now counts from the server's answer; the time spent publishing the
  offline status (which reads the local store) was added on top of it.
- **Fix (macOS, iOS, Mac Catalyst):** reclaiming a retired blob file that a reader still holds is deferred to the next
  collection, as on Windows and Linux, instead of failing the import, repair or collection with an `IOException`.
- **Hardening (CodeQL path injection):** `BsyncFileSystemBlobStore` accepts only lowercase hexadecimal SHA-256 hashes and
  upload keys of letters, digits, `-` and `_`, and refuses any path that would leave its directory (`ArgumentException`).
  The blob routes already refused malformed hashes with `400`; they now pass only the checked hash on.
- **Attachments on the application's blob storage (O15):** `BsyncStagedBlobStore` (new, `Bit.Bsync.Server.AspNetCore`) is
  the base of an `IBsyncBlobStore` over an object store that cannot append (S3, Azure Blob Storage, FluentStorage): uploads
  in progress are staged in a `BsyncFileSystemBlobStore`, and a verified upload is written to the store once, under the
  upload's lock and from a read no concurrent append can change, with the completion record of A13. A derived store
  implements `WriteAsync`, `ExistsAsync`, `OpenReadAsync`, `ListAsync` and `DeleteAsync`, naming objects with the validated
  `ObjectKey`. The new Attachments sample's `FluentStorageBlobStore` is such an adapter for any FluentStorage `IStore`
  ([recipe](../guide.md#attachments-on-fluentstorage-s3-azure-blob-local)). `IBsyncBlobStore.OpenReadAsync` now documents
  that only a seekable stream lets proxied downloads resume.
- **Guid keys (O4):** `BsyncEntitySet.GuidFormat` (`"N"`, the default, or `"D"`) is the one string form of a Guid key
  in both directions; a replica write with another form is refused as `invalid-document`, so a row never appears under
  two ids. `BsyncIds.NewGuid(format)` creates a time-ordered (version 7) id offline.
- **The application's own columns (O5):** `BsyncEntitySet.IgnoredMembers` names members the application maintains
  itself (a tenant id, audit timestamps); concurrency tokens and store-generated values are read but never written from
  a document, and a document's `UpdatedAt` is never copied onto an entity.
- **JSON from the application's options (O6):** client and server `AddCollection` overloads take a
  `JsonSerializerOptions` whose resolver chain provides the document and the four protocol types, for applications that
  combine several source-generated contexts.
- **User- and tenant-scoped collections in one app (O7):** a client collection names its server route prefix
  (`AddCollection(..., routePrefix: "api/v1/sync/user")`), so collections mapped with different `ResolveScope`s in their own
  route groups work side by side; `BsyncServerCollections.TryGet<T>` and `BsyncCollectionGroupBuilder.Add<T>(name)`
  reuse registered collections.
- **Inside an application's pipeline (O9):** tests cover a versioned prefix, policies on the route group and an
  application `HttpClient` whose handler refreshes credentials after a 401 and sends the request again.
- **EF Core authority (O1):** `bsync.UseEntityFrameworkCore<TContext>()` keeps the feeds in the application's own
  `DbContext`, so any relational EF Core provider can hold them (SQLite, SQL Server, PostgreSQL; MySQL untested).
  `modelBuilder.AddBitBsync()` adds the `bs_*` tables to the model, so the application's migrations create them; the
  authority never runs DDL and refuses to start without them. It passes every authority conformance case on EF Core
  SQLite. Its tables have their own layout: do not point it at a database schema the PostgreSQL or SQL Server authority
  uses. On SQLite all feeds share one writer; other processes' commits are found by polling (`CommitPollInterval`).
- **Publishing on plain `SaveChangesAsync` (O3):** `BsyncPublishingInterceptor` publishes the application's EF changes to
  mapped entity sets in the save's transaction. Replicated writes and `SaveChangesAndPublishAsync` are not published
  twice; a synchronous `SaveChanges` of a published row throws.
- **Schema through migrations (O2):** `BitBsyncServerPostgreSql.GetSchemaScript(fromVersion)` and
  `BitBsyncServerSqlServer.GetSchemaScript(schema, fromVersion)` return the statements that create or upgrade the
  authority's tables, for `migrationBuilder.Sql(...)`; with `UsePostgreSql(..., createSchema: false)` /
  `UseSqlServer(..., createSchema: false)` (or `CreateSchema = false` on the options) the authority only checks the
  schema version and refuses a missing or older one. **Breaking (binary):** `UsePostgreSql` and `UseSqlServer` gain the
  optional parameter; recompile callers.
- **AOT (K4):** `Bit.Bsync.Server.PostgreSql` and `Bit.Bsync.Server.SqlServer` are marked AOT-compatible (no trim or AOT
  warnings); `Bit.Bsync.Server.EntityFrameworkCore` is not, because it maps entities by reflection over the EF model.
- **Breaking (security, plan item A1):** every sync, hint, pull-batch and blob route now fails closed.
  `SyncEndpointOptions.ResolveScope` is required (there is no `"default"` scope any more), and anonymous callers get
  `401 unauthorized` unless `AllowAnonymous = true`, whether or not an authorization policy is put on the route group.
  `SyncEndpointOptions.SharedScope(...)` puts every caller in one scope and logs a warning when routes are mapped.
- **Fix (A2):** after `PostgreSqlSyncAuthority.BeginNewEpochAsync(versionFloor)`, feeds created later start above the
  floor too (stored as `version_floor` in `bs_meta`), so a feed missing from the restored backup no longer reissues
  versions from 1. New authority conformance case for every provider; the in-memory test driver had the same gap.
- **Pull batches (A6):** a batch that names a collection twice or has more parts than the group maps is refused with
  `400 invalid-request`; at most `SyncEndpointOptions.MaxConcurrentBatchPulls` (default 4) parts are pulled at a time,
  and parts are streamed in request order instead of buffering the whole response.
- **Blob routes (A12):** every answer carries `X-Content-Type-Options: nosniff`, downloads are
  `Content-Disposition: attachment`, and `HttpBlobTransfer` sends `Bsync-Protocol: 1` (not on redirectable plain reads).
  `SyncBlobEndpointOptions.RequireProtocolHeader` (off by default while pre-0.6 clients exist) refuses requests without it,
  so cookie-authenticated browsers are always CORS-preflighted. Another protocol version is refused with `upgrade-required`.
- **Blob finish is retry-safe (A13):** `FileSystemBlobStore` keeps a completion marker from hash verification until access
  is recorded, so a finish repeated after a fault succeeds without a new upload. New default interface members
  `IBlobStore.GetCompletedSizeAsync`/`ForgetCompletedAsync`; stores without them restart the upload. A finish for an
  upload the server no longer holds now answers `complete: false, received: 0` (restart) instead of `422`, which clients
  treated as corruption.
- **Chunked encrypted blobs (A9, experimental format v2):** manifests are sealed for their role and length (sealing 2),
  and completing an upload reseals the manifest as complete, so a captured partial manifest can no longer authenticate as
  a truncated object. Manifests written before 0.6.0 stay readable; the first `OpenReadAsync` verifies the whole hash and
  reseals them (one full read). Reading a chunked object sequentially to its end now also checks its SHA-256.
- **SQLCipher keys are no longer kept process-wide (A10):** connection strings carry no key; each physical connection is
  keyed with `PRAGMA key`, and pooled connections are reused only for the same key. `SqliteStorePool.Release` and
  `DeleteDatabaseAsync` forget the file's pools. Opening with a key on the plain SQLite bundle fails as before.
- **Encrypting in place is crash-safe (A11):** `SqliteEncryption.EncryptAsync` folds and deletes the plain write-ahead log
  before replacing the file (a kill can no longer leave an encrypted database beside a plain log) and closes only that
  file's pooled connections instead of every pool in the process. New SQLCipher process-kill tests.
- **Browser lease (A7):** cancelling `IndexedDbReplicaLease.TryAcquireAsync` no longer leaks a lock the browser granted
  meanwhile (it is released before `OperationCanceledException`), and a refused Web Locks request fails as `unavailable`
  instead of never completing.
- **Encrypted IndexedDB (A8):** a plain value in an encrypted replica is refused (`key`) instead of being read, so a forged
  value can no longer bypass the record and field binding. Opening a plain replica, or one encrypted before 0.6.0, with a
  key seals every plain value in place first. **Breaking (binary):** `AddBrowserSyncCollection` gains an optional
  `encryptionKey` parameter; recompile callers.
- **IndexedDB key rotation (A15):** `IndexedDbEncryption.RotateKeyAsync(js, database, currentKey, newKey)` re-encrypts
  every document page by page. An interrupted rotation blocks normal opens until it runs again with the same keys and
  resumes; stores opened before the rotation can no longer write (`key`) and must reopen with the new key.
- **Downloads append whole chunks (B1):** `HttpBlobTransfer` reads until a full `ChunkSize` arrived before appending,
  instead of one append (and one durable write) per socket read; bytes received before a failure are still kept.
- **Large direct uploads are resumable (B3):** content above `HttpBlobTransferOptions.MaxDirectUploadBytes` (default
  8 MiB) is uploaded in chunks through the server instead of one presigned `PUT` that restarted from zero whenever the
  transfer manager's attempt budget interrupted it.
- **Finished downloads release their pin (B4):** a completed download job no longer keeps its content pinned unless it
  was queued with `EnqueueAsync(..., keepOffline: true)`; `ReconcilePinsAsync` does not pin it again; drains remove
  complete and canceled jobs older than `BlobTransferManagerOptions.TerminalJobRetention` (default seven days). New
  `BlobTransferJob.FinishedUtc` and `KeepOffline`. **Behavior change:** code that relied on a finished download staying
  pinned must pass `keepOffline: true` or pin the content itself.
- **Breaking (D1): attachments and offline orchestration moved out of the core package.** `Bsync` keeps the protocol,
  engine, client and server APIs (213 public types, from 288). The `Bsync.Blobs` types, account maintenance and
  composition and `ProtectedOrchestrationStore` are now in the new package **`Bsync.Attachments`**; offline packages,
  `RecoverableWorkflow`, `LocalReadModel`, `BackgroundWorkDispatcher` and `OfflineDiagnosticExport` are in the new package
  **`Bsync.Offline`**. Namespaces are unchanged: reference the package and rebuild. `Bsync.Blazor`, `Bsync.Storage.Sqlite`
  and `Bsync.Server.AspNetCore` bring `Bsync.Attachments` along. `OfflineDiagnosticExport.ReadJson` is now
  `OfflineDiagnosticReport.ReadJson` (in the core) (ADR-051).
- **Browser storage evaluation (E2):** `src/Tools/Bsync.BrowserStorageEvaluation` measures IndexedDB against SQLite-WASM
  on OPFS in a worker for the store's access patterns in Chromium, Firefox and WebKit. IndexedDB was faster in every
  one, so it stays the browser store (ADR-050).
- **Faster IndexedDB reads (P9):** `QueryAsync`, `QueryPageAsync` and index queries get the stored documents as one
  UTF-8 JSON array (a byte array across interop) and parse it in one pass, instead of a JSON string holding a JSON string
  per document. At 100,000 documents of 2 KiB a full scan takes 3.3 s in Chromium and 4.1 s in Firefox and a first page
  27 ms and 4 ms; the browser suite asserts budgets for both (guide, browser budgets).
- **Sync rules (C1):** declarative partial replication. `new SyncRules<T>().Add("project", t => t.ProjectId, (caller, id) =>
  IsMember(caller, id)).AddForCaller("mine", t => t.AssigneeId, caller => caller.UserId)`, set as `Rules` on the
  in-memory, PostgreSQL or SQL Server authority (or `AddCollection(..., configure: c => c with { Rules = rules })`), puts
  each document into membership buckets at write time. Replicas subscribe on demand with the injected
  `SyncSubscriptions<T>` (`Subscribe("project", id)`, `Unsubscribe`, `Set`); new subscriptions download, dropped ones
  evict what no other subscription holds, and refused ones are reported in `Refused`. Protocol: `PullRequest.Subscription`,
  `Also`, `Leaving` and feature `rules`. Writes need a bucket the caller may hold (ADR-049).
- **`Bsync.Maui` package (E4, Build-only):** the native background runtime moves from the samples into a package:
  `BackgroundSyncRuntime` (was the sample's `NativeBackgroundRuntime`), `WorkManagerScheduler` and `BsyncSyncWorker`
  (was `AndroidBackgroundScheduler`/`AccountSyncWorker`; new Java name `dev.bsync.maui.BsyncSyncWorker`), with
  long-running `dataSync` foreground work for transfers (`ForegroundNotification`, `ForegroundBudget`),
  `ProcessingTaskScheduler` for iOS and Mac Catalyst (was `IosBackgroundScheduler`), `UrlSessionBackgroundDownloads`
  (was `IosBackgroundDownloads`) with `BackgroundDownloadInbox`, and `SecureStorageLocalKeys` (was the MAUI sample's
  `ProtectedLocalKeys`, same storage names) with `ProvisionAsync`. A locked device defers work everywhere. It builds for
  `net10.0` by default and for Android, iOS and Mac Catalyst with `-p:BsyncMauiPlatforms=true`; device behavior is not
  yet qualified (E6, R7) (ADR-048).
- **EF Core integration (D9):** new package `Bsync.Server.EntityFrameworkCore`. `SyncEntitySet<TDocument, TEntity>` maps
  an EF entity set to a sync collection (primary key as document id, members by name from the EF model, a scope column);
  `collection.WithEntityFramework(connection => new AppDb(...), set)` applies replicated writes to the rows in the sync
  transaction, and `db.SaveChangesAndPublishAsync(SyncProjection.For(set, authority))` publishes the application's own
  adds, changes and deletes in the same transaction as `SaveChanges`. Verified on PostgreSQL and SQL Server (ADR-047).
- **Source generator (D4):** the `Bsync` package now includes an incremental generator. A `[SyncDocument]` partial class
  (deriving from the new `SyncEntity` base class, or declaring `Id`, `UpdatedAt` and `Deleted`) gets `SyncClone` (a copy
  without reflection or JSON), `SyncIndexes` from `[SyncIndexed]` properties, `SyncMergeOptions` from `[SyncMergeAsSet]`
  and `[SyncMergeAsCounter]`, and typed `AddXxx()` registrations for `AddBsync` and `AddBsyncServer` bound to the JSON
  context that serializes the class. Diagnostics `BSYNC001`–`BSYNC005` explain what it cannot generate (ADR-046).
- **Live page stream (C2):** a group of collections (`MapSyncCollections`, `MapBsync`) also serves `POST {prefix}/stream`
  (feature `pull-stream`, protocol §8): one Server-Sent Events connection per account that carries pull pages, not
  only hints, from checkpoints the client names, continuing after every commit in the caller's scope. Transports that
  share an `HttpPullBatch` (`AddBsync` with more than one collection) listen on that one connection and answer their
  next pull from the delivered page, so a change reaches a live client without a pull request. Older servers and
  single collections keep their hint streams. New `HttpPullBatch.StreamRequests`, `StreamedPages` and `PageLifetime`,
  `SyncFeatures.PullStream` (ADR-045).
- **Fix: lost bytes under a stale size record are downloaded again:** when a cache still reports a size for content
  whose bytes are gone (the browser store keeps sizes in a separate object store), `HttpBlobTransfer.DownloadAsync`
  now treats the content as missing and downloads it, instead of throwing `BlobCorruptedException` and leaving the
  package repair in `RecoveryRequired`. Readable bytes that fail verification are still retained for explicit repair.
- **Transfer jobs recover by themselves (B5):** a locked key defers a job with backoff (`WaitingForConnectivity`,
  `key-locked`) instead of failing it for good; an unexpected exception is recorded on its job (`unexpected-error`,
  retried with backoff, failed after five attempts) instead of leaving it `Running` and making `DrainAsync` throw. New
  `BlobTransferManager.ListAsync(state)` and `ResumeCredentialWaitsAsync()` (call it after the host renewed credentials).
- **Set-based pushes on both database authorities (P1, ADR-042):** a push locks its feed and loads every receipt,
  document and access row in one round trip, decides in memory and writes every row in a second (PostgreSQL `unnest`,
  SQL Server table-valued parameters), so the feed lock is held for a fixed number of round trips instead of four to
  seven per operation. Both take a `LockTimeout` (default 10 s; PostgreSQL also a `StatementTimeout`, default 30 s);
  a push that waits longer is answered `unavailable`. PostgreSQL sends `NOTIFY` after the commit, coalesced per scope,
  instead of inside the transaction (which serialized commits across all feeds). Run
  `Bsync.Benchmarks throughput …` and `server-alloc …` for the numbers on your hardware.
- **PostgreSQL write handler and caller transactions (D8, O5):** `PostgreSqlSyncAuthorityOptions.WriteHandler` takes the
  same `ISyncWriteHandler<T>` as SQL Server (savepoint per operation and per dependency group),
  `PushAsync(context, request, transaction)` enlists in a caller's READ COMMITTED transaction, and
  `AcquirePublicationLockAsync(scope, transaction)` takes the feed lock before domain rows, as on SQL Server.
- **Bounded pull pages and document size (P2):** pull pages end at `MaxPageBytes` (default 16 MiB of document JSON;
  `hasMore` is set and at least one change is always returned), and a pushed document larger than `MaxDocumentBytes`
  (default 4 MiB) is rejected with `payload-too-large`, which the replica parks. The in-memory server has both as opt-in
  options; the conformance suite checks them on every authority.
- **Devtools (O3):** `SyncDiagnosticsPanel<T>` shows a collection's status, storage and issues with their actions, and
  `OfflineDiagnosticReportView` shows a report from `OfflineDiagnosticExport` (read back with `ReadJson`).
- **Operator API (O2):** `app.MapBsyncAdmin(audit)` serves `GET sync/admin/collections` (per scope: head, retention
  horizon, kept accepted, conflict and rejection receipts), `POST sync/admin/epoch` (new epoch after a restore) and the
  replica audit, including replicas that stopped syncing (`ISyncReplicaAudit.GetQuietAsync`). Authorities implement the
  new `ISyncAdministration`. Put an operator authorization policy on the returned group.
- **Data migrations (C5):** a server describes a collection's schema history with `SyncSchemaMigrations` (JSON
  `Up`/`Down` steps; `SyncSchemaMigration.KeepingUnknown` for added or renamed members) in
  `SyncEndpointOptions.Migrations`. Clients of an older schema then read documents in their shape, and their writes
  keep the stored members they do not know (I17). On the device, `SyncOptions.Upgrade` brings documents an older app
  stored to the current shape on read and before they are pushed, and `SyncEngine.UpgradeStoredAsync` rewrites the
  store in pages.
- **Batched pushes (C3):** a collection group (`MapSyncCollections`, `MapBsync`) accepts the pushes of several
  collections in one request (`POST {prefix}/push`, feature `push-batch`), each decided as by its own endpoint.
  `HttpPullBatch` now batches pushes as well as pulls; `AddBsync` shares one per account when it registers several
  collections.
- **Attachments facade (D7):** `Attachments` puts the managed cache, durable transfer jobs and HTTP transfer behind
  one object: `ImportAsync` (pinned until the document is accepted), `ReadyToPush<T>` (a document waits until the server
  holds its files), `EnsureLocalAsync`/`OpenAsync`, `ReleaseAcceptedAsync` and `RunMaintenanceAsync(budget)`.
  `BrowserAttachments.OpenAsync` and `SqliteAttachments.OpenAsync` open it per account.
- **Live queries and Blazor components (D5, D6):** `ISyncCollection.Subscribe(Action<SyncChange>)` reports the ids of
  changed documents (`SyncChange.Unknown` when not known) and `LiveQuery<T>` keeps a query's results current, re-running
  only when a change can affect them. `Bsync.Blazor.Components` adds `LiveQueryView<T>` (with a prerender hand-off so
  Auto mode does not fetch twice or flash empty), `SyncStatusProvider<T>` (cascading `SyncStatus`) and
  `SyncIssueList<T>` (conflicts and rejections with their actions).
- **One builder per side (D2, D3):** clients register everything with
  `services.AddBsync(b => b.UseHttp(url).UseIndexedDb().AddCollection<Note>("notes", json))` (`UseSqlite(folder)` on
  native hosts, `UseInMemory()` in tests); servers with
  `services.AddBsyncServer(b => b.UsePostgreSql(dataSource).AddCollection<Note>("notes", json))` and
  `app.MapBsync(resolveScope)`, which fails closed. The constructors and `Add…SyncCollection` methods remain.
- **Documentation reset (D10):** a [getting started](../getting-started.md) page per host, a
  [concepts](../concepts.md) page, and a README reduced to a landing page.
- **Restore drills in CI (O6):** PostgreSQL (`pg_dump`/`pg_restore`) and SQL Server (`BACKUP`/`RESTORE`) drills run the
  documented restore procedure end to end; documentation rate-limit recipes per tenant and per user (O4).
- **Sync moves to a visible tab (E1):** a session told it is shown (`SyncSession.ReportVisibility`, reported by the
  browser registration) asks a hidden lease holder to hand over the replication lease, so syncing runs in a tab the
  browser does not throttle. New peer signals `Visible` and `Released`.
- **Storage pressure in the status (E3):** `SyncStatus.Storage` carries the browser's storage estimate and
  `SyncStatus.StorageNearlyFull` warns at `StorageWarningFraction` (80 %) of the quota; after a refusal the session asks
  again for persistent storage every `PersistenceRetryInterval` (one hour). `LocalReplica.EstimateStorage` and
  `RequestPersistence` let other hosts provide the same.
- **Per-context encryption subkeys (B12, ADR-044):** `PlatformBlobEncryption` and `BrowserBlobEncryption` seal every
  envelope with a key derived by HKDF-SHA256 from the key and the envelope's associated data, so the random-nonce limit
  applies per object, chunk or record instead of per key, and no invocation ledger is needed. The envelope format is
  unchanged; envelopes written before still open. `IEncryptionUsageBudget`, `OrchestrationEncryptionUsageBudget` and
  `BudgetedBlobEncryption` are obsolete. `BlobEncryption.DeriveEnvelopeKey` exposes the derivation for independent
  implementations.
- **One interop call per IndexedDB write (P10):** the IndexedDB store keeps the stamped records it last read or wrote,
  so a local write is one `commit` call instead of a read, a commit and a count: the commit returns the new stamps and
  the dirty count from its own transaction, and a record another tab changed meanwhile is answered with its current
  state for an immediate retry.
- **Blazor Server ordered queries without a scan limit (P15):** `ServerSyncCollection` evaluates a custom order or an
  index range in one streaming pass that keeps only `Skip + Limit` documents, so it no longer throws above 10,000
  documents and its memory is bounded by the page. `ServerSyncCollection.ScanLimit` is obsolete.
- **Server telemetry (O1):** the database authorities record `bsync.authority.push.lock_wait` (feed contention) and
  `bsync.authority.pull.versions_behind` (replication lag), and the endpoints count `bsync.server.push.repeated_unavailable`
  and log `SyncPushRepeatedlyUnavailable` when a replica keeps resending a push that fails with 503.
- **Hints per principal (P3):** with read membership, a commit names the principals whose access changed
  (`AuthorityCommit.Principals`) and a hint stream wakes only for its own principal (`ISyncCommitNotifier.HintPrincipal`),
  so a commit no longer wakes, or tells, every client of the tenant. Measured with 10,000 SSE streams (`hints 10000`).
- **Commit hints (P3, P7):** SQL Server polling reads only the feeds whose new `rowversion` changed (below
  `MIN_ACTIVE_ROWVERSION()`), not every feed head. PostgreSQL publications in a caller transaction now hint on the same
  instance once that transaction commits, `PostgreSqlSyncAuthority.NotifyCommitted` exists, and the listener restarts
  and logs (new `Logger` option) on any fault. A subscriber that throws no longer stops other subscribers, the listener
  or the poller (both authorities; SQL Server also has a `Logger` option).
- **Durable retention (P4, C10, ADR-043):** PostgreSQL and SQL Server implement the new `ISyncRetentionState`: head
  samples live in the database (purging survives restarts and needs no memory per scope), receipts of every kind are
  purged by age, and a database lock lets one instance at a time purge a collection. `SyncRetention` uses it
  automatically.
- **Leaner storage (P5, P6):** an accepted receipt no longer stores a copy of a document stored exactly as submitted
  (the replayed request carries it); revoked access rows at or below the retention horizon are purged with the
  tombstones; PostgreSQL keys every table by an integer feed id instead of repeating collection and scope text
  (schema 3), serializes each pushed document once, reads the epoch inside the pull's own transaction on one
  connection, and swaps a new epoch in one step.
- **Reader changes can be authorized; unreadable documents reveal nothing but `forbidden` (A5):** the three authorities
  take a new optional `CanChangeReaders` hook. With read membership, it receives a `SyncReaderChange` (the operation,
  the stored document, the readers before the write and the readers the submitted document would grant) whenever a
  write would change who may read a document, and a refusal rejects the operation with `forbidden`. Without the hook,
  every current reader may still change the readers. All three authorities now check in one order: clock skew,
  retention horizon, read membership, the stored document, `CanWrite`, the reader change, `Validator`, the base
  version. A caller that may not read an existing document therefore gets a plain `forbidden` whatever the operation's
  base or content, never a conflict, a validator code or a hook failure. In-memory and PostgreSQL used to run
  `CanWrite` (and in-memory also `Validator`) for such callers; now they don't. A `Readers` callback that throws
  rejects its operation with `server-error`.
- **Handing a document away ends clean (A4):** a push request may now carry `features`; a replica that sends `removals`
  gets a write that removes its own read access answered `accepted` with the version and without a document, and drops
  its copy (a later local edit is hidden and parked, like a pulled removal). Replicas that do not send the feature get
  `rejected`/`forbidden` as before. All three authorities implement it.
- **Deterministic failures reject one operation (A3):** when a `Validator`, a `CanWrite` hook or a write handler throws,
  or the stored version of the document cannot be deserialized, that operation is rejected with `server-error` or
  `invalid-document` (new `PushErrorCodes`) and the rest of the batch commits. SQL Server rolls the handler's writes
  back to the operation's savepoint. Before, the whole push failed with a retryable 503 and the replica resent the same
  batch forever. Database, I/O and timeout failures still answer 503. Failures are counted in
  `bsync.authority.operation_failures` and recorded on the current activity. A handler that should be retried must
  throw an infrastructure exception or return `RetryLater`.
- **Tasks sample releases attachment pins (B4):** once the server accepted a task, its attachments are unpinned, so the
  cache can evict them under pressure and download them again on demand.
- **IndexedDB stores clean records once (P10, part):** schema 5 flags a base, pending payload or observed copy equal to
  the current document (`baseSame`, `payloadSame`, `observedSame`) instead of storing, and in an encrypted database
  sealing, it again; reading shares the current document's copy. Existing records are unchanged; tabs of an older
  application are closed as outdated by the version change. A write whose result the engine ignores (push
  acknowledgements) is no longer deserialized again, and an unchanged record is not deserialized twice.
- **SQLite push path allocates half as much (P13):** about 24 KB per pushed document instead of 47 KB (the in-memory
  store needs about 14 KB); pushing 10,000 queued writes went from about 2.4 s to 1.1 s on the benchmark machine.
  `UpdateAsync` reads and writes records through raw SQLite statements on its transaction, deserializing documents from
  the UTF-8 bytes SQLite holds and binding them as UTF-8, never as UTF-16 strings; a pending payload or observed
  document equal to the current one is compared by SQLite instead of being read and bound twice; pure engine transforms
  write the documents they keep with the bytes they were read from; results the engine ignores are not rebuilt. The
  index rebuild streams the collection instead of loading it. The stored format is unchanged.
- **Unusable index keys recover (P11):** a store that declares an index rebuilds keys a writer with another index set
  left unusable when the index is next queried (`ILocalStore.PrepareIndexAsync`; at most once a minute, so two writers
  with different sets do not rebuild in turn), and an index walk that still has no usable keys evaluates the collection
  once instead of once per page. SQLite already checked the stored set inside each write transaction.
- **Blazor Server collections read less (P15):** `ServerSyncCollection` reads a default-order query page by page and
  stops once it has the requested documents, and counts stream through the scope without keeping it (no 10,000-document
  limit any more). A burst of commits raises one change notification per collection, after `ChangeNotificationDelay`
  (default 50 ms) and off the committing thread; notifications used to be synchronous. Custom orders and index ranges
  still sort the whole scope.
- **In-memory authorities are documented as non-production (P8):** `InMemorySyncServer` and `ScopedAuthority` keep
  everything in memory and sort whole collections under one lock; the production checklist now says to use a database
  authority.
- **Hint streams scale with scopes (P3, endpoint part):** hint streams subscribe through one handler per authority,
  keyed by scope, so a commit wakes only its own scope's streams and opening or closing a stream is O(1); the
  multiplexed stream's queue is bounded (one wake-up plus the set of collections due). Streams end after
  `SyncEndpointOptions.MaxHintStreamLifetime` (default one hour), and the client's reconnect is authenticated and
  scoped again. SQL Server still polls every feed every 5 s.
- **Fewer metadata round trips (P14):** a read-model rebuild no longer reads every staged row before writing it (each
  row is written "must not exist", and only a refused write is examined for a duplicate source id), and
  `IndexedDbOrchestrationStore` keeps one connection per database and tab instead of opening the database for every
  call. The connection closes itself when another tab upgrades or deletes the database, and when the last store of the
  tab is disposed.
- **Counts and the resnapshot sweep scale (P12):** counting a whole collection (`CountAsync` without `Where` or an
  index) asks the store (`ILocalStore.CountLiveAsync`: `SELECT COUNT` in SQLite, the `live` index in IndexedDB) instead of
  reading every document; `ServerSyncCollection.CountAsync` reads the scope once instead of once per page; the
  resnapshot sweep continues after each batch (`GetStaleAsync(generation, limit, afterId)`) instead of rescanning from
  the first record, with one final pass from the start. Both store members have default implementations; custom stores
  should override them.
- **Cross-tab coordination (E1):** sessions sharing a replica talk over a peer channel
  (`SyncSessionOptions.OpenPeerChannel`, `ISyncPeerChannel`; `AddBrowserSyncCollection` opens a `BrowserPeerChannel`
  over BroadcastChannel). Every committed change is announced with its ids, so a follower tab raises `Changed` at once
  and only for real changes, instead of every `FollowerRefresh` (2 s); a follower's local write asks the lease holder to
  push now instead of at its next 30 s interval. Handing leadership to a visible tab is not done yet.
- **Server tracing and latency (O1, endpoint part):** the `Bsync.Server` activity source (`SyncEndpoints.ActivitySourceName`)
  traces every pull, push, pull batch and batch part; `bsync.server.request.duration` records their latency with the
  result, and `bsync.server.hints.subscribers` counts open hint streams. Authority-level measurements (feed-lock wait,
  replication lag) are still open.
- **Cache writes no longer scan the cache (B2):** over a plain store (`FileBlobCache`, `BrowserBlobStore`),
  `ManagedBlobCache` reserves capacity from a running total kept in the same atomic metadata write as each entry, and
  evicts through an LRU index of unpinned content, instead of reading every entry, sizing every object and walking the
  directory on each append. Bytes outside any entry (legacy files, staging, replaced content) are measured again after
  `MeasurementInterval` (default five minutes) and before any refusal. The first reservation after upgrading, and every
  `ReconcileAsync`, builds the index (`cache-index/` metadata records). Encrypted and chunked inner caches keep the full
  measurement. `EncryptedBlobCache.SizeAsync`/`PartialLengthAsync` answer from the metadata length without decrypting
  or taking the cache-wide lock; a locked key still throws.
- **Import staging is collected (B6):** `ManagedBlobCache.ReconcileAsync` removes import staging a crashed import or a
  closed tab left behind as protected capacity: native `partial/import-*` files untouched for an hour
  (`FileBlobCache.CollectAbandonedImportsAsync`), and browser stagings that a reconciliation found idle and a later one,
  at least an hour on, still finds idle (`BrowserBlobStore.CollectAbandonedImportsAsync`).
- **Synchronous reader disposal releases its pin (B7):** disposing a `ManagedBlobCache` reader with `using` instead of
  `await using` now releases its pin and lifetime lock in the background instead of keeping them.
- **ReadyToPush trusts recent confirmations (B8):** `EnsureUploadsAsync` no longer asks the server again for an upload it
  confirmed within `BlobTransferManagerOptions.UploadConfirmationValidity` (default ten minutes; `TimeSpan.Zero` keeps
  the old behavior).
- **Blob quotas and shared storage (B9):** `SyncBlobEndpointOptions.AuthorizeUploadAsync` lets the application refuse an
  upload (`413 blob-quota-exceeded`), asked at start and at finish with the received size. `FileSystemBlobStore` locks
  uploads with lock files instead of in-memory semaphores that were never removed, so several server processes can share
  one directory.
- **Credential renewal cancellation (B11):** `CredentialRenewals.Coalesce` runs the shared renewal under its own
  cancellation; a caller giving up no longer cancels it for the others, and it stops once every caller gave up.
- **IndexedDB connections (A14):** an open that completes after its blocked timeout is closed instead of blocking later
  upgrades; a connection the browser closed (iOS backgrounding, site data cleared) is reopened on the next call; and a
  failed transaction reports its cause (for example `quota`) instead of a generic error.
- Add optional encryption-use admission keyed by actual key material, with a durable monotone invocation ceiling.
- Add an IndexedDB capacity ledger with atomic accounting, paged crash-resumable reconciliation and stale-part
  completion/rename refusal. Schema 3 adds bounded managed hashing, Blob-backed raw reads and transactional completion;
  sessions refusing Blob persistence retain a bounded 16 MiB fallback and preserve larger partials on refusal.
- Add experimental resumable multipart client/control endpoints and an S3 SDK recipe with scoped durable sessions,
  service reconciliation, URL refresh, bounded verification, retry-safe publication, abort tombstones and bounded orphan
  sweeping that preserves verified completion replay.
- Add immutable flat offline package sets over existing package/cache/transfer infrastructure, one active-root pointer,
  active/candidate repair status, reader-safe retirement and shared-content I/O deduplication. Schema-2 roots add optional
  children, failure reporting and fixed snapshot membership. First use raises orchestration feature version to 3.
- Extract SQL Server command ledger, projection outbox and receiver-aware effect outbox APIs; add explicit versioned
  migrations, stable receiver binding, committed worker metrics and a scoped DI worker with joined shutdown. Add bounded same-database Change Tracking capture,
  sealed replay, atomic publication/cursor updates, read-only lag/health observations and explicit epoch/resnapshot recovery.
  Capture migration 2 adds isolated generation builds, paged catch-up, failed-projection diagnostics and atomic writer handoff.
  These integrations are experimental.
- Wire the Apple reference host to durable download receipts, callback relaunch, verified import, explicit spool protection,
  ticket renewal and joined deletion. Native SDK/device qualification remains pending.
- Keep SHA-256 round constants in one static array, avoiding per-block allocations in Debug builds as well as Release.
- Add LocalDB, protocol/fault, browser accounting and package-only workflow coverage. Record outstanding qualification
  and implementation requirements in the capabilities hardening record (archived record `docs/review/capabilities-closure-2026-10-26.md` at source commit `7a49daf`).

- Isolate the streaming SHA-256 allocation regression from the platform reference digest; preserve the 513 MiB
  correctness check and existing allocation ceiling. Keep SQLCipher CI execution and its test artifacts after core failures.
- Reconcile published 0.5.0 status and record the capabilities-plan B01 baseline without claiming release qualification.

### Moved into bitlabs

- The project moved from `msynk/Bsync` into the `Bsync/` folder of the [bitlabs](https://github.com/bitfoundation/bitlabs)
  repository, with every file its former repository tracked. Package `PackageProjectUrl` points to
  `https://github.com/bitfoundation/bitlabs/tree/main/Bsync`, and `RepositoryUrl` to `https://github.com/bitfoundation/bitlabs`.
  Source Link maps to `raw.githubusercontent.com/bitfoundation/bitlabs`, which `scripts/release.py` and
  `Bsync.PackageVerifier` now expect; the build target that rewrote the pre-rename `msynk/BlazorSync` remote is removed.
  Links to historical evidence that was removed before the move still point to commit `7a49daf` of the former repository.
- Bit Foundation is the author and copyright holder: `LICENSE`, the `Authors` and `Copyright` of every package, and the
  publisher of the MAUI sample's Windows package manifest.
- Release tags name the project: `v-<version>-bsync` instead of `v<version>`.
- CI is the Bsync workflow (`.github/workflows/bsync.yml` at the repository root), which runs on every change under
  `Bsync/` with the jobs of the former `ci.yml`. The other former workflows are `bsync-nightly.yml`, `bsync-release.yml`
  (on `v-*-bsync` tags) and the manually dispatched `bsync-browser-chunks.yml`, `bsync-chunk-memory.yml`,
  `bsync-chunk-native-aot.yml`, `bsync-native-background.yml`, `bsync-object-store.yml` and `bsync-object-store-local.yml`.
  Artifact names start with `bsync-`.
- Fix: the 0.5.0 migration check and the chunk benchmark and object-store qualification tools named
  `PackageConsumers/NuGet.Config`, but the file is `nuget.config`, so the check failed on Linux.
- Fix: the release tooling test expected 12 artifacts; nine packages make 18.
- Fix: the B11 test "the shared renewal is cancelled once every caller gave up" timed out on CI runners with few cores. It
  observed the cancellation with a token registration it disposed when the renewal ended, and `CancelAsync` runs the
  callbacks on the thread pool, so the renewal could end and remove the registration before its callback ran. The test
  now observes the cancellation where the renewal sees it.
- Fix: the packaged WebAssembly harness (`Bsync.PackageConsumer.Browser`) did not reference the `Bsync.Offline` package,
  which the shared browser harness uses (`PackageSnapshot`, `OfflinePackageManager`), so its publish failed.
- Add `.editorconfig`.

## 0.5.0 - 2026-10-19

Publication confirmed by downloads on 2026-10-24; the heading date is retained from the existing changelog.
See the B01 inventory (archived record `docs/review/capabilities-b01-2026-10-24.md` at source commit `7a49daf`) for package identities and open qualification gates.

- Bound full-content SHA-256 on WebAssembly instead of using the runtime's whole-input buffering fallback. Keep
  native platform hashing, plaintext identities and formats unchanged; add independent digest and allocation regressions.
  Add exact-package browser memory/I/O workloads and source-generated reports for trimmed/native AOT qualification.
  Record executable identity for embedded-assembly publications instead of attempting to hash an unavailable DLL path.
  Avoid rereading the entire ciphertext inventory on every append when no hard capacity budget is configured;
  finite budgets retain their serialized physical-capacity checks.

- Send explicit checksums and known-length S3 sample uploads so compatible services do not persist transfer encoding
  as object content encoding. Add isolated real SeaweedFS qualification with expiry, refresh and three-engine CORS checks.

- Close the S3 sample's verification/publication race by uploading an exclusively held, bounded snapshot of the exact
  verified bytes. Add a configurable real-service/CORS qualification runner; emulator evidence remains separate.

- Avoid HTML escaping of Base64 in internal encrypted-v2 storage envelopes, reducing JSON scratch-buffer pressure.
  Existing escaped records remain readable; encrypted plaintext manifests, wire formats and public APIs are unchanged.

- Avoid a redundant plaintext chunk buffer for aligned encrypted-v2 appends. Preserve caller memory and partial-tail
  semantics; add isolated exact-package memory workloads with enforced GC caps and retained failure evidence.

- Add bounded, resumable authentication scrubs for sealed chunk generations, with encrypted durable checkpoints and
  explicit freshness limits. Journal generation key obligations through partials, rotation, live readers and quarantine.
- Preserve nested execution causes through session/coordinator lifecycle and transport aliases. Add native storage
  measurement tooling; physical-device, independent crypto and release qualification remain separate gates.

- Preserve observed budget and lease causes through nested cooperative deadlines and registered library-owned token
  aliases. Keep existing cancellation outcomes and diagnostic precedence; remove token associations when scopes close.

- Observe admitted session lease loss between runs and while paused; wake ordinary idle waits without bypassing pause
  or server `Retry-After`. Join and detach the observer before normal lease disposal, and report one ownership stop signal
  independently of acquisition/run observations.
- Join superseded account hint listeners before starting replacements; ignore late hints and stale unsupported-stream
  responses. Reject late/lost lease acquisition before status reads or replication, and classify acquisition and hint
  lifetime stop signals without treating normal lease disposal or unsupported hints as cancellation.
- Include account resolution, replica opening, local observations and synchronous progress callbacks in session goal-wait
  budgets. Isolate wait cancellation/progress failures from shared replication, join observations before closing the replica,
  and expose `SyncGoalResult.HasObservation` so an unobserved zero pending count cannot imply success.
- Stop paused sessions polling storage in a tight loop. Add `TimeProvider` budgets to one-shot sync, preserve unrelated
  cancellation errors, reject late completion, and distinguish session-run cancellation from execution lease loss in diagnostics.
- Add opt-in dependent audience publication to the Tasks sample's API, sync and intent writers, with explicit transaction
  ownership and lock ordering; cover rollback, replay, deletes and competing authenticated API/sync requests on SQL Server.
- Include workflow lease acquisition in its execution budget; prevent late transfer callbacks acknowledging completion.
  Add bounded-invocation stop diagnostics and byte/time-limited blob verification with bounded reads and explicit deferral.
- Add opt-in account maintenance with exclusive ownership, durable page checkpoints, urgent-work deferral, dry runs and
  item/byte/time allowances. Restore durable package/transfer pins and conservatively reconcile abandoned built-in owners.
- Join physical Web Lock release before browser account/cache disposal completes, including concurrent disposal calls.
- Add bounded quarantine observations and cached repair/quarantine gauges; count committed repair transitions without
  identity tags. Advance native retired-file cleanup past live readers with resumable cursors, and keep cache metadata
  available during v1 rotation.
- Add opt-in experimental chunked AES-GCM storage up to 1 GiB, authenticated ranges, resumable rotation, explicit
  v1 migration and quarantine-preserving recovery. Independent crypto review and device/performance gates remain open.
- Add account resource composition, protected orchestration payloads with atomic CAS/fences, explicit payload policies,
  and a permanent provider downgrade barrier before new-format writes.
- Add owned read-model generations, retention limits, paged cache reconciliation and application-owner maintenance;
  account for retired native replacement files until physical readers release them.
- Add headless bootstrap and complete Android/Apple reference-host source projects, receiver reconciliation contracts,
  and a versioned external-file blob adapter. Mobile builds/devices and external deployment qualification remain open;
  the named real loopback object-store implementation is covered by the qualification recorded above.
- Automatically repair missing, truncated and same-length damaged package content on opted-in managed
  plaintext caches, including an older active revision while a newer candidate is incomplete. Durable repair
  journals preserve staging and recover interrupted promotion; unreadable encrypted content remains protected.
- Preserve browser async readers across replacement and apply one cooperative budget to package preparation
  and upload prerequisites, including queueing and transfer ownership waits.
- Journal terminal transfer pin release and expose bounded recovery with `ReconcileReleasedAsync`.
- Add structured verification and optional replacement capability without changing `IBlobCache` or the wire protocol.
  See [ADR-026](architecture.md#adr-026-verified-content-repair-and-cooperative-preparation-deadlines) for limits and compatibility.

## 0.4.0 (published; observed 2026-10-17)

All six downloaded archives declare source commit `e4286fe2141d0d1e836cfc88dbfa5dfd82154d37`.
This corrects the former unreleased heading; it does not assert a historical tag or clean-build provenance.
Archive hashes and new regression evidence are in the execution record (archived record `docs/review/gap-closure-2026-10-17.md` at source commit `7a49daf`).

- Fixed direct document reads/listing to enforce reader membership in all three authorities before page limits.
- Added optional AES-GCM encrypted blob caches for native and browser storage, with bounded authenticated ranges,
  partial recovery, explicit migration and atomic key rotation; plaintext content identities remain unchanged.
- Added credential-isolated download tickets with one expiry refresh, strict range validation and an explicit proxy path.
- Added candidate package preparation status and a shared browser/WPF content-library sample for interrupted updates.
- Tasks now persists immutable completion requests, displays transport/execution outcomes separately, scopes stores by
  server/tenant/user, and uses pinned managed attachments plus durable ReadyToPush upload prerequisites.
- Added EF Core transaction retry and related-ACL projection recipes, optional WorkManager/BGProcessingTask sources,
  published 0.2.0 IndexedDB fixtures, package-only regressions and bounded desktop performance probes.
  Native OS delivery and release qualification remain separate gates; see the support matrix.
- Added an optional iOS background-download callback recipe with durable account receipts, verified pinned import
  after relaunch, and explicit plaintext OS spool boundaries; actual device delivery remains unqualified.
- Added actual published-0.2.0/current HTTP client/server process fixtures to CI and release candidate checks.

- Added immutable intent request/payload registration and separate persistence, transport and business-outcome
  contracts, with generated JSON registrations in the Tasks sample and restart coverage for two request kinds.
- Added an optional application-transaction external-effect outbox recipe with stable receiver keys, fenced result
  acknowledgement, bounded retries and poison isolation; receiver/worker integration remains application-owned.
- Managed content reimport detects same-size corruption and promotes verified replacements while retaining pins;
  repair accounts for both old and staged bytes and preserves existing native reader handles.

- Added account lifecycle operations, renewable execution leases, and versioned orchestration metadata in SQLite
  and IndexedDB; explicit offline opens defer transport construction and preserve pending work.
- Added durable transfer jobs, managed cache pins/budgets, immutable package staging/activation and revision-bound
  readers. Browser physical eviction uses Web Locks; native eviction uses exclusive file locks.
- Added recoverable workflow and portable background-dispatch contracts. Native OS scheduler adapters remain unqualified.
- Added full-reconciliation local read-model generations, atomic progress and immutable readers; hosts must capture a
  stable source snapshot. Retired/staging generations are currently retained until account deletion.
- Added explicit credential-required/migration-pending account outcomes and a bounded, aggregate-only diagnostic export.
- Added optional shared account-resource lifetimes and exclusive deletion across processes/tabs, with pending work
  rechecked under exclusive ownership; local key access contracts and a browser offline recovery-key example.
- Added cached package-verification observations for UI polling and opt-in bounded backlog/storage/background metrics.
- Added query materialization/return counters and a published-0.2.0 SQLite migration fixture.
- Added SQL Server publication lock ordering and tested Tasks sample command-ledger/projection-outbox recipes.
- Blob uploads refresh a refused presigned URL once; empty downloads are verified locally.
- Blob progress distinguishes partial offsets from verified completion; mismatched announced lengths retain existing
  content and fail explicitly. New reader/snapshot pins recover after process/tab termination using physical lifetime locks.

These orchestration APIs remain under qualification; see implementation progress (archived record `docs/Improvement-Plan.md` at source commit `7a49daf`).
Blob encryption, automatic read-model reclamation, online/membership-aware server rebuilds, native scheduling adapters and full release gates are
not claimed complete.

- SQL Server packages now require `System.Security.Cryptography.Pkcs` >= 9.0.21, remediating
  GHSA-846f-f764-76mx and GHSA-2fmv-rv2c-59x7 in the SQL Client dependency chain.
- Sample WebAssembly servers use 10.0.13 for GHSA-g27p-qf6j-c96c and GHSA-qjpx-jqm5-h2c4;
  the browser test project's separate SQL Client reference also receives the patched Pkcs minimum.
- Release candidates require a clean version tag, matching changelog and package metadata, and emit
  checksums/toolchain/Source Link build maps. CI and nightly artifacts also carry provenance.
- Dependency auditing covers transitive packages and fails on findings or audit failures; the package-only
  web consumer exercises central package management. See [release validation](../guide.md#release-process).

## 0.2.0 source baseline (published artifact provenance unresolved)

Six 0.2.0 packages are published on NuGet. They identify an earlier source commit, so this source
change list is not proof of exact binary contents (inventory (archived record `docs/review/release-baseline-2026-10-16.md` at source commit `7a49daf`)).
Breaking: the package set, two signatures and one status behaviour (see Changed).

### Added

- `Bsync.Server.SqlServer`: a durable authority on the application's own SQL Server database (ADR-014). Protocol
  tables live in a `bsync` schema next to the application's tables; versions are allocated under a per-feed lock
  (`UPDLOCK, HOLDLOCK`), so readers never skip a later-committing lower version. Writes enlist in a caller's
  `DbTransaction` (for example EF Core's), and an `ISyncWriteHandler<T>` runs domain logic in the same transaction:
  accept with a server-computed canonical document, conflict, reject with a stable code and arguments, or retry
  later. Includes retention, epochs with a version floor that also covers feeds created later, dependency groups,
  read membership, and polled cross-process commit hints (`CommitPollInterval`) plus `NotifyCommitted` for a host's
  own bus. Verified on SQL Server 2025 LocalDB.
- `ISyncPublisher<T>` for server-originated writes (API endpoints, jobs, imports, projection rebuilds):
  `UpsertAsync`, `DeleteAsync`, `ReplaceScopeAsync` (tombstones documents no longer listed) and `PublishAsync`
  (fan-out of read-only projections). Unchanged content keeps its version, so rebuilding a projection adds no feed
  entries. Implemented by the in-memory, SQL Server and PostgreSQL authorities and `ScopedAuthority`; database
  authorities enlist in a caller's transaction.
- Read membership in the feed (ADR-015): with `Readers` and `PrincipalKey`, the in-memory, SQL Server and PostgreSQL
  authorities serve each caller only what it may read, in full pages (500 of 100,000 documents in five pages in
  0.26 s on SQL Server 2025 LocalDB), and a document leaving a caller's view arrives as a removal instead of a
  collection reset (protocol feature `removals`). Clean copies leave the device; local drafts are hidden and kept.
- `MapSyncCollections(options, group => group.Add<A>("a").Add<B>("b"))` maps several collections with one set of
  options and one route group for authorization. Collections mapped this way can be pulled in one request
  (`HttpPullBatch`, feature `pull-batch`; a reset or error in one collection reaches only that collection) and share
  one multiplexed hint stream per account (feature `hints-multiplex`).
- `SyncCoordinator` for many collections: concurrency limit, priorities, parents synced before children
  (`DependsOn`), a shared backoff, one aggregate status that names failing collections, and a host hint bridge.
- Awaitable sync goals: `SyncAsync(SyncGoal.Complete | Background | Accepted(id, revision), budget)` on a collection or
  the coordinator, with progress; `SyncEngine.SyncForAsync(timeBudget)` for time-limited background tasks.
- Pull-only collections (`SyncOptions.Mode = SyncMode.PullOnly`): one copy per document and no write bookkeeping;
  local writes throw `SyncReadOnlyException`.
- Honest status: `SyncStatus.Conflicts`, `Rejected`, `Blocked`, `LastPulled`, `LastPushed`, `Staleness`, `IsStale`;
  `ISyncCollection.GetIssuesAsync` pages issues with a total.
- Rejections carry arguments: `SyncWriteDecision.Reject("title-too-long", new Dictionary<string, string> { ["max"] = "200" })`
  reaches the replica's record, `GetItemStatusAsync` and `GetIssuesAsync`, and replays from receipts keep it.
- `SyncOptions.KeptConflictView = KeptConflictView.Local` keeps showing the user's own edit while a conflict waits.
- `SyncOptions.ReadyToPush` holds a pending document back until something it names has reached the server.
- Declared secondary indexes (ADR-018): `SyncIndex<T>.Create("due", d => d.Due)`, queries with
  `SyncQuery.Index = due.From(today).Descending()`, `Skip`, and `CountAsync`. The in-memory, SQLite and IndexedDB
  stores maintain them; a 50-item ordered page of 50,000 documents takes under 0.5 ms instead of over 300 ms on a
  desktop.
- Local tombstone compaction: pull responses carry the server's retention horizon (feature `retention`), and replicas
  drop their clean tombstones below it. In a 30-day soak with 7-day server retention a replica kept at most 160.
- A retention service: `AddSyncRetention` runs `SyncRetention` in an ASP.NET Core host and purges tombstones and
  receipts older than `MaxOfflineHorizon` (default 45 days) in every in-memory, SQL Server or PostgreSQL authority it
  is given. A receipt horizon shorter than the offline horizon fails the host at startup.
- Attachments in the packages (task F1). `Bsync`: `BlobReference`, `IBlobCache`, `FileBlobCache` and the resumable
  `HttpBlobTransfer` (namespace `Bsync.Blobs`). `Bsync.Blazor`: `BrowserBlobStore` (verified, resumable content in
  IndexedDB). `Bsync.Server.AspNetCore`: `MapSyncBlobs` (resumable chunked uploads, verified finish, range and
  redirect downloads, 404 for callers who may not read), `IBlobStore`, `FileSystemBlobStore`, `IBlobAccess` and
  `SyncBlobCollector` for garbage collection. An `S3BlobStore` recipe in the Tasks sample: presigned downloads and,
  optionally, presigned uploads that bypass the application server.
- Encryption at rest (ADR-016): `Bsync.Storage.Sqlite` on the SQLCipher native bundle (encrypt in place, rekey) and
  `IndexedDbStoreOptions.EncryptionKey` (AES-GCM with WebCrypto). A wrong or missing key fails explicitly.
- Wipe on sign-out: `SyncSession.DeleteReplicaAsync(account)` and `SyncCoordinator.DeleteReplicasAsync(account)` close
  an account's replicas and delete them from the device (`SqliteStorePool.DeleteDatabaseAsync`; the browser recipe
  deletes the IndexedDB database). The browser recipe requests persistent storage and reports it in
  `SyncStatus.PersistentStorage`.
- A MAUI recipe (`MauiSync`, in the MAUI sample; `docs/guide.md#maui-and-native-background`): sync on reconnect, pause and resume with
  the app, budgeted background runs, keys in `SecureStorage`. Used by the MAUI sample on Windows; mobile targets not
  yet built or run.
- Protocol: pull responses advertise the server's limits (feature `limits`); replicas clamp their push and pull
  batch sizes to them.
- `CredentialRenewal` (`Renewed`, `Offline`, `SignInRequired`) and `CredentialRenewals.Coalesce`, so an unreachable
  identity provider keeps the queue and retries, and only a real sign-in requirement stops uploads.
- `InMemorySyncServerOptions<T>.WriteHandler` and `PushErrorCodes.DependencyMissing`: a server can answer
  `retry-later` for a write whose dependency has not arrived yet; the replica resends the same operation with backoff.
- Operations: the `bsync.issues` gauge (conflicts, rejections, blocked group members per collection); blob metrics
  `bsync.blob.bytes`, `bsync.blob.transfers` (client), `bsync.server.blob.bytes`, `bsync.server.blob.requests`
  (server); an optional replica acknowledgement audit (`SyncEndpointOptions.ReplicaAudit`, `SqlServerReplicaAudit`)
  recording which checkpoint each replica reached and when; a SQL Server restore drill, retention service and
  capacity guidance in the runbook; an authority throughput benchmark with concurrent sessions
  (`docs/guide.md#benchmarks`); `Bsync.Benchmarks push-alloc` measures allocations per pushed document.
- The authority conformance suite is public (namespace `Bsync.Testing`). `AuthorityConformance.Cases` (one outcome per
  operation, version and conflict rules, receipt replay, operation id reuse, malformed operations, origin timestamps
  and the clock-skew bound, validation, feed coverage and paging, resume, foreign checkpoints, filtered reads, scope
  fingerprints, scope isolation, dependency groups, tombstone and receipt retention, new epochs, plus five publisher
  and four membership cases), run through an `IAuthorityConformanceDriver`. `InMemoryAuthorityDriver` is the
  reference driver; `HttpAuthorityDriver` runs the same cases through the HTTP binding. The in-memory, JSON-wire,
  HTTP, SQL Server and PostgreSQL suites in this repository all run these cases. `LocalStoreIndexConformance` covers
  declared indexes.
- Sample `Bsync.Samples.Tasks.*`: EF Core on SQL Server as the system of record, a write handler that computes a
  field and rejects with a stable code, a publisher used by an API endpoint, bearer tokens, a console client on
  SQLite and a WebAssembly client on IndexedDB, with automated end-to-end tests. It executes immutable intents
  (complete, rename) exactly once in the write handler's transaction (`docs/guide.md#intents-and-recoverable-work`), distributes
  bundles that devices switch to in one step once every item is verified (`docs/guide.md#attachments-and-managed-content`), and attaches
  files through the package blob routes, optionally kept in an S3-compatible bucket, with uploads recorded
  (`dbo.TenantBlobs.UploadedAt`) so a job can collect content nothing references (`docs/guide.md#attachments-and-managed-content`).
  The browser client attaches files too: uploaded before their task, downloaded on demand, readable offline; tested
  in Chromium, Firefox and WebKit.
- CI builds and tests projects that reference only the packed packages (`src/Tests/PackageConsumers`): the public
  conformance suites from the `Bsync` package, and an ASP.NET Core host with the browser store's static
  assets and a SQLite replica that syncs over HTTP.
- A nightly workflow packs `-preview` packages as build artifacts (never published).
- `CHANGELOG.md`, the 0.x compatibility policy and the release process (`docs/guide.md#upgrading-between-versions`).
- A migration test from a replica database written by the published 0.1.0 SQLite package (pending, conflict,
  rejection, group and unknown members kept through the upgrade to schema 5).

### Changed

- **Breaking (packages):** six packages. `Bsync.Testing` is merged into `Bsync` (same namespace and types); reference
  `Bsync` instead.
- **Breaking (packages):** `Bsync.Storage.Sqlite` depends on `Microsoft.Data.Sqlite.Core` and no longer brings a native
  SQLite library, so one package serves plain and encrypted replicas. Add `SQLitePCLRaw.bundle_e_sqlite3`, or
  `SQLitePCLRaw.bundle_e_sqlcipher` for encryption, to the application.
- **Breaking:** the `Validator` option of `InMemorySyncServerOptions<T>` and `PostgreSqlSyncAuthorityOptions<T>`
  receives the caller (`SyncCallContext`) as its first argument. Migration: `(op, current) => ...` becomes
  `(caller, op, current) => ...`.
- **Breaking:** `SyncSessionOptions<T>.RenewCredentials` returns `Task<CredentialRenewal>` instead of `Task<bool>`.
- **Breaking (behaviour):** a session never reports `Synced` while conflicts or rejections wait for a decision; it
  reports `AttentionRequired`.
- A push refused as too large is split in halves; a document too large on its own is parked locally with rejection
  `payload-too-large` and the rest of the queue continues (before, one oversized document blocked the collection).
- Pull responses carry the server's time (feature `server-time`); a replica whose clock is ahead corrects its clock,
  so its writes are no longer rejected with `clock-skew` after the first sync. Writes stamped with a fast clock
  before the first pull (offline, right after install) are re-stamped from the server's time and uploaded in the
  same sync instead of staying parked (ADR-017; `SyncOptions.RestampSkewedWrites`).
- Subscribers are not notified on idle background cycles or for timestamp-only status updates.
- SQLite schema 5 (column `base_same`, table `bs_index`, column `rejection_arguments`): a record's base copy is not
  stored when it equals the current state, so a 10,000-document replica of ~1 KiB documents shrinks from 41.8 MB to
  14.5 MB. Schema 3 databases (0.1.0) upgrade in place on open.
- IndexedDB schema 4 (index `ix`); schema 3 databases (0.1.0) upgrade in place on open.
- PostgreSQL schema 2 (table `bs_document_access`, for read membership); schema 1 databases (0.1.0) upgrade in place
  on first open.
- Fewer allocations per synced document: pushing one document allocates 14.5 KB instead of 66.9 KB with the in-memory
  store and server, and 47.2 KB instead of 80.6 KB with SQLite; the in-memory server allocates 8.1 KB instead of
  16.4 KB per accepted write (docs/guide.md#benchmarks).

### Fixed

- The session no longer resyncs in a tight loop while the server answers `retry-later`; it backs off (a test measured
  19,903 push requests in one second before the fix).
- Documentation now matches the code and NuGet: six packages at `0.1.0` are published; PostgreSQL is a durable
  authority; protocol headers are implemented; document upgrade on read (`DocumentUpgrade`) is documented in the
  runbook; the live stream is consumed by `SyncSession` as hints; CI status and test counts come from real runs.
  The README has a single [Status](../../README.md#what-this-release-does-not-claim) section the other documents link to.
- Test reliability: `HttpBindingTests.TimeoutAfterCommitIsRetrySafe` retried with the same 300 ms timeout it
  used to provoke the first timeout, so on a loaded machine the retry could time out too (1 failure in 15 local
  runs; a likely cause of the intermittent Windows CI failures). The retry now uses a normal timeout. Two races in
  the T24/T30 concurrency drills (the reader could stop on a page fetched before the last commits) are fixed in the
  SQL Server and PostgreSQL test projects.

## 0.1.0 - 2026-09-28

First published release: `Bsync`, `Bsync.Blazor`, `Bsync.Storage.Sqlite`, `Bsync.Server.AspNetCore`,
`Bsync.Server.PostgreSql` and `Bsync.Testing` on NuGet.org.

- Local-first engine: atomic local write plus pending operation, immutable operation ids with server receipts and
  replay, per-document optimistic concurrency, checkpointed atomic pull, epochs and resets (`epoch`,
  `scope-changed`, `expired`), dependency groups.
- Conflict handlers: Defer (default, durable kept conflicts), ThreeWayMerge (with set and counter merges),
  ClientWins, ServerWins, LastWriteWins, Delegate.
- Stores: SQLite (native hosts), IndexedDB (browsers, multi-tab lease), in-memory; schema migrations that keep
  pending work; SQLite check and rebuild; export and import of local work.
- Authorities: in-memory reference and PostgreSQL; ASP.NET Core endpoints with a Server-Sent Events hint stream;
  `HttpSyncTransport`; scopes, read and write authorization, retention.
- `ISyncCollection<T>` for every Blazor render mode and native hosts, with the `SyncSession` loop (triggers,
  backoff, `Retry-After`, pause and resume, credential renewal).
- OpenTelemetry traces and metrics; session and server logs.

Details of every change before this release: [docs/guide.md#upgrading-between-versions](../guide.md#upgrading-between-versions).
