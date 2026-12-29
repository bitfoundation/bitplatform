# Bsync guide

This guide is for developers who build on Bsync and for the people who operate it. Part 1 covers the building blocks
beyond ordinary synced collections, Part 2 is the operations runbook, and Part 3 covers upgrades, supported targets
and measured performance.

Start with the [README](../README.md) for installation, collections, stores, authorities and conflicts. Design
decisions and invariants are in [architecture](engineering/architecture.md), the wire format in [protocol](protocol.md), and open
work in the [implementation plan](engineering/implementation-plan.md) (ids such as `B4` refer to its items).

**Contents**

- [Part 1 — Building apps](#part-1--building-apps):
  [ground rules](#ground-rules-for-offline-orchestration) ·
  [local reads and read models](#local-reads-and-read-models) ·
  [editors and conditional saves](#editors-and-conditional-saves) ·
  [attachments and managed content](#attachments-and-managed-content) ·
  [intents and recoverable work](#intents-and-recoverable-work) ·
  [accounts, local unlock and maintenance](#accounts-local-unlock-and-maintenance) ·
  [MAUI and native background](#maui-and-native-background)
- [Part 2 — Operating Bsync](#part-2--operating-bsync):
  [observability](#observability) ·
  [disaster recovery and stuck replicas](#disaster-recovery-and-stuck-replicas) ·
  [release process](#release-process)
- [Part 3 — Versions, support and performance](#part-3--versions-support-and-performance):
  [upgrading between versions](#upgrading-between-versions) ·
  [support matrix](#support-matrix) ·
  [benchmarks](#benchmarks)

---

## Part 1 — Building apps

### Ground rules for offline orchestration

These rules apply to every API in Part 1 that takes an account, a budget or a cursor.

- **One account scope per account.** Use one `BsyncAccountScope`, orchestration store (`BsyncSqliteOrchestrationStore`,
  `BsyncBsqliteOrchestrationStore`, `BsyncBlazeDbOrchestrationStore` or `BsyncIndexedDbOrchestrationStore`), blob store and physical lock namespace per application, environment, account and
  organization. Never derive server authorization from this local identity.
- **Keep the account catalog outside deletable storage**, so deletion and background relaunch can always read it.
- **Budgets are cooperative.** A budget expiry returns a resumable result (`false`, `RemainingWork`, a cursor); caller
  cancellation throws. Persist cursors, schedule another bounded pass later, never retry in a tight loop.
- **Dispose with `await using`.** Synchronous disposal keeps a conservative pin or lock until the process or tab ends.
- **Durable state is the truth.** Progress events are UI hints; persisted job states, offsets and checkpoints win.
- **No distributed rollback.** Bsync records progress so work can resume; it never undoes remote effects.

### Local reads and read models

Use collection queries for editable data, and a `BsyncLocalReadModel` for derived data (summaries, search projections,
dashboards) that can always be regenerated from the authoritative local documents.

#### Collection queries

- The ID path and declared-index paths read keyset pages of 200 and stop after the requested number of matches; a
  residual `Where` or a large `Skip` can still visit the whole range. A custom `Order` reads and sorts everything.
- Pages are not a snapshot across calls. For a stable revision use a read model or an offline package snapshot.
- `bsync.query.materialized` / `bsync.query.returned` (tag `bsync.query.mode`) expose scan-heavy UI queries.

#### Rebuildable read models

`BsyncLocalReadModel` provides durable staging, all-or-nothing activation of a complete generation, and immutable readers.
First capture a **stable input**: either copy values and the source epoch/version under a gate that every source
writer and replication applier also takes, or keep a real source snapshot transaction open while enumerating. Live
`Skip`/`Take` pages are not a substitute; without a boundary, present the projection as provisional instead.

```csharp
// metadata belongs to exactly one BsyncAccountScope; captured was copied under the host's source write gate.
var model = new BsyncLocalReadModel(metadata, "work-summary");
async IAsyncEnumerable<BsyncReadModelRow> Project()
{
    foreach (var item in captured.Items)
        yield return new(item.Id, JsonSerializer.Serialize(item, AppJson.Default.Summary));
    await Task.CompletedTask;
}
var activated = await model.RebuildAsync("summary-v2", captured.EpochAndVersion,
    Project(), TimeSpan.FromSeconds(20), cancellationToken);
await using var snapshot = await model.OpenActiveAsync(cancellationToken);
if (snapshot is not null)
{
    // Interpret payloads with snapshot.Generation.SchemaVersion; compare SourceVersion with the source,
    // or show freshness as unknown. Continue with page.Continuation on this same snapshot.
    var page = await snapshot.ReadPageAsync(100, cancellationToken: cancellationToken);
}
```

- `false` means another builder owns the work, the budget expired or ownership was lost; the previous generation stays
  readable and `GetStatusAsync` reports unfinished work. Restart with a freshly captured input.
- Rebuild on startup and resume even if no observer fired; full replacement handles removals, epoch resets and schema
  changes. Decide explicitly how conflicted documents contribute; a read model never resolves a conflict.
- **Retention:** the legacy constructor keeps retired generations until account deletion. For bounded retention use
  `new BsyncLocalReadModel(metadata, name, account, generationLocks, retention: options)` with a lock provider shared by
  every process and tab, and call `CollectRetiredAsync` with its cursor. Default ceilings (64 generations, 1 million
  rows, 128 MiB of payload) refuse a rebuild rather than evict readers; `GetStorageStatusAsync` reports usage.
- **Erasure and protection:** old snapshots may hold data the user lost access to; stop readers and delete derived
  storage when policy requires. In the browser, protecting orchestration payloads needs `BsyncProtectedOrchestrationStore`;
  encrypted blobs do not encrypt read models.

Design: ADR-023 and ADR-027 in [architecture](engineering/architecture.md).

### Editors and conditional saves

On a local replica a plain `SaveAsync(document)` is last-writer-wins: it replaces whatever the replica holds, also a
newer state that sync pulled after the user opened the document, and conflicts are detected only when the upload reaches
the server (a server-connected collection bases only the instance it returned on the version it was read at). An editor that keeps a copy open while sync runs (a form, a dialog, a detail page) saves conditionally instead,
so a change made meanwhile is never overwritten without the user seeing it.

#### Saving the revision the user saw

```csharp
var note = await notes.GetAsync(id);
var expected = note!.UpdatedAt;                 // the revision the user edits

var result = await notes.SaveAsync(edited, expected);
if (result.Confirmation == BsyncConfirmation.Conflict)
{
    // Changed meanwhile (another device, a conflict decision, a revert, another save); nothing was written.
    // Read the document again and let the user apply the edit to it.
}
else if (result.UpdatedAt is { } saved)
{
    expected = saved;                           // the same editor's next save chains on this one
}
```

- `expected` is the `UpdatedAt` of the revision the edit was made on: the value the document had when it was read, or
  `BsyncWriteResult.UpdatedAt` of the same editor's previous save (the caller's object is not modified).
  `BsyncHlcTimestamp.MinValue` means "no live document": it creates the document only while `GetAsync` returns `null`
  for its id (never stored, deleted, or hidden after a reset). Any other value matches only a live document, so a save
  on a document deleted since it was read is a `Conflict`.
- On a local replica the condition is checked atomically with the local commit, and the upload follows like any other
  write. The server's acceptance of this replica's own edit keeps its `UpdatedAt`, so one editor's saves chain on
  `result.UpdatedAt` while the uploads are still running.
- One background step renews the timestamp of the replica's own edit: an edit the server rejected with `clock-skew`
  (the device clock was ahead) is stamped again and resent (`RestampSkewedWrites`). A save chained on that edit's
  `result.UpdatedAt` is then a `Conflict`: read the document again (same content, new timestamp) and save on it.
- On `BsyncServerSyncCollection` the condition is checked against the authority's stored document (a deleted one counts
  as none) and the write is based on that version, so a change committed in between is refused by the authority too.
  It works for any instance, a copy or a form model included. `result.UpdatedAt` is the stored document's, also when a
  write handler stored a canonical document of its own.
- A conflict screen decides the same way: `collection.ResolveConflictAsync(id, resolved, conflict.Server.UpdatedAt)`
  answers `Conflict` and writes nothing once a newer server state arrived (the conflict then offers it; read it again
  and let the user decide again). `BsyncIssueItem.ResolveAsync(resolved)` passes the server timestamp the issue was
  listed with (`BsyncIssue.ServerUpdatedAt`).
- On a local replica `result.LocalRevision` names the local revision the save created: wait for its upload with
  `SyncAsync(BsyncGoal.Accepted(id, result.LocalRevision!.Value), budget)`.
- A custom `IBsyncCollection` inherits a `SaveAsync(document, expected)` and a `ResolveConflictAsync(id, resolved,
  expectedServer)` that throw `NotSupportedException`; override them to offer the checks.
- Keep the plain `SaveAsync(document)` for writes that are not made on a copy the user looked at: imports, background
  jobs, fields a merge policy combines.

#### Conditional writes on the engine

Code that works with a `BsyncEngine` directly uses `WriteAsync(document, expected)`: the same check, but a stale save
throws `BsyncStaleWriteException` instead of answering `Conflict`, and the returned `BsyncLocalWriteReceipt.UpdatedAt`
chains the next save. A conflict screen decides with `ResolveConflictAsync(id, resolved, conflict.Server.UpdatedAt)`:
when a pull brought a newer server state since the screen read the conflict, it throws `BsyncStaleWriteException`
instead of overwriting a server side the user never saw. Nothing is stored or queued when it throws; the exception names
the document (`DocumentId`), the revision expected (`Expected`, `null` for a create-only save) and the one found
(`Actual`, `null` when there was none). Read the document or the conflict again and let the user decide again.

#### What the check relies on

A revision is identified by its origin timestamp. Every local edit gets a new one and every other device's edit carries
its own, but a state the server writes itself (a publisher, a write handler) must get a new one too, or a replica
cannot tell it from the revision it read. The reference authorities guarantee it: a publisher keeps the `UpdatedAt` it
is given only when it is later than the stored one, and otherwise stamps a later one when the content changed; a given
timestamp further ahead of its clock than `MaxClockSkew` counts as none. A custom authority must do the same
([protocol section 2.3](protocol.md#23-origin-timestamps)).

### Attachments and managed content

Use attachments when documents need files. Use offline packages when a set of files must switch to a new revision all
at once and stay usable offline.

#### How attachments work

Documents replicate as JSON; files travel beside them as **content-addressed blobs**. A document carries one
`BsyncBlobReference` per file (`{ id, sha256, size, contentType, fileName }`); stores are keyed by SHA-256, so identical
content is stored once and a hash check proves bytes are complete.

| Piece | Package |
|---|---|
| `BsyncBlobReference`, `IBsyncBlobCache`, `BsyncFileBlobCache`, resumable `BsyncHttpBlobTransfer`, `BsyncManagedBlobCache`, `BsyncBlobTransferManager`, `BsyncOfflinePackageManager`, `BsyncEncryptedBlobCache` | `Bsync` |
| `BsyncBrowserAttachments`, `BsyncBrowserBlobStore` (IndexedDB `IBsyncBlobCache`), `BsyncBrowserBlobCacheLock`, `BsyncBrowserBlobEncryption` | `Bit.Bsync.Attachments.Browser` |
| `MapBitBsyncBlobs`, `IBsyncBlobStore`, `BsyncFileSystemBlobStore`, `BsyncStagedBlobStore`, `IBsyncBlobAccess`, `BsyncBlobCollector` | `Bit.Bsync.Server.AspNetCore` |

The Tasks sample is the worked example: access rules and the GC job in
[`TasksBlobs.cs`](../Samples/Tasks/Bit.Bsync.Samples.Tasks.Server/TasksBlobs.cs), reference checks in
[`TaskWriteHandler.cs`](../Samples/Tasks/Bit.Bsync.Samples.Tasks.Server/TaskWriteHandler.cs), the device side in
[`LocalBlobStore.cs`](../Samples/Tasks/Bit.Bsync.Samples.Tasks.Console/LocalBlobStore.cs) and
[`TasksClient.cs`](../Samples/Tasks/Bit.Bsync.Samples.Tasks.Console/TasksClient.cs), the browser UI in
[`TaskAttachments.cs`](../Samples/Tasks/Bit.Bsync.Samples.Tasks.Client/TaskAttachments.cs).

**Ordering rules**

1. **Bytes before the save.** Import into the device store first (`IBsyncBlobCache.ImportAsync` hashes and writes durably),
   then save the document with the reference.
2. **Upload before the document.** `BsyncOptions<T>.ReadyToPush` holds back a pending document (and its dependency
   group) while content it names is not on the server; held documents count as `Deferred`. The server write handler
   checks again and answers `retry-later` (`dependency-missing`) for content the tenant has not uploaded.
3. **Finishing is idempotent.** The "finish" request verifies the hash and records that the caller's scope holds the
   content (`IBsyncBlobAccess.RecordAsync`); repeating it changes nothing.

A document whose content is not yet on the device stays readable; show the attachment as unavailable.

#### Device setup (D7)

`BsyncAttachments` is the whole device side in one object; open it per signed-in account and dispose it at sign-out. In
the browser `BsyncBrowserAttachments` opens it (package `Bit.Bsync.Attachments.Browser`); on native hosts
`BsyncFileAttachments` does (package `Bit.Bsync.Attachments`):

```csharp
var files = await BsyncBrowserAttachments.OpenAsync(js, account, authenticatedHttpClient);        // browser
// var files = await BsyncFileAttachments.OpenAsync(folder,                                    // native: files, and the
//     await BsyncSqliteOrchestrationStore.OpenAsync(Path.Combine(folder, "attachments.db"), account), // metadata store
//     authenticatedHttpClient);                                                                 // of your choice

var photo = await files.ImportAsync(stream, "photo.jpg", "image/jpeg");   // verified, pinned
await notes.SaveAsync(note with { BsyncAttachments = [photo] });

// In the collection's options: a note is pushed only once the server holds its files.
options with { EngineOptions = new BsyncOptions<Note> { ReadyToPush = files.ReadyToPush<Note>(n => n.Attachments) } }

await files.EnsureLocalAsync(photo);                // on another device: download (resumes)
await using var bytes = await files.OpenAsync(photo);
await files.ReleaseAcceptedAsync(note.Attachments, await notes.GetItemStatusAsync(note.Id));   // after acceptance
await files.RunMaintenanceAsync(TimeSpan.FromSeconds(10));                                      // after each sync
await files.MaintainPinsAsync((id, ct) => IsStillReferencedAsync(id, ct), TimeSpan.FromSeconds(10)); // abandoned imports
```

An import stays pinned until `ReleaseAsync`/`ReleaseAcceptedAsync`. A file whose reference no document needs any more (a
discarded draft, a file removed from a note or a note deleted before it synced, a push refused for good, a crash before
the save) would stay pinned forever: `MaintainPinsAsync` asks you about each pinned reference id and releases it when you
return `Released` (no local version references it); `Live`, `Unknown` and `Unavailable` keep it.

`RunMaintenanceAsync` is bounded, so it can run after each sync: the full cache reconciliation runs once, when
`BsyncAttachments` opens the cache, and each call then reconciles one page of entries (at most 64, within a quarter of
its budget) where the previous call stopped, before it runs queued transfers for the rest of the budget.

**Encrypted at rest (browser).** `BsyncBrowserAttachments.OpenEncryptedAsync(js, account, http, encryptionKey)` keeps the
files encrypted; give it the replica's 32-byte key (it uses a separate one derived from it with HKDF). Files stored before
are encrypted at the first open, which needs the account's attachments closed in other tabs (`blocked`), and from then on
only this method opens them (a build of your app from before, not reloaded or rolled back to, fails to open the account's
files rather than storing plain ones); another key fails with `BsyncLocalStoreUnavailableException` (`key`). That takes room for one
file more; a file that is damaged or does not fit is downloaded again when needed, and one that waits for its upload and does
not fit fails the call (`quota`), which goes on where it stopped when repeated. A file is limited to
16 MiB (`MaximumEncryptedFileBytes`): importing or downloading a larger one throws `BsyncBlobCapacityException`, and so does
the first open while a larger one waits for its upload; larger files the server has are not available on the device any
more. The hashes and sizes of the files stay readable. `RotateKeyAsync(js, account,
currentKey, newKey)` changes the key with the replica's. `DeleteAsync(js, account)` needs no key: it deletes the files when
the key is gone, or with the account as a `BsyncAccountResource`.

The pieces below (`BsyncManagedBlobCache`, `BsyncBlobTransferManager`, `BsyncHttpBlobTransfer`) stay available for custom hosts.

To move the bytes another way than the HTTP blob routes, pass an `IBsyncBlobTransport` of your own instead of the
`HttpClient` (`BsyncFileAttachments.OpenAsync(folder, metadata, transport)`, `BsyncBrowserAttachments.OpenAsync(js, account,
transport)`, `BsyncAttachments.CreateAsync(bytes, metadata, locks, transport)`); jobs, resumption, verification and repair
stay the same. `files.Transport` is the transport in use; `files.Transfer` is the HTTP transfer and throws
`InvalidOperationException` for another one. See [extending](extending.md#client-blob-transport).

#### Server setup

```csharp
IBsyncBlobStore store = new BsyncFileSystemBlobStore(Path.Combine(contentRoot, "blobs"));
app.MapBitBsyncBlobs(store, new MyBlobAccess(connectionString), syncOptions).RequireAuthorization();
```

- `syncOptions` is your sync routes' `BsyncEndpointOptions`; the scope comes from its required `ResolveScope`. Anonymous
  callers get 401 unless `AllowAnonymous` is set; add your own policy with `.RequireAuthorization(...)`.
- Your `IBsyncBlobAccess` tracks which scope uploaded what (`HoldsAsync`, `RecordAsync`) and decides reads (`CanReadAsync`).
  Unauthorized reads get 404, so a hash does not reveal existence. Storage is deduplicated, uploads are not: each scope
  uploads content itself before it counts as holding it.
- `BsyncBlobEndpointOptions.MaxSize` defaults to 200 MiB. Routes are in [protocol](protocol.md), section 8.
- Per-tenant quotas: `BsyncBlobEndpointOptions.AuthorizeUploadAsync` returns whether the caller's scope may store the
  content with `size` bytes (`413 blob-quota-exceeded` otherwise). It is asked at start, before every chunk (with the size
  the upload reaches with it) and at finish (with the size received); a refused finish discards the upload. Several server
  processes may share one `BsyncFileSystemBlobStore` directory.
- Unfinished uploads are bounded per scope, since a quota usually counts stored content only:
  `BsyncBlobEndpointOptions.MaxPartialUploadsPerScope` (64) and `MaxPartialBytesPerScope` (2 GiB). Starting or appending
  to one more is answered `429 blob-uploads-exceeded` with a `Retry-After`, and clients retry once uploads finished or
  the collector purged abandoned ones. Raise both for tenants with many concurrent uploaders (every device of every
  user in the scope).
- With cookie authentication, set `BsyncBlobEndpointOptions.RequireProtocolHeader = true` once every client is 0.6.0 or
  later, and use `BsyncHttpBlobTransferOptions.DownloadTickets`: every blob request then carries `Bsync-Protocol`, so browsers
  preflight it and other sites cannot use the user's cookies on these routes.
- A custom `IBsyncBlobStore` should implement `GetCompletedSizeAsync` and `ForgetCompletedAsync` (as `BsyncFileSystemBlobStore`
  and `BsyncStagedBlobStore` do) so a finish repeated after a fault needs no new upload; without them such a finish
  restarts the upload. `TouchAsync` marks content stored now when a scope that already holds it attaches it again (no
  new upload), so the collector keeps it until the new document is written. The routes touch one object at most once
  per `BsyncBlobEndpointOptions.TouchInterval` (five minutes) and only check `ExistsAsync` in between, because a touch
  may cost a copy of the object: keep the collector's `minimumAge` well above the interval. Override `DeleteStaleAsync` when the store
  can check an object's time and delete it in one step, closing the race between the collector and a new upload (the
  file system store does, under a per-object lock). Implement `DiscardPartialAsync` so a refused finish deletes its
  upload at once instead of leaving it to `PurgePartialsAsync`, and `GetPartialUsageAsync` so the per-scope bound on
  unfinished uploads applies (without it there is none). For an object store, derive from `BsyncStagedBlobStore` (see
  [Attachments on FluentStorage](#attachments-on-fluentstorage-s3-azure-blob-local)).

#### Transfers and object storage

- Uploads go in 4 MiB chunks; the server keeps every byte that arrived and tells a restarted client where to continue.
  Downloads resume with range requests and are hashed before they become readable (a mismatch throws
  `BsyncBlobCorruptedException` and the next attempt starts over).
- `BsyncHttpBlobTransfer.Progress` reports offset, length and a separate `Verified` flag; the offset can go backwards after
  a repair. Never put hashes from these events into metric tags. A custom `IBsyncBlobTransport` reports progress its own
  way; the transfer metrics are recorded for every transport.
- The [`S3BlobStore`](../Samples/Tasks/Bit.Bsync.Samples.Tasks.Server/S3BlobStore.cs) recipe (copy it; reference `AWSSDK.S3`)
  stores verified content under `objects/ab/<sha256>` and redirects downloads to presigned URLs. Uploads go through
  the server by default; with `PresignUploads = true` the client PUTs directly to the bucket and the server verifies
  a private disk copy on finish (`MaximumStagedBytes` 512 MiB; provision protected temp disk). Interrupted presigned
  uploads restart from zero (B3).
- Browsers need bucket CORS for the app's origin (`GET`, plus `PUT` for presigned uploads). Use a `DirectClient`
  without sync credentials for bucket requests.
- **Download tickets** (`BsyncHttpBlobTransferOptions.DownloadTickets = true`, off by default): the client asks
  `GET {prefix}/{sha256}/download` for a short-lived presigned URL, never caches it, and refreshes once on 401/403.
  An opted-in client fails against a server without tickets instead of falling back to credentialed redirects. After
  sign-in, call `ResumeCredentialWaitAsync(hash, direction)` once for jobs waiting on credentials.
- Qualify a real bucket with the [object-store qualification runner](../Tests/Tools/Bit.Bsync.ObjectStoreQualification/README.md);
  real-service evidence is still open (R6).

#### Attachments on FluentStorage (S3, Azure Blob, local)

An application that keeps its files in a FluentStorage `IStore` (as Boilerplate does for profile, product and chat
images) can keep attachments there too, on whichever provider it configured. Object stores cannot append to an object,
so uploads in progress stay on the server's disk: derive from `BsyncStagedBlobStore` and implement `WriteAsync`,
`ExistsAsync`, `OpenReadAsync`, `ListAsync` and `DeleteAsync` over the store. `ListAsync` reports when each object was
last written: an upload of content already stored writes it again (`RefreshAsync`, which a store with a cheap refresh,
such as an S3 copy of the object onto itself, overrides), and so does attaching it again (`TouchAsync`, which by default
reads the object and hands it to `RefreshAsync`, at most once per `TouchInterval` for one object), so the collector's
grace period starts from the latest use. The Attachments sample's
[`FluentStorageBlobStore`](../Samples/Attachments/FluentStorageBlobStore.cs) is that adapter, about 35 lines of code: copy it
and reference `FluentStorage` 8.x.

```csharp
IStore files = StorageFactory.Disk(Path.Combine(contentRoot, "files"));   // or the app's S3 or Azure Blob IStore
IBsyncBlobStore store = new FluentStorageBlobStore(files,
    new BsyncFileSystemBlobStore(Path.Combine(contentRoot, "blob-staging")), prefix: "bsync/");
app.MapBitBsyncBlobs(store, new MyBlobAccess(connectionString), syncOptions).RequireAuthorization();
```

- Content is stored once at `{prefix}objects/ab/<sha256>`. It is written after its hash is verified, under the upload's
  lock, from a read no concurrent request can change. A finish repeated after a fault needs no new upload (A13); when
  the write to the store fails, the upload stays staged and the next finish writes it.
- Keep the staging directory on a disk every process of the server shares, as for `BsyncFileSystemBlobStore`.
  `BsyncBlobCollector` lists and deletes objects in the store and purges abandoned uploads in the staging directory.
- Downloads go through the server (FluentStorage has no presigned URLs on every provider) and resume with range
  requests, because the adapter returns a seekable stream (`OpenSeekable` for a provider whose reads cannot seek).
  Override `PresignReadAsync` and `PresignWriteAsync` for direct transfers, as the S3 recipe does.
- Object names come from `ObjectKey`, which accepts only a lowercase hexadecimal SHA-256: FluentStorage's disk store
  does not itself keep paths inside its folder.
- The adapter deletes with `DeleteObjects`: Azure Blob Storage's provider implements only the plural.
- Tested on FluentStorage's local-disk store (`FluentStorageBlobStoreTests`); the S3 and Azure Blob providers are not
  qualified yet.

#### Garbage collection and the browser store

- `BsyncBlobCollector.CollectAsync(store, referenced, minimumAge)` deletes unreferenced objects and abandoned partial
  uploads older than `minimumAge` (the grace period covers content uploaded for a document not yet written, counted from
  the latest upload of it, deduplicated or not). Run it on
  a schedule with every hash any document or package names, and remove the scopes' upload records for collected
  content, as the sample's `BlobJanitor` does.
- `BsyncBrowserBlobStore` keeps verified content in IndexedDB (`bsync-blobs-<name>`); quota errors surface as
  `BsyncLocalStoreUnavailableException`. Open one per account and call `DeleteAllAsync` on sign-out. A service worker must
  not proxy blob routes. Private WebKit sessions limit objects to 16 MiB (ADR-036).

#### Managed cache and transfer jobs

For many files, budgets and eviction, wrap the raw store in `BsyncManagedBlobCache` and drive transfers through
`BsyncBlobTransferManager`:

```csharp
var account = new BsyncAccountScope("catalog", "production", authenticatedAccountId);
await using var metadata = await BsyncSqliteOrchestrationStore.OpenAsync(metadataPath, account);
var locks = new BsyncFileBlobCacheLock(accountLockDirectory);
var cache = new BsyncManagedBlobCache(new BsyncFileBlobCache(accountBlobDirectory), metadata, locks,
    softBudgetBytes: 256L * 1024 * 1024, hardBudgetBytes: 512L * 1024 * 1024);
await cache.ReconcileAsync();
var jobs = new BsyncBlobTransferManager(metadata, cache, new BsyncHttpBlobTransfer(accountHttpClient));
var released = await jobs.ReconcileReleasedAsync(limit: 100);   // run again if released == 100
var packages = new BsyncOfflinePackageManager(metadata, cache, jobs, locks, AuthorizeLocalPackageAsync);
```

In the browser use `BsyncIndexedDbOrchestrationStore.OpenAsync(js, account)` (or `BsyncBlazeDbOrchestrationStore` on a
BlazeDb database opened with `AddBsyncOrchestrationTables()`), `BsyncBrowserBlobStore.OpenAsync(js,
account.StorageKey)` and `BsyncBrowserBlobCacheLock.OpenAsync(js, account)` (both in `Bit.Bsync.Attachments.Browser`).
Browsers can still evict storage, so report missing prepared content.

- **Pending attachment:** `ImportPinnedAsync(seekableStream, stableWorkOwner)` before saving the reference, then
  `EnqueueAsync(hash, size, Upload)`, and gate the document with `ReadyToPush`.
- **Jobs:** `DrainAsync(budget, ct)` runs bounded attempts. Paused, credential-blocked and failed jobs need a host
  decision; requeue with `SetStateAsync(..., BsyncBlobTransferState.Queued)` after fixing the cause.
- **Capacity accounting:** over `BsyncFileBlobCache` or `BsyncBrowserBlobStore`, a write reads a running total and evicts the
  least recently used unpinned content through an index, so its cost does not grow with the cache. Bytes no entry
  records (legacy files, staging) are measured every `MeasurementInterval` (init property, default five minutes) and
  before any capacity refusal; between measurements, content dropped into the directory by other means is not seen.
  Over an encrypted or chunked cache, every reservation still measures every entry.
- **Downloaded content:** a finished download releases its pin, so the content stays only until capacity needs the
  space. Pass `keepOffline: true` to `EnqueueAsync` for content the user asked to keep, or pin it under your own owner.
  Drains remove complete and canceled jobs older than `BsyncBlobTransferManagerOptions.TerminalJobRetention` (default seven
  days; removing a job never deletes content).
- **Large uploads:** content above `BsyncHttpBlobTransferOptions.MaxDirectUploadBytes` (default 8 MiB) goes in resumable
  chunks through the server even when the store offers a presigned URL, because a direct upload restarts from zero after
  any interruption.
- **Pins:** `MaintainOwnersAsync` resolves only explicitly named `app/` pins (`BsyncAttachments.MaintainPinsAsync` the
  `attachment/` pins of imports); your resolver returns Live, Released,
  Unknown or Unavailable, and only permanent Released allows removal. Never reuse owner ids or expire pins by age.
- **Bounded maintenance:** prefer `ReconcilePageAsync` and `CollectRetiredPageAsync` with persisted cursors over the
  full-list `ReconcileAsync`/`ListAsync`. Unknown files and abandoned partials are kept and count against capacity.

- **Recovery:** a locked key defers a job and retries it; after renewing credentials call `ResumeCredentialWaitsAsync()`;
  `ListAsync(state)` shows what waits or failed.

The Tasks sample releases a task's attachment pins once the server accepted the task. A simpler
attachments facade is planned (D7).

#### Offline packages and package sets

The publisher supplies an authorized `BsyncOfflinePackageManifest` of immutable documents and files. The device keeps
"latest known" separate from "in use": readers see the old or the new revision, never a mix, and the old one stays
usable while the new one downloads.

```csharp
await packages.StageAsync(manifest, ct);                         // local and durable, no network
var status = await packages.PrepareAsync(manifest.PackageId, TimeSpan.FromSeconds(20), ct);
// Later, including after a cold offline restart:
await using var snapshot = await packages.OpenActiveAsync(manifest.PackageId, ct);
await using var content = await snapshot.OpenAsync("document", ct);
```

- `PrepareAsync` resumes staging, drains downloads, verifies and activates within one budget, keeping the prior
  revision if required content is missing. `TryActivateAsync` activates content imported by another trusted path.
- `GetPreparationAsync` reports what the latest candidate still misses; `GetStatusAsync` verifies the active revision.
  For frequent UI refreshes use `GetLastVerificationAsync` and show the age of `VerifiedUtc`. Opening snapshots and
  items always verifies content.
- **Package sets** (root schema 2): mark optional children `Optional = true`; their absence does not block required
  children. Read `OptionalFailures` and the snapshot's `UnavailableOptionalChildren` (ADR-039).
- Retire old revisions explicitly after replacing their active and latest pointers.

The Tasks sample's server-published bundles ([`Bundles.cs`](../Samples/Tasks/Bit.Bsync.Samples.Tasks.Shared/Bundles.cs),
[`BundleEndpoints.cs`](../Samples/Tasks/Bit.Bsync.Samples.Tasks.Server/BundleEndpoints.cs): a pull-only collection plus
`UpdateBundlesAsync`, `GetActiveBundle`, `GetBundleStateAsync`) show the same idea with a server; old bundle revisions
are not garbage-collected server-side. The Notes apps' `ContentLibraryPanel` demonstrates prepare, interrupt, restart
and switch.

#### Integrity, repair and encryption

- **Repair:** re-import known-good bytes with `BsyncManagedBlobCache.ImportAsync`; the replacement is verified and promoted
  atomically, keeping pins (capacity must hold both copies). Package preparation also schedules repairs for providers
  implementing `IBsyncBlobCacheReplacement`; read the outcome with `jobs.GetRepairAsync(hash)`. Reopen after a repair.
- **Verification:** `BsyncBlobVerification.VerifyAsync(cache, hash, size, budget:, maximumContentBytes:, ...)` needs both a
  time and a byte allowance; only `Verified` proves the hash and length.
- **Encrypted cache (v1):** `BsyncEncryptedBlobCache` wraps a dedicated `BsyncFileBlobCache` or `BsyncBrowserBlobStore` with an
  `IBsyncLocalKeyProvider`, a versioned `BsyncLocalKeyReference` and `BsyncPlatformBlobEncryption` or
  `BsyncBrowserBlobEncryption.OpenAsync(js)`; wrap it in `BsyncManagedBlobCache`. Objects are limited to 16 MiB. Rotate with
  `RotateEncryptionAsync(hash)` and keep old key versions until every object has rotated (ADR-025). The managed cache
  rotates any inner cache implementing `IBsyncBlobCacheRotation` (this one, the chunked cache, or your own).
- **Chunked encryption (v2) is experimental.** `BsyncChunkedEncryptedBlobCache` adds bounded chunks, authenticated ranges,
  resumable rotation, bounded scrubbing (`ScrubAsync`) and quarantine (`RecoverAsync`). Its manifest does not yet bind
  completeness and final length (A9) and it has had no independent cryptography review (R5). Read ADR-028 first.
- **Retiring a key:** under exclusive account maintenance ownership, scan `GetKeyRetentionPageAsync` to the last page
  and keep every referenced key; also account for v1 objects, protected orchestration and backups (ADR-035).

#### External file services

[`VersionedFileBlobStore`](../Samples/Tasks/Bit.Bsync.Samples.Tasks.Server/VersionedFileBlobStore.cs) is a reference
`IBsyncBlobStore` that bridges the blob routes to an external file service. Implement `IVersionedFileService` only if the
service offers immutable versions, a trustworthy SHA-256 and length, idempotent completion under a supplied operation
id, and completion lookup. The adapter persists the operation id before `PutAsync` and calls `FindCompletionAsync` on
retry, so a lost reply reuses the same version. Derive authority from domain ownership (a file id or hash is not a
token), acquire service credentials per call, and keep operation ids for your replay horizon.
`VersionedFileBridgeTests` is the contract to adapt.

### Intents and recoverable work

Use an intent when an offline edit is an **action** ("complete", "approve", "send invoice") that must run exactly once
on the server. Use `BsyncRecoverableWorkflow` when local work spans several independently idempotent steps.

#### Modelling actions as intents

An intent is a document in its own collection; replaying state is harmless, replaying an action is not.

| Member | Set by | Meaning |
|---|---|---|
| `Id` | client | New per intent (GUID v7), never reused, so intents never coalesce. |
| `Kind`, target id, payload | client | What to do, to what. |
| `TaskRevision` | client | Target revision the user saw; `null` means "whatever it is now". |
| `State`, `Code`, `ExecutedBy` | **server** | `pending`, `executed` or `rejected`, a stable code, who executed it. |

1. **Create, never edit.** Later writes to an intent are rejected (`intent-immutable`).
2. **Execute in the accepting transaction.** The intents write handler changes the application tables and publishes
   the changed target (`IBsyncPublisher.UpsertAsync(scope, document, transaction)`) in one transaction (ADR-014).
3. **Record command identity with the domain change**, not only in transport receipts, so a new operation id cannot
   repeat a command; never purge those identities with receipts.
4. **Acceptance is not execution.** An intent that cannot run is still accepted, with `State = rejected` and a code.
5. **Take identity from `BsyncWriteContext.Caller`**, never from the payload.
6. **Wait for missing targets** with `BsyncWriteDecision.RetryLater(BsyncPushErrorCodes.DependencyMissing)`.
7. **Sync targets first**: with a `BsyncCoordinator`, declare the intents collection `DependsOn` the targets.

Show both the sync status (`GetItemStatusAsync`) and the execution state on the document. Reference:
[`TaskIntent`](../Samples/Tasks/Bit.Bsync.Samples.Tasks.Shared/TaskIntent.cs) and
[`IntentWriteHandler`](../Samples/Tasks/Bit.Bsync.Samples.Tasks.Server/IntentWriteHandler.cs).

`BsyncIntentRequest` and `BsyncIntentDefinition<TPayload>` give you a reusable, versioned request shape (JSON object payloads up
to 64 KiB, at most 64 prerequisite references):

```csharp
public sealed record AcknowledgePayload(string Revision);
[JsonSerializable(typeof(AcknowledgePayload))]
[JsonSerializable(typeof(BsyncIntentRequest))]
public partial class ActionJson : JsonSerializerContext;

var acknowledge = new BsyncIntentDefinition<AcknowledgePayload>(
    "acknowledge-revision", 1, ActionJson.Default.AcknowledgePayload);
var request = acknowledge.Create(Guid.CreateVersion7().ToString(), "document-7", "r5", new("r5"));
// Embed request in your replicated action document (Id = request.CommandId) and save it once.
// Server: match a registered definition, derive actor and scope from the authenticated context,
// and recheck permissions and the target revision inside the execution transaction.
```

Delivery uses the ordinary pending-operation queue. `BsyncIntentExecutionResult` is server-owned (overwrite submitted
results); `BsyncIntentStatus` keeps transport status and execution result separate, and a null result means unknown. To
cancel, send another command referencing the original. The contracts do not deduplicate execution; that is your
server's command ledger (a generic one is planned, C7).

#### External effects: the outbox recipe

When an accepted command must call an external service, use the optional SQL Server
[`BsyncExternalEffectOutbox`](../Bit.Bsync.Server.SqlServer/Workflows/BsyncExternalEffectOutbox.cs):

- `EnqueueAsync` in the same transaction as the domain change, command identity and queued result. Include your
  environment namespace in the scope so environments never share receiver idempotency keys.
- `DrainAsync` claims a bounded batch and calls the receiver with a stable idempotency key outside any transaction.
  Without receiver deduplication, delivery is at least once. The sender must recheck current permissions and take
  the actor from the command ledger.
- Claims last 30 seconds; five failures quarantine a row until you requeue it explicitly. Never delete completed
  identities. Install the table with `InitializeAsync` and register your own host worker.

The `DrainAsync(IBsyncExternalEffectReceiver, ...)` overload (`BsyncExternalEffectDelivery`) takes declared receiver
capabilities and decides on replay:

| Receiver observation | Next action |
|---|---|
| Confirmed success or rejection | Publish that result and acknowledge |
| Pending | Keep; look up again later |
| Definitively not executed | Send again after current authorization |
| Unknown, receiver deduplicates | Retry under the same key |
| Unknown, no deduplication | `ReconciliationRequired`; never resent automatically |
| Credentials unavailable | Keep queued without using the poison-attempt budget |

#### Recoverable multi-step work

Prefer one aggregate document when an edit needs one atomic local commit. For work spanning collections and blobs,
`BsyncRecoverableWorkflow` records a versioned step definition and progress before each step:

```csharp
var workflow = new BsyncRecoverableWorkflow(accountMetadata, account);
await workflow.RunAsync(workId, "attachment-publication/1", steps,
    TimeSpan.FromSeconds(20), cancellationToken);
```

- Each step gets a stable operation id and must deduplicate it: a crash after the effect, or a step returning after
  its deadline, repeats the step. Completed steps are skipped; permanent failures wait for `RetryFailedAsync`. There is
  no automatic compensation.
- Keep old definitions registered until their work completes; changing an existing workflow's version or step order is
  refused. Store step inputs in durable documents keyed by workflow id.
- Do not use it as a document outbox or a server command ledger.

### Accounts, local unlock and maintenance

Use this when your app supports several accounts, encrypts local data with keys that may be unavailable, or needs
periodic cleanup of caches and pins.

#### Account composition and local keys

`BsyncAccountComposition` registers an account's resources and opens fresh foreground or headless scopes over the durable
catalog and physical locks; register data resources before keys. Deletion takes exclusive ownership: register cache,
orchestration, scheduler and key callbacks with the coordinator, remove keys last, and make every callback safe to
replay. Lock and upgrade contracts: ADR-027.

`IBsyncLocalKeyProvider.AcquireAsync` retrieves an existing `BsyncLocalKeyReference` (account, key id, version) and returns
`Available`, `Locked` or `Unavailable`; it never provisions or replaces a key.

- In an `OpenReplica` factory, acquire the exact reference stored with the resource, use `access.Key` only to open,
  then dispose. A locked key throws `BsyncReplicaKeyUnavailableException`, which the coordinator reports without deleting
  data.
- Network credentials are separate (`BsyncCredentialRenewal`). The server enforces revocation on reconnect; it cannot erase
  content already available offline.
- **Provision** in the foreground under exclusive setup ownership: generate 32 random bytes, durably record the key
  reference, then store the key. Never overwrite an entry; a missing key is not permission to create a new database.

**MAUI:** `Bit.Bsync.Maui`'s `BsyncSecureStorageLocalKeys(SecureStorage.Default.GetAsync, SecureStorage.Default.SetAsync)` reads an
exact key from secure storage (stored under `BsyncSecureStorageLocalKeys.StorageName(reference)`, the name the 0.5 sample
used) and `ProvisionAsync(reference)` creates one in the foreground; a locked device reads as unavailable, which defers
background work instead of failing it. Do not use the older
`SecureReplicaKeys.GetOrCreateAsync` to reopen existing encrypted storage. Locked-device behavior is unverified.

**Browser:** the Notes PWA's *Offline unlock example* opens an encrypted notebook with a user-held 32-byte recovery
key; a wrong key keeps the existing database. Encryption covers persisted document payloads only (ids, timestamps,
indexes, orchestration metadata and blobs stay readable), and code running in the origin can read whatever is
unlocked. An encrypted IndexedDB store refuses plain values (A8); pass the key with the `encryptionKey` parameter of
`AddBrowserSyncCollection`, and change it with `BsyncIndexedDbEncryption.RotateKeyAsync` (keep both keys until it returns;
an interrupted rotation resumes when called again). With `UseBlazeDb`, a passkey can hold the key
([getting started](getting-started.md#encrypting-with-a-passkey)). Closed-tab sync
is unsupported (E5).

**Several tabs:** one tab holds the replication lease (Web Locks); the others are followers that read and write the same
replica. Tabs announce committed changes to each other over a BroadcastChannel, so a follower's views refresh as soon
as another tab changes data, and `NotifyLocalWriteAsync` in a follower makes the lease holder push at once. A lost
message only delays the refresh to the follower's next lease attempt (`FollowerRefresh`) or the push to the holder's
next interval. Other hosts can pass their own `IBsyncPeerChannel` through `BsyncSessionOptions.OpenPeerChannel`. The lease
stays with the tab that took it, even while that tab is hidden and throttled. A goal wait in a follower
(`SyncAsync(BsyncGoal.Complete, budget)` before signing out, for example) asks the lease holder to sync and completes when
the holder reports a run that started after the wait and left no work (`BsyncPeerSignal.Synced`); acceptance and pending
counts are read from the shared replica after each change the holder announces. A lost message makes the wait ask again at
the follower's next `FollowerRefresh`, or end with its budget.

With `UseBlazeDb(o => o.MultiTab = true)` every tab opens the account's BlazeDb replica instead: the tab holding BlazeDb's
writer lock writes it, and a follower reads a read-only replica of it. A follower runs each write on that replica in a
speculative BlazeDb transaction, which is always rolled back, and sends the rows it touched to the writer, which applies
them only if they are unchanged (otherwise the write runs again on fresh state). A write sent to a busy or frozen writer
lands exactly once: it carries a deadline the writer enforces before changing anything, so a write the writer did not
take up within 5 seconds never lands and runs again. After a change it reloads by replaying
only the log records the writer appended; only a checkpoint makes it read the whole database again. Neither a write nor a
reload copies the database ([getting started](getting-started.md#durable-storage-on-bitblazedb)).

#### Account maintenance

`BsyncAccountMaintenance` runs short, exclusive windows after foreground and background scopes are closed, yielding to
urgent work and checkpointing replay-safe pages:

```csharp
var runner = new BsyncAccountMaintenance(accounts, externalCatalog, timeProvider);
BsyncAccountMaintenanceStep[] steps =
[
    new("package-pins", "1", (scope, page, ct) => packages.ReconcilePinsAsync(scope, page, ct)),
    new("transfer-pins", "1", (scope, page, ct) => transfers.ReconcilePinsAsync(scope, page, ct)),
    new("cache-owners", "1", async (scope, page, ct) =>
        (await cache.ReconcileBuiltInOwnersAsync(scope, page, ct)).Progress),
];
var result = await runner.MaintainAsync(account, "cache-maintenance-v1", steps,
    TimeSpan.FromSeconds(2), hasUrgentWork,
    maximumItems: 64, maximumBytes: 64L * 1024 * 1024,
    dryRun: false, cancellationToken: stopping);
```

| Outcome | Meaning |
|---|---|
| `Completed` / `RemainingWork` | Finished / call again later (progress is checkpointed). |
| `Busy` | A live account user owns resources. |
| `UrgentWork` | `hasUrgentWork` asked to defer (base it on durable work). |
| `RequiresLargerBudget` | The next unit needs larger item/byte allowances; more time will not help. |
| `BudgetExpired` / `Failed` | Work preserved / a step failed. Caller cancellation throws. |

`dryRun: true` inspects a page without changing anything. Custom steps must be idempotent and honor the limits;
never register an unbounded legacy API or a network operation as a step. Changing step versions or order needs a new
plan name. Monitor `bsync.maintenance.runs{bsync.outcome}`. Design: ADR-029.

### MAUI and native background

Use the MAUI recipe for lifecycle-aware sync in a MAUI app, and the `Bit.Bsync.Maui` package (E4) when sync or transfers
must continue in the background. **Qualification state:** WorkManager background sync is qualified on the Android
emulator (API 36, x86_64) with the [MAUI sample](../Samples/Maui) (scenarios under
[Qualifying on devices](#qualifying-on-devices)). Physical Android devices, iOS and Mac Catalyst (BGTaskScheduler,
background URLSession) and locked-device key access are **not qualified**: those targets build, but no run has been
recorded (E6, R7).

#### .NET MAUI recipe

Copy [`MauiSync.cs`](../Samples/Maui/MauiSync.cs) into your app for the foreground lifecycle; background work comes from
the `Bit.Bsync.Maui` package (next section).

| Piece | What it does |
|---|---|
| `UseMauiLifecycle()` / `MauiSync.AttachAsync(session)` | Sync when internet returns, pause when windows stop, resume and sync when they return. |
| `MauiSync.RunInBackgroundAsync(session, account, budget)` | One budgeted sync of a session the background run opened itself (never the UI's); a session created with `StartReplication = false` needs `SetReplicationEnabledAsync(true)` first. |
| `BsyncSecureStorageLocalKeys.AcquireAsync(reference)` (`Bit.Bsync.Maui`) | Reads an existing versioned key (see above). |

```csharp
builder.Services.AddLocalSyncCollection<Note>(_ => new BsyncSessionOptions<Note> { /* ... */ }.UseMauiLifecycle());
using var key = await new BsyncSecureStorageLocalKeys(SecureStorage.Default.GetAsync).AcquireAsync(keyReference);
```

Connectivity is a hint; the session still reconciles on its interval. A paused session starts no sync run, so while the
app is in the background its pending writes are uploaded by background runs.

#### Background sync in an existing MAUI app

The [MAUI sample](../Samples/Maui) is the reference: a MAUI Blazor Hybrid app for Android, iOS, Mac Catalyst and Windows
whose own startup (`MainApplication`, `AppDelegate`, `App`) wires the pieces below; the background part is
[`NotesBackgroundSync.cs`](../Samples/Maui/NotesBackgroundSync.cs). The steps for an app that already has its own startup:

1. **Package.** Reference `Bit.Bsync.Maui` (it brings `Bit.Bsync.Offline` and `Bit.Bsync.Attachments`). Its Android, iOS and Mac Catalyst frameworks
   carry `BsyncWorkManagerScheduler`, `BsyncSyncWorker` and `BsyncProcessingTaskScheduler`; the plain `net10.0`/`net11.0`
   frameworks carry the runtime only. On `net10.0-android` it uses WorkManager 2.10.3, whose AndroidX Lifecycle line
   (2.9.2) is the one .NET MAUI 10 pins; `net11.0-android` uses WorkManager 2.12.0 (MAUI 11, Lifecycle 2.11).
2. **A durable account catalog** outside any replica you may delete (the sample: a `BsyncSqliteOrchestrationStore`,
   `background.db`, next to the replicas). The foreground registers an account in it when it opens the account's
   replica; a background run only reads it.
3. **Runtime configuration at bootstrap**, on every process launch, before the OS can deliver work:
   `BsyncBackgroundSyncRuntime.Current = new(openAccount, pendingAccounts)`.
   - Android: override `OnCreate` of your `MauiApplication`, call `base.OnCreate()` (it builds the MAUI app and its
     services; WorkManager starts the process this way without an activity), then create
     `new BsyncWorkManagerScheduler(this)` and configure the runtime from `IPlatformApplication.Current.Services`.
   - iOS and Mac Catalyst: override `FinishedLaunching` of your `MauiUIApplicationDelegate` (the services exist once
     `WillFinishLaunching` has run), configure the runtime and call `new BsyncProcessingTaskScheduler(identifier).Register()`
     before `base.FinishedLaunching` returns: registration after launch completes is refused.
4. **The account resolver** (`openAccount(storageKey, token)`) resolves the storage key only through the catalog and
   returns null (deferred) for an unknown account, an account being deleted or one whose resource lock is taken. It takes
   the account's lock shared, opens a **fresh** session of its own (never the UI's singleton, never a UI scope or access
   token), acquires existing keys only (never provisions one headlessly; a locked key surfaces as `KeyUnavailable` and the
   work is retried), and returns an `IBsyncBackgroundAccountScope` whose `ExecuteAsync` syncs within the token's budget.
   Check the replica's pending writes there and request work for them: that is how writes committed just before a crash
   are found. `pendingAccounts` returns at most 100 storage keys from the catalog.
5. **Android manifest.** Declare `INTERNET` and `ACCESS_NETWORK_STATE`; keep WorkManager's default initializer
   (`androidx.startup`): `BsyncSyncWorker` needs no `WorkerFactory`, and a custom configuration must not initialize
   WorkManager twice. For long-running work set `BsyncWorkManagerScheduler.ForegroundNotification` (a notification on a
   channel you create) and declare `FOREGROUND_SERVICE`, `FOREGROUND_SERVICE_DATA_SYNC`, `POST_NOTIFICATIONS` (requested
   at run time on Android 13 and later) and WorkManager's `SystemForegroundService` with
   `android:foregroundServiceType="dataSync"` and `tools:node="merge"`.
6. **iOS and Mac Catalyst Info.plist.** List the identifier in `BGTaskSchedulerPermittedIdentifiers` and add `processing`
   to `UIBackgroundModes`.
7. **Request work after the write is durable.** Local writes are committed to the replica before they return. When the
   app leaves the foreground with pending writes (the window's `Stopped`), call
   `new BsyncBackgroundWorkDispatcher(catalog).RequestAsync(new(account, priority, new(RequiresNetwork: true)), scheduler)`:
   it persists the request before it calls the OS. `Scheduled` means the OS accepted it, not that it ran.
8. **Reconcile on launch and resume**: `BsyncBackgroundSyncRuntime.Current.ReconcileAsync(TimeSpan.FromSeconds(25), token)`
   from the window's `Created` and `Resumed`. OS delivery is never guaranteed; this is the dependable path.
9. **Account deletion**: write a deletion fence to the catalog first (the resolver then refuses the account, also across a
   crash), cancel the OS work (`BsyncWorkManagerScheduler.CancelAsync(account)`, which cancels the unique work
   `bsync/{Account.StorageKey}`), take the account's lock exclusively (a run in progress holds it shared), delete the
   replica (`BsyncSession.DeleteReplicaAsync`), then remove the registration and the fence.

What is guaranteed: a write committed locally stays pending until the server acknowledges it; a background run never
acknowledges a request it did not finish (an execution lease and generation fence stop overlapping or stale runs);
every unfinished run (server unreachable, budget expiry, locked key, missing runtime, an error) asks WorkManager to retry
with exponential backoff (30 seconds, doubling); a deleted account is never reopened by a background run. What is not
guaranteed: when, or whether, the OS runs the work (constraints, Doze, App Standby buckets, battery saver, a force-stop
until the next launch); a foreground service for long-running work, which Android 12 and later start only while the app
is visible or has just left the foreground (otherwise the run continues as ordinary work with the 25-second budget); and
anything on iOS or Mac Catalyst, where `EarliestBeginDate` is a hint and the system decides.

#### Background dispatch

`BsyncBackgroundWorkDispatcher.RequestAsync` persists a request before calling an `IBsyncBackgroundWorkScheduler`; `Scheduled`
means a host accepted it, not that it ran. OS workers and the foreground fallback both call
`RunAsync(account, budget, execute)`, whose callback opens a fresh account scope, gets keys and credentials and does
bounded work. An execution lease and generation fence stop competing or stale runners.

The `Bit.Bsync.Maui` package holds the runtime, schedulers and downloads; it builds its Android, iOS and Mac Catalyst targets
by default on a host with the MAUI workloads (Android only on Linux; `-p:BsyncMauiPlatforms=false` builds the
platform-neutral frameworks alone). Besides the [MAUI sample](../Samples/Maui), the headless samples
[`Bit.Bsync.Samples.Background.Native`](../Samples/Background/Bit.Bsync.Samples.Background.Native),
[`Bit.Bsync.Samples.Background.Android`](../Samples/Background/Bit.Bsync.Samples.Background.Android) and
[`Bit.Bsync.Samples.Background.Apple`](../Samples/Background/Bit.Bsync.Samples.Background.Apple) use it and build with
`-p:NativeBackgroundTarget=net10.0-android` or `net10.0-ios` on an equipped host, or via the manually dispatched
[CI Bsync E2E](https://github.com/bitfoundation/bitplatform/blob/develop/.github/workflows/ci.bsync.e2e.yml) workflow (`qualification: native-background`). At bootstrap, including headless relaunch, configure
`BsyncBackgroundSyncRuntime.Current` with:

- an account resolver that reads the durable catalog, refuses deleted or signed-out accounts, takes the account
  lifetime lock and opens a **fresh** scope with existing keys (never create a key headlessly);
- a bounded enumeration (at most 100) of pending accounts from durable state.

Persist work before requesting the dispatcher, and call `runtime.ReconcileAsync(TimeSpan.FromSeconds(25), stopToken)`
on every foreground/resume: OS delivery is never guaranteed.

**Android:** `BsyncWorkManagerScheduler(applicationContext)` schedules unique work `bsync/{Account.StorageKey}` (policy
`KEEP`) with a network constraint and exponential backoff from 30 seconds, run by `BsyncSyncWorker` (Java name
`dev.bsync.maui.BsyncSyncWorker`, stable across versions; the 0.5 sample's
`com.bsync.samples.background.AccountSyncWorker` jobs are not picked up) with a 25-second budget. Configure the runtime in
`Application.OnCreate`, allow the WorkManager initializer (never initialize twice), declare `INTERNET` and
`ACCESS_NETWORK_STATE`, and call `scheduler.CancelAsync(account)` during account deletion. A locked key or any
unfinished run is retried with backoff; the worker never fails the work. For long transfers set
`BsyncWorkManagerScheduler.ForegroundNotification`: requests with priority 1 or more then run as long-running work in a
`dataSync` foreground service (declare `FOREGROUND_SERVICE`, `FOREGROUND_SERVICE_DATA_SYNC`, `POST_NOTIFICATIONS` and
WorkManager's `SystemForegroundService` with `foregroundServiceType="dataSync"`) with `ForegroundBudget` (nine minutes)
per run, when Android lets the service start (see the guarantees above).

**iOS/iPadOS:** list your identifier in `BGTaskSchedulerPermittedIdentifiers`, add `processing` to
`UIBackgroundModes`, and register one `BsyncProcessingTaskScheduler(identifier)` before launch completes (including headless
launches; Mac Catalyst the same). `EarliestBeginDate` is a hint. Locked-key availability depends on your keychain policy; return
KeyUnavailable and keep work, never prompt headlessly.

#### iOS background downloads (opt-in)

`BsyncUrlSessionBackgroundDownloads` with a per-account `BsyncBackgroundDownloadInbox` downloads large files through a background
URLSession. Background uploads are not supported.

1. On **every** launch, construct one inbox and one `BsyncUrlSessionBackgroundDownloads` per active account from the durable catalog.
2. `inbox.PrepareAsync(hash, size, pinOwner)`, get a presigned GET ticket from the server, then
   `downloads.ResumeAsync(id, ticket)`. Never give the OS session bearer tokens or cookies.
3. In `HandleEventsForBackgroundUrl`, route the exact identifier and call `downloads.HandleEvents(completionHandler)`.
4. On launch or resume, `inbox.DrainAsync(openFreshAccount, token)` verifies and imports; failures keep the spool. It
   imports outside the lock the download callback waits for, so downloads finishing meanwhile are kept. A download
   larger than the account's cache can hold is recorded as `too-large` and imported by a later drain once it fits.
5. Retry pending receipts from `inbox.ListAsync()` with fresh tickets; `ForgetAsync` completed ones.
6. Before deleting an account, await `downloads.InvalidateAsync()`, then delete its catalog entry, spool, cache and keys.

**The spool holds plaintext.** Set file protection and backup exclusion for spool and catalog, and do not enable this
where plaintext OS temporary files are forbidden.

#### Qualifying on devices

Before claiming device support, run OS-delivered jobs, kill and relaunch, expiry mid-upload, foreground overlap,
locked keys, revoked credentials, connectivity changes and long postponement, asserting that work stays pending after
every deferral; record simulator and hardware results separately. `dotnet build Bit.Bsync.Maui -f net10.0-android`
(or `-ios`, `-maccatalyst`) only compiles the package for the platform.

**Recorded: Android emulator, API 36** (`pixel_9_pro_-_api_36`, Google APIs Play Store x86_64 image, headless), 2026-12-08,
with the MAUI sample's Release build for `android-x64` against the Wasm sample's server on the development machine
(reached at `10.0.2.2:5000`). Evidence: the sample's logcat lines (tag `BsyncNotes`, and `Bsync` for the sessions),
WorkManager's own log tags (`WM-*`), `adb shell dumpsys jobscheduler`, WorkManager's diagnostics
(`adb shell am broadcast -a androidx.work.diagnostics.REQUEST_DIAGNOSTICS -p com.bsync.samples.notes`, tag
`WM-DiagnosticsWrkr`), the server's request log and a pull from the server. The sample's Android automation hooks write
a note (`adb shell am start -n com.bsync.samples.notes/com.bsync.samples.notes.MainActivity --es bsync.note TEXT`), set the
request priority (`--ei bsync.priority 1`) and delete the account's data (`--ez bsync.delete true`); `adb shell input
keyevent KEYCODE_HOME` sends the app to the background.

| Scenario | Result |
|---|---|
| A write made while the server is unreachable, then the app sent to the background | Passed. The window's `Stopped` requested the work (`Scheduled`); WorkManager ran `BsyncSyncWorker` at once, the run hit its 25-second budget (an unreachable host on the emulator's NAT does not refuse connections) and asked for a retry; retries followed the exponential backoff (30 s, then 60 s); after the server came back the next retry uploaded the note (`pushed 1`, a `push` in the server log, the note in a pull) while the launcher was the resumed activity. |
| Forcing the job (`adb shell cmd jobscheduler run -f -n androidx.work.systemjobscheduler com.bsync.samples.notes <job id>`, the id from `dumpsys jobscheduler`) | Passed once the backoff had elapsed (the job was ready but not yet started): the forced run uploaded at once. During the backoff WorkManager declines the forced start ("Delaying execution ... because it is being executed before schedule") and keeps its schedule. On API 34 and later the job namespace (`-n`) is required. |
| Process killed in the background (`adb shell am kill`) with a retry pending | Passed. When the backoff ended, the system started the process for WorkManager's `SystemJobService` (no activity), `MainApplication.OnCreate` configured the runtime, and the worker uploaded the note. |
| `adb shell am force-stop` with a retry pending | Passed, as Android defines it: force-stop removes the app's jobs, so nothing runs until the user opens the app again; on that launch WorkManager logged "Application was force-stopped, rescheduling" and the job was back before the app made a new request. The foreground reconciliation found the lease of the killed run still held (30 s) and left the work to the rescheduled job, which uploaded once the lease expired and the server was back. |
| Offline (`adb shell svc wifi disable` and `svc data disable`) | Passed. The request was accepted while offline; the job stayed waiting on its `CONNECTIVITY` constraint and did not run for the 55 seconds the device stayed offline; one second after `svc wifi enable` WorkManager ran it unforced and it uploaded the note. |
| Account deletion (`--ez bsync.delete true`) with a retry pending | Passed. The deletion fenced the account, waited for the foreground reconciliation that held the account's lock (until its budget ended), canceled the work: WorkManager's diagnostics went from `ENQUEUED` to `CANCELLED` for the unique name `bsync/{StorageKey}` and the job left `dumpsys jobscheduler`; the replica was deleted and, with the server back, no push arrived and the note never reached the server. A note written afterwards (a new, empty replica) uploaded normally. |
| Long-running work (priority 1, `ForegroundNotification` set, `POST_NOTIFICATIONS` granted) | Passed while the app had just left the foreground: the work ran in WorkManager's `SystemForegroundService` (`isForeground=true`, type `dataSync`, the sample's notification) with the nine-minute budget and uploaded after 30 seconds, past the ordinary budget. A retry after the backoff found Android refusing the foreground service (`Background started FGS: Disallowed`); the worker threw and WorkManager marked the unique work `FAILED`, never to retry it. Fixed in 0.6.0 ([changelog](engineering/history.md)): the run continues as ordinary work with the 25-second budget, ends in `RETRY`, and a later retry uploaded the note. |

A run right after the server restarted sometimes failed on a connection the Android HTTP stack had kept from before the
restart (`Socket closed`); like every failure it ended in a retry, and the retry uploaded.

Not qualified: physical Android devices, Doze and App Standby restrictions over hours, battery saver, reboot
(`RECEIVE_BOOT_COMPLETED` rescheduling), locked-device key access, and everything on iOS and Mac Catalyst
(BGTaskScheduler, background URLSession), which needs a Mac.

---

## Part 2 — Operating Bsync

### Observability

Use this to wire Bsync's traces, metrics and logs into your monitoring, choose alerts, and collect a redacted
diagnostic report from a device.

Bsync uses `ActivitySource` and `Meter`; the Blazor session and ASP.NET Core endpoints log through `ILogger`. No tag
carries document contents, document or account ids, hashes or endpoints.

```csharp
builder.Services.AddOpenTelemetry()
    .WithTracing(t => t.AddSource(BsyncDiagnostics.SourceName))                         // "Bsync"
    .WithMetrics(m => m.AddMeter(BsyncDiagnostics.SourceName, BsyncEndpoints.MeterName)); // + "Bsync.Server"
```

Name each engine with `BsyncOptions<T>.DiagnosticsName` (low cardinality). In-process OpenTelemetry export is tested;
export to a networked OTLP collector and browser-side export are not verified.

#### Client (`Bsync` meter)

| Instrument | Tags | Meaning |
|---|---|---|
| `bsync.push.operations` | `bsync.name`, `bsync.outcome` (`accepted`, `conflict`, `rejected`, `retry-later`, `missing`), `bsync.duplicate`, `error.type` | Operations sent and the answer. |
| `bsync.pull.changes` | `bsync.name` | Server changes applied. |
| `bsync.conflicts` | `bsync.name`, `bsync.decision` (`use-master`, `use-resolved`, `keep-fork`, `defer`) | Conflict decisions. |
| `bsync.resets` | `bsync.name`, `bsync.reason` (`epoch`, `scope-changed`, `expired`) | Replica resets. |
| `bsync.run.duration` (s) | `bsync.name`, `bsync.operation` (`sync`, `pull`, `push`), `bsync.result`, `error.type` | Replication run duration. |
| `bsync.queue.depth`, `bsync.queue.oldest_age` (s) | `bsync.name` | Unconfirmed local changes and the oldest one's age. |
| `bsync.issues` | `bsync.name`, `bsync.issue` (`conflict`, `rejected`, `blocked`) | Documents waiting for a person. |
| `bsync.blob.bytes`, `bsync.blob.transfers` | `bsync.direction`, `bsync.result` (`complete`, `failed`, `corrupt`) | Attachment traffic; `corrupt` = hash mismatch. |
| `bsync.query.materialized`, `bsync.query.returned` | `bsync.query.mode` | Local query cost. |

Spans `bsync.sync`, `bsync.pull` and `bsync.push` carry counts and `result`; failures set error status and `error.type`,
and resets add a `bsync.reset` event. A session's run pulls and then pushes, so it emits a `bsync.pull` and a
`bsync.push` span (and run duration); `bsync.sync` comes from a direct `BsyncEngine.SyncAsync`. Session logs (category
`Bsync.SyncSession`): `SyncStateChanged` (1), `SyncProtocolError` (2) and `SyncUnexpectedError` (3; the session reports
`AttentionRequired`, keeps work and retries). Override the logger with `BsyncSessionOptions.Logger`.

#### Server (`Bsync.Server` meter and log category)

| Instrument | Tags | Meaning |
|---|---|---|
| `bsync.server.requests` | `bsync.collection`, `bsync.endpoint` (`pull`, `push`, `hints`), `bsync.result` | Every protocol request. |
| `bsync.server.push.operations` | `bsync.collection`, `bsync.outcome`, `bsync.duplicate` | Operations decided. |
| `bsync.server.request.duration` (s, histogram) | `bsync.collection`, `bsync.endpoint` (`pull`, `push`, `pull-batch`, `push-batch`, `stream`), `bsync.result` | Latency of each request and of each batch part (`canceled` when the client went away). |
| `bsync.server.hints.subscribers` (up-down) | `bsync.collection` (`*` for a group's multiplexed stream) | Open hint streams. |
| `bsync.server.blob.bytes`, `bsync.server.blob.requests` | `bsync.direction`, `bsync.endpoint`, `bsync.result` | Blob traffic through the server (presigned traffic excluded). |
| `bsync.server.push.repeated_unavailable` | `bsync.collection` | A push answered 503 again for the same operations: a replica stuck resending it; logged as `SyncPushRepeatedlyUnavailable` at the third failure. |
| `bsync.authority.push.lock_wait` (s, histogram; meter `Bsync`) | `db.system` (`postgresql`, `mssql`) | Time to take the feed lock and load a push's rows: feed contention. |
| `bsync.authority.pull.versions_behind` (histogram; meter `Bsync`) | `db.system` | Versions of its feed a caller still had to pull after a page: replication lag. |
| `bsync.authority.operation_failures` (meter `Bsync`) | `error.type` (`server-error`, `invalid-document`) | Operations rejected because application code or a stored document failed (A3): poison operations. |

Logs: `SyncRequestRefused` (1; Information for 4xx, Warning for 5xx) and `SyncAuthorityFailed` (2, Error; the client
gets a retryable `503 unavailable`).

Tracing: the `Bsync.Server` activity source (`BsyncEndpoints.ActivitySourceName`) starts one activity per pull, push,
pull batch and batch part (`bsync pull`, `bsync push`, `bsync pull-batch`), tagged like the metrics, with an error status
for any result other than `ok`. Add the source to your OpenTelemetry tracer (`AddSource("Bsync.Server")`) and the meter
(`AddMeter("Bsync.Server")`). Feed-lock wait and replication lag per scope are not measured yet (O1).

#### Offline metrics

Create one `BsyncOfflineMetrics` per account metadata store per process, call `RefreshAsync` periodically with a record
limit, and dispose on account close. Callbacks read cached aggregates only.

| Metric | Meaning |
|---|---|
| `bsync.transfer.backlog`, `bsync.transfer.pending_expected_bytes` | Non-terminal jobs (including ones needing intervention) and their full sizes. |
| `bsync.transfer.oldest_known_age`, `bsync.transfer.unknown_age` | Oldest pending job; count without a timestamp. |
| `bsync.cache.reserved_bytes`, `bsync.cache.pinned_reserved_bytes`, `bsync.cache.capacity_refusals` | Reservations and hard-budget refusals. |
| `bsync.blob.verified_bytes`, `bsync.blob.repair_queued`, `bsync.blob.repairs` | Verification and repair activity. |
| `bsync.package.last_verified{bsync.readiness}` | Last persisted package verifications. |
| `bsync.background.pending`, `bsync.background.last_outcome` | Durable background requests. |
| `bsync.offline.snapshot.oldest_age`, `bsync.offline.snapshot.partial` | Staleness and truncation of the snapshot itself. |
| `bsync.maintenance.runs{bsync.outcome}` | Account maintenance outcomes. |

Collect snapshot age/partial with the backlog metrics; counts are approximate. Never sum page histograms
(`bsync.cache.protected_page_bytes`) as cache size. `bsync.execution.stops{bsync.reason,bsync.operation}` counts
cancellation (`caller_canceled`), deadline (`budget_expired`) and `lease_lost` signals per budgeted operation; they nest,
so filter by operation and never sum them (ADR-030 to ADR-034).

#### Replica audit and diagnostic export

- With `BsyncEndpointOptions.ReplicaAudit` (`BsyncInMemorySyncReplicaAudit` or `BsyncSqlServerReplicaAudit`, table
  `bsync.replica_acknowledgements`), the server records which checkpoint each replica reached; `GetAsync(replica)`
  proves what a device held and when. Replica ids come from clients, so a caller can add an acknowledgement per
  completed pull under ids of its choosing: purge by age with `AddSyncRetention(o => o.ReplicaAudits.Add(audit))`
  (or call `PurgeAsync(before)` on a schedule). Listed audits keep acknowledgements for `ReplicaAuditHorizon`, 400
  days by default: set it to as long as you must prove what a device had. To keep them forever, set
  `ReplicaAuditHorizon = null` or do not list the audit. A replica whose acknowledgements were all purged is no longer
  listed as quiet. The SQL Server audit deletes 1,000 rows per statement, one instance at a time, and adds an index on
  `acknowledged_at` to a table an earlier version created the first time it is used.
- `await BsyncOfflineDiagnosticExport.ExportJsonAsync(accountMetadata, recordLimit: 1000)` returns allowlisted aggregate
  counts only (transfers, workflows, background, cache, read models), never identities, endpoints, payloads or error
  text. The scan is bounded (1–10,000 records, `Truncated` when partial) and live, not a snapshot. Aggregate volumes
  are still application data.

#### What to alert on

- `bsync.queue.oldest_age` growing: uploads are not getting through.
- `bsync.push.operations{outcome="rejected"}` by `error.type` (validation, permission, `clock-skew`).
- `bsync.conflicts{decision="defer"}` and `bsync.issues`: decisions waiting for users.
- `bsync.resets` by reason: expected after a restore or permission change, suspicious otherwise.
- `bsync.server.requests{result="unavailable"}` with `SyncAuthorityFailed` logs, and
  `bsync.server.push.repeated_unavailable` for replicas stuck behind them.
- `bsync.authority.push.lock_wait` p95 rising: writers of one feed (tenant) contend; `bsync.authority.operation_failures`
  above zero: a hook, handler or stored document is broken.
- `bsync.blob.transfers{result="corrupt"}` or `bsync.server.blob.requests{result="blob-hash-mismatch"}`.
- `bsync.transfer.backlog` and `bsync.cache.capacity_refusals` rising (caches filling, B4).

### Disaster recovery and stuck replicas

Use this runbook when a server database is restored, retention needs planning, a device store is damaged, or changes
do not reach the server. Design: ADR-013 in [architecture](engineering/architecture.md).

#### 1. Restoring the server from a backup

The authority must start a new **epoch** (older checkpoints get `reset-required`, reason `epoch`), never reuse a
version (continue above a **version floor**), and keep the receipts in the backup. Record each feed head
(`GetHighestVersionAsync(scope)`, or `bsync.feeds.sequence` on SQL Server) at least as often as you take backups.

1. Stop the server processes (or enter maintenance mode).
2. Restore the application database (`RESTORE DATABASE`, `pg_restore` or point-in-time); the `bsync` schema and your
   tables return to the same point.
3. Before serving requests, call once `await authority.BeginNewEpochAsync(floor);` (or `POST {admin}/epoch` with
   `{ "versionFloor": floor }`) with `floor` above every recorded version plus a margin. The new epoch alone is not
   enough: a replica's pending change keeps the base version it was made on, from the lost history, and if the restored
   server issued that version again for another state, the change would be accepted over it without a conflict. The
   floor is never guessed: the admin route refuses a body without `versionFloor`, and the in-memory authority refuses
   `RestoreFrom` without `VersionFloor`. Pass the backup's own head only when nothing was committed after the backup.
4. Start the processes. Replicas reset on their next sync and upload their pending work again.
5. Watch `bsync.resets{reason="epoch"}` and `bsync.server.push.operations{outcome="Conflict"}` for a few hours.

Replicas keep unsynchronized edits and kept conflicts; a replayed upload is answered from its receipt. Clean copies of
documents created after the backup are hidden as `MissingAfterReset`, not deleted. The floor also applies to feeds
first created after the restore (on PostgreSQL from 0.6.0, stored as `version_floor` in `bs_meta`; earlier PostgreSQL
versions restarted such feeds at version 1).

The drills `PostgreSqlRestoreDrillTests` (with `pg_dump -Fc` and `pg_restore` into a new database) and
`SqlServerRestoreDrillTests` (`BACKUP DATABASE … COPY_ONLY` and `RESTORE … WITH REPLACE` through the server's own
backup folder) run this procedure end to end in CI (O6): a write after the backup is lost, a replica that saw it resets
and hides it, an offline edit made before the restore is uploaded and accepted, and its version is above the floor.
Use them as the script for your own drill: replace the test database with a copy of production.

#### 2. Retention of tombstones and receipts

- `PurgeTombstones(throughVersion)` raises the retention horizon; older replicas reset (`expired`), and edits based on
  purged documents are rejected with `base-expired`.
- `PurgeReceipts(throughVersion)`: keep receipts longer than the longest offline period with unsent work, otherwise a
  resend that had succeeded comes back as a conflict. The replica recognizes one that still carries its own write (a
  timestamp its own engine instance issued, or for a shared node the timestamp and the content) and takes it as
  accepted; once someone else wrote the document too, its conflict policy runs,
  told that the change may already be applied (`BsyncConflictContext.MayAlreadyBeApplied`: the three-way merge by
  default keeps a counter changed on both sides for a decision instead of counting it twice, and a handler of your own
  must not apply a change that is not idempotent again). A create whose answer was lost is parked with `outcome-unknown`
  instead of being resent once the server's history may have moved past it, since a resend could bring back a document
  deleted since.
- `AddSyncRetention` purges on a schedule (`MaxOfflineHorizon` default 45 days; `ReceiptHorizon` never shorter). Its
  samples live in memory, so after a restart nothing is purged for one horizon; run it in one process (P4, C10).
  Without it, schedule `PurgeTombstonesAsync`/`PurgeReceiptsAsync` per scope yourself.
- The database authorities delete in batches of at most 1,000 rows per table, each committed on its own (a tombstone
  batch also holds the feed's lock and raises the horizon over what it removed), so a large purge never makes SQL Server
  lock a whole table and delays a feed's pushes by one batch at a time.

#### 3. Access changes

When a user's visible set changes, `ScopeFingerprint` changes and the next pull resets with `scope-changed`; the
replica removes documents it may no longer see from the device only. Records with local changes or kept conflicts are
never removed. With read membership (ADR-015) or sync rules, removals arrive as ordinary changes when a write takes a
reader out of `Readers` or a document out of a caller's buckets. `CanRead` only filters pages, with or without them: a
document it starts refusing after a write (a rule on its content, such as "drafts are for their author") stays on the
devices that pulled it before, because the authority cannot tell who holds it, and a removal for every refused document
would reveal documents the caller never saw. Keep `CanRead` independent of content that changes, and derive readability
from the content with `Readers` or sync rules instead: drafts, for example, with
`Readers = d => d.IsDraft ? [d.Author] : d.Members`.

#### 4. A damaged SQLite database

Symptoms: `SqliteException` 11 (`SQLITE_CORRUPT`) or 26 (`SQLITE_NOTADB`).

1. Stop the engine and dispose the store.
2. `var problems = await BsyncSqliteStoreRecovery.CheckAsync(path);` (empty means sound).
3. `var report = await BsyncSqliteStoreRecovery.RebuildAsync(path);` (`DamagedCopy`, `SalvagedRecords`,
   `DiscardedRecords`, `ReadError`, `Complete`).
4. Reopen (a new replica id, so derive the clock node from the new incarnation) and sync.

The rebuild keeps readable records with local work and their operation ids, kept conflicts, rejections and the clock
high-water mark; clean data is pulled again. It builds the new database beside the file and moves the damaged file
aside only once the new one is complete, so a rebuild that fails or is cancelled leaves the file as it was: run it
again. Rows on unreadable pages are lost and cannot be counted. The damaged copy
holds user data: protect it and delete it when support is done.

#### 5. Lost browser storage

If the browser evicts IndexedDB or the user clears site data, the replica repopulates from the server, but
**unsynchronized work is lost**. The browser registration asks for persistent storage when it opens a replica and, after
a refusal, again every `PersistenceRetryInterval` (one hour), because browsers grant it later (Chromium once the site is
installed or used often; Firefox asks the user). `BsyncStatus.PersistentStorage` reports the answer, `BsyncStatus.Storage`
the browser's estimate of use and quota, and `BsyncStatus.StorageNearlyFull` turns on at `StorageWarningFraction` (80 %)
of the quota (E3). Show them, and sync and free space before the quota runs out.

- **Safari and other WebKit browsers** delete all script-writable storage of a site the user has not interacted with
  for seven days of browser use, unless the site is installed to the home screen (a web app). A replica left alone that
  long loses whatever it had not pushed. Ask iOS and macOS users to install the app, and keep work small and pushed.
- **Private windows** discard storage when they close; quotas there are small.
- **Sync is foreground-only in browsers** (E5). Timers are throttled or frozen in background tabs and nothing runs once
  every tab is closed. The session syncs again when a tab becomes visible or the network returns. Background Sync
  (`SyncManager`) exists only in Chromium and runs a service worker, not the .NET runtime, so Bsync does not use it;
  a service worker could at most wake an open tab. Native hosts schedule background work instead (`Bit.Bsync.Maui`, E4).

#### 6. A stuck queue

| Situation | How to see it | What to do |
|---|---|---|
| Rejected change | `GetRejectedAsync`, `BsyncItemState.Rejected` | Fix the cause, then `RetryRejectedAsync` / `RetryAsync`, or `RevertAsync`. |
| Kept conflict | `GetConflictsAsync`, `BsyncItemState.Conflicted` | `ResolveConflictAsync` (e.g. `BsyncThreeWayMerge`) or `DiscardConflictAsync`. A conflict's `Earlier` lists undecided local changes of earlier conflicts the decision also settles. |
| Transient failures | `BsyncStatus.State` `Offline` | Nothing; the session backs off and honors `Retry-After`. Once that has passed, `RequestSync` (or an edit, or the network returning) retries at once. |
| `upgrade-required` | `BsyncStatus.State` `AttentionRequired` | Ship the app update; local work is kept. |
| Held by `ReadyToPush` | Item stays `Pending` | Check transfer jobs and credentials. |
| Moving work to a new store | `ExportLocalChangesAsync` | `ImportLocalChangesAsync`, then sync. |

A deterministic server failure (such as a throwing validator or write handler) rejects that operation with
`server-error` (A3): the change is parked as rejected; fix the server, then `RetryRejectedAsync`. So does a constraint the
handler violates. Infrastructure failures (a database that is unreachable or times out) stay a retryable 503; look for
repeated `SyncAuthorityFailed` logs, which carry the cause. A new
document parked with `outcome-unknown` was sent before an answer was lost, and the server's history moved past it since
(a reset, or a tombstone purge): it may have been created and deleted meanwhile, so let the user choose between
`RetryRejectedAsync` (create it again) and `RevertAsync` (discard it). Editing or deleting it meanwhile keeps it parked.

#### 7. Schema roll-outs

- **Store schema** upgrades in place on first open and keeps pending work; a database from a newer app is refused
  untouched (`BsyncSqliteStoreSchemaException`, IndexedDB `outdated`) when it is opened, and a SQLite or Bsqlite store
  of 0.6.0 or later that already holds it open is refused at its next write. Never share one database between app
  versions.
- **Domain schema:** deploy a server with `SupportedSchemas = { "notes-v1", "notes-v2" }`, ship the app with
  `SchemaId = "notes-v2"`, and drop `notes-v1` when old clients are gone (they stop with `upgrade-required`).
- Keep documents JSON-compatible (`[JsonPropertyName]`, `[JsonExtensionData]`, `BsyncDocumentUpgrade.TryTake` in
  `IJsonOnDeserialized`) and drain upload queues before changing a shape.
- **Schema histories (C5):** describe each shape change once and let the server serve every client in its own shape:

  ```csharp
  var notes = new BsyncSchemaMigrations("notes-v2",
  [
      BsyncSchemaMigration.KeepingUnknown("notes-v1", "notes-v2",
          up: d => { d["Heading"] = d["Title"]?.DeepClone(); d.Remove("Title"); },
          down: d => { d["Title"] = d["Heading"]?.DeepClone(); d.Remove("Heading"); d.Remove("Done"); }),
  ]);
  app.MapBitBsync(schemas => new BsyncEndpointOptions { SupportedSchemas = schemas, Migrations = [notes], ResolveScope = … });
  ```

  Stored documents stay in the current shape; a version 1 client's edit keeps `Done`, which it does not know. On the
  device, `BsyncOptions.Upgrade` converts what an older app stored on read (conflicts and rejections included) and
  before a new upload is prepared, and `engine.UpgradeStoredAsync(after)` rewrites the replica in pages when convenient.
  The delegate keeps `Id`, `UpdatedAt` and `Deleted`. Neither rewrites a pending operation: one an older app version
  prepared is resent in its stored shape, so the server's receipt still recognizes it.

#### 8. Capacity (SQL Server)

Writes to one feed (usually a tenant) are serialized by the feed lock (ADR-005), so plan for the busiest feed; pulls
take no feed lock. Storage is one row per document, a receipt per accepted operation and tombstones until purged, plus
one `bsync.document_access` row per principal per document with read membership. Watch page latch waits on
`bsync.feeds` when one feed takes most writes. Measured figures are in the benchmark section of this guide.

#### Operator API (O2)

`app.MapBitBsyncAdmin(replicaAudit).RequireAuthorization("operators")` maps, under `sync/admin`:

| Route | Answer |
|---|---|
| `GET collections` | Per collection: epoch, and per scope the head version, the retention horizon and the kept receipts (accepted, conflicts, rejections). Rejections per scope rising point at a validator or handler refusing a client. |
| `POST epoch` `{ "versionFloor": n }` | Starts a new epoch on every collection's authority (the restore procedure above). `versionFloor` is required; without it the route answers 400. |
| `GET replicas/{replica}` | That replica's acknowledged checkpoints. |
| `GET replicas?quietSince=2026-11-01T00:00:00Z` | Replicas whose last acknowledgement is older: devices that stopped syncing. |

It reaches every tenant, so it answers 403 until its group names an operator policy or roles: a plain
`.RequireAuthorization()` (any signed-in user) is not enough, and neither is a policy that requires nothing but an
authenticated user (`RequireAuthenticatedUser()`, or the default policy under a name). The policies the group names are
combined as ASP.NET Core combines them and must require a role, a claim or a requirement of your own. It also answers
403 when its group, or a group enclosing it, allows anonymous callers (`AllowAnonymous`), whatever policies it names.

#### 9. Rate limits and quotas (O4)

The route group that `MapBitBsyncCollection` or `MapBitBsyncCollections` returns takes ASP.NET Core's rate limiter. Partition by
what you want to protect: the scope (a tenant's share of the database) and the principal (one device or user that
misbehaves). Push and pull are cheap to retry, so answer limits with `429` and a `Retry-After`; the replica backs off
and resends the same operation ids, so nothing is lost or applied twice.

```csharp
builder.Services.AddRateLimiter(limits =>
{
    limits.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    limits.OnRejected = (context, _) =>
    {
        context.HttpContext.Response.Headers.RetryAfter = "5";
        return ValueTask.CompletedTask;
    };

    // Per tenant: 600 requests a minute shared by all of a tenant's devices.
    limits.AddPolicy("bsync-tenant", http => RateLimitPartition.GetSlidingWindowLimiter(
        http.User.FindFirst("tenant")?.Value ?? "anonymous",
        _ => new SlidingWindowRateLimiterOptions { PermitLimit = 600, Window = TimeSpan.FromMinutes(1), SegmentsPerWindow = 6 }));

    // Per user: 10 requests a second, bursts of 40.
    limits.AddPolicy("bsync-user", http => RateLimitPartition.GetTokenBucketLimiter(
        http.User.Identity?.Name ?? http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new TokenBucketRateLimiterOptions { TokenLimit = 40, TokensPerPeriod = 10, ReplenishmentPeriod = TimeSpan.FromSeconds(1) }));
});

app.UseRateLimiter();
app.MapBitBsyncCollections(options, group => group.Add("notes", authority, json))
   .RequireRateLimiting("bsync-tenant")
   .RequireRateLimiting("bsync-user");
```

- Hint and page streams (`/hints`, `/stream`) are long-lived. One caller (scope and user; without a user id, the remote
  address, and without one either, the connection) holds at most `BsyncEndpointOptions.MaxStreamsPerCaller` (32) at a
  time across the routes of one options object; one more gets `429 rate-limited` with a `Retry-After`. Behind a reverse
  proxy, call `UseForwardedHeaders` so callers without a user id are counted per client, not as the proxy. Keep
  `MaxHintStreamLifetime` so each reconnect is authorized again: a stream also ends when the caller's authentication
  ticket expires (`ExpiresUtc`, set by cookie and JWT bearer authentication) and when `ResolveScope`, asked again before
  anything is sent after a wake (at most once a second per stream), no longer answers its scope, so a resolver that
  checks membership or revocation cuts a revoked caller off at the next change. Revocation that none of
  these sees takes effect within the lifetime (one hour): lower it if that is too long. An idle stream sends a comment
  line every `HintKeepAlive` (15 seconds); keep it below the shortest idle timeout of the proxies on the way.
- Hints follow read membership: with `Readers`/`PrincipalKey`, a commit wakes only the streams of the principals whose
  access it touched. With sync rules, the client names the subscriptions its replica holds on its hint and page streams
  (feature `hint-subscriptions`); the server resolves them as a pull does, ignores those the caller may not hold, and
  wakes the stream only on commits that touched one of their buckets. It resolves them again before it sends anything
  after a wake (at most once a second): a caller who lost a bucket since the stream opened is cut off before anything is
  sent, and reconnects with what it may hold now. A hint request names at most 64 subscriptions; a client that holds
  more, or whose list would exceed 6 KiB encoded, names none. A hint stream that names no subscriptions (a client before
  this feature, or one of your own) still wakes on every commit of its scope, so its caller learns when someone in the
  tenant wrote, though never what, and the first such stream of each collection logs the warning
  `SyncHintsWithoutSubscriptions` (event 6). Once every client is 0.6.0 or later, set
  `BsyncEndpointOptions.RequireHintSubscriptions = true`: such a stream then listens as if it named an empty list, and
  wakes only on commits the server cannot attribute to a bucket. A `CanRead` predicate cannot be evaluated per stream,
  so with `CanRead` but neither `Readers`/`PrincipalKey` nor sync rules every stream of the scope wakes on every commit.
  Mapping hints for such a
  collection logs the warning `SyncHintsBypassReadFilter` (event 5, category `Bsync.Server`) naming the collection
  (`IBsyncCommitNotifier.HintsBypassReadFilter`). If that timing is sensitive, express the read rule as membership or
  sync rules, or turn `Hints` off (clients then sync on their interval). Commits the server cannot attribute (from
  another instance through PostgreSQL `NOTIFY` or SQL Server polling, or published with `IBsyncPublisher`) name no
  principals and wake every stream of the scope.
- Quotas on size come from the protocol limits: `MaxOperationsPerPush`, `MaxRequestBodyBytes`, `MaxDocumentBytes` and
  `MaxPageBytes` (P2). A quota on the number of documents per tenant belongs in a `Validator` or `CanWrite` hook that
  rejects with your own error code (the replica parks the write and shows it). Keep codes to 256 characters: a longer
  one is answered `server-error`, as a hook that throws is.
- Watch `bsync.server.requests{result="rate-limited"}`, if your rejection handler writes a problem body with that code,
  or the rate limiter's own metrics (`aspnetcore.rate_limiting.*`).

#### 10. Production checklist

- A database authority (PostgreSQL or SQL Server). `BsyncInMemorySyncServer` and `BsyncScopedAuthority` are for tests, samples
  and in-process hosting: they keep everything in memory forever and sort whole collections under one lock (P8).
- Backups and a **tested** restore that starts a new epoch with a version floor.
- Receipt retention longer than the longest offline period; a tombstone retention users understand.
- Alerts on rejections, conflicts and `bsync.server.requests{result="unavailable"}`.
- Scopes resolved from authenticated claims, `AllowAnonymous` off and no `SharedScope` warning in the startup log (A1).
- A scheduled blob garbage-collection job if you use attachments.

### Release process

Bit.Bsync ships with the rest of bitplatform's packages and takes their version (`ReleaseVersion` in
`src/Bit.Build.props`). There is no separate Bsync release:

1. Breaking changes and data or wire compatibility notes go into the pull request description, from which the
   bitplatform release notes are written; record lasting compatibility decisions in
   [the architecture decisions](engineering/architecture.md).
2. [CI Bsync](https://github.com/bitfoundation/bitplatform/blob/develop/.github/workflows/ci.bsync.yml) builds, tests
   and packs every package on each pull request. Before a release, run
   [CI Bsync E2E](https://github.com/bitfoundation/bitplatform/blob/develop/.github/workflows/ci.bsync.e2e.yml) (also
   part of *All Utilities E2E CI*): browsers, PostgreSQL, SQL Server, package consumers and, on demand, the
   qualification jobs.
3. `cd.nuget.packages.yml` (releases) and `cd.prerelease.nuget.packages.yml` (prereleases) pack and publish the
   packages with the other bitplatform packages.

The ten-consecutive-green-runs gate on Windows, Linux and macOS is not yet met (R1).

#### Validating packages locally

Use an empty `artifacts/packages` feed (under `src/Utilities/Bsync`); a NuGet cache keeps a version once restored, so
clear `~/.nuget/packages/bit.bsync*` between packs of the same version.

```bash
for p in Bit.Bsync Bit.Bsync.Testing Bit.Bsync.Attachments Bit.Bsync.Offline Bit.Bsync.Blazor Bit.Bsync.Storage.IndexedDb Bit.Bsync.Attachments.Browser Bit.Bsync.Storage.Sqlite \
         Bit.Bsync.Server.AspNetCore Bit.Bsync.Server.EntityFrameworkCore Bit.Bsync.Server.PostgreSql Bit.Bsync.Server.SqlServer; do
  dotnet build $p -c Release -p:GeneratePackageOnBuild=false
  dotnet pack $p -c Release -o artifacts/packages; done
version=$(ls artifacts/packages/Bit.Bsync.Storage.Sqlite.*.nupkg | sed -E 's|.*/Bit\.Bsync\.Storage\.Sqlite\.(.*)\.nupkg|\1|')
dotnet test --project Tests/PackageConsumers/Bit.Bsync.PackageConsumer.Tests -c Release -p:BsyncPackageVersion=$version -p:BsyncCapabilitiesTests=true
dotnet publish Tests/PackageConsumers/Bit.Bsync.PackageConsumer.Web -c Release -p:BsyncPackageVersion=$version -o artifacts/consumer-web
dotnet artifacts/consumer-web/Bit.Bsync.PackageConsumer.Web.dll --smoke
```

For a package-only browser run, publish `Tests/PackageConsumers/Bit.Bsync.PackageConsumer.Browser` with the same
version, set `BSYNC_BROWSER_HOST` to its `wwwroot`, and run `Tests/Bit.Bsync.Tests.Browser` with
`--no-build --filter FullyQualifiedName~IndexedDbBrowserTests`. HTTP compatibility with published 0.x servers and
clients is checked by the wire fixtures in `Tests/Bit.Bsync.Tests` (old-binary process fixtures are open, R3).

#### Dependency policy

- Each package references its dependencies with a range per target framework (`[10.0.12,11.0.0)` on `net10.0`,
  `[11.0.0,12.0.0)` on `net11.0` for Microsoft packages), so an application takes patches without a Bsync release.
- Minimums: Microsoft DI/logging, Blazor/JS interop and SQLite Core 10.0.12; SQL Client 8.0.0;
  `Microsoft.Bcl.Cryptography` 10.0.16 for `Bit.Bsync.Server.SqlServer` (GHSA-jhxf-6qff-p2jg).
- Plain SQLite and SQLCipher bundles are mutually exclusive in a process; qualifying a maintained distribution per
  native target is open (R4).

---

## Part 3 — Versions, support and performance

### Upgrading between versions

Published versions are 0.1.0, 0.2.0, 0.4.0 and 0.5.0 (six packages each on NuGet). No 0.3.0 was released, only
previews, so go from 0.2.0 straight to 0.4.0. The source targets unreleased 0.6.0. Before 1.0, a minor release can break
the API, behaviour, store schemas or optional wire features; a patch release never does. Full change lists:
[CHANGELOG.md](engineering/history.md). Item ids such as R3 or P1 refer to the [implementation plan](engineering/implementation-plan.md).

**General rules for every upgrade**

- Store schema upgrades only go forward. They run in place on first open and keep pending work; afterwards older
  binaries refuse the store at their next open (SQLite throws a schema exception, IndexedDB reports `outdated`,
  authorities refuse the newer schema), and a process of 0.6.0 or later already holding a SQLite or Bsqlite file is
  refused at its next write. Upgrade every process, tab and server instance sharing a database together. Never
  downgrade versions by hand.
- Protocol additions are optional members advertised through `features`. Older peers ignore them and newer replicas fall
  back when a server lacks a feature, so an older client keeps working against a newer server. Exceptions are noted below.
- CI runs fixtures captured from the published 0.1.0 and 0.2.0 releases: SQLite and IndexedDB databases, plus
  0.2.0 client/server HTTP processes. 0.5.0 added upgrade/downgrade fixtures from published 0.4.0. Old-binary fixtures
  for 0.5.0 → 0.6.0 are still missing (R3).

#### Store and wire versions at a glance

| Store | 0.1.0 | 0.2.0 | 0.4.0 | 0.5.0 | 0.6.0 (unreleased) |
|---|---|---|---|---|---|
| SQLite document schema | 3 | 5 (from 3 in place) | 5 | 5 | 7 (from 3 to 6 in place) |
| IndexedDB document schema | 3 | 4 (from 3 in place) | 4 | 4 | 6 (from 3, 4 or 5 in place) |
| Orchestration metadata (SQLite/IndexedDB) | – | – | schema 1 (separate from the document schema) | feature header 2, set explicitly when protected payloads or v2 blobs are enabled | feature version 3, set on first use of package sets |
| Browser blob database | – | 1 or 2 | 1 or 2 | 1 or 2 | 3 (from 1 or 2 in place) |
| PostgreSQL authority | 1 | 2 (from 1 in place) | 2 | 2 | 4 (from 1 to 3 in place; tables re-keyed by a `bigint` feed id) |
| SQL Server authority | – | 3 (new; dev schemas 1/2 upgrade) | 3 | 3 | 5 (from 1–4 in place; `bigint` feed ids); Change Tracking capture migrates to 2 |
| Sync wire protocol | v1 | v1 + optional features | v1 + opt-in download tickets | v1 | v1 + optional multipart blob routes |

#### 0.1.0 → 0.2.0

The published 0.2.0 archives name an earlier commit than the source baseline, so their exact contents are unproven (R2).

- **`Bit.Bsync.Testing` merged into `Bsync`.** No 0.2.0 `Bit.Bsync.Testing` package exists. Replace the package reference with
  `Bsync`. The `Bit.Bsync.Testing` namespace and its types are unchanged.
- **`Bit.Bsync.Storage.Sqlite` no longer ships a native SQLite library** (it depends on `Microsoft.Data.Sqlite.Core`). Add
  exactly one of `SQLitePCLRaw.bundle_e_sqlite3` (plain) or `SQLitePCLRaw.bundle_e_sqlcipher` (encrypted); without one,
  opening a store throws `InvalidOperationException`. EF Core SQLite or `Microsoft.Data.Sqlite` already bring the plain one.
- **Validators take the caller first.** `InMemorySyncServerOptions<T>.Validator` and
  `PostgreSqlSyncAuthorityOptions<T>.Validator` change from `(op, current) => ...` to `(caller, op, current) => ...`.
- **`RenewCredentials` returns `Task<CredentialRenewal>`.** Map `true` to `Renewed`. Map `false` to `SignInRequired`
  when the user must act, or to `Offline` when the identity provider was unreachable. An exception counts as `Offline`.
- **Status:** a session reports `AttentionRequired`, never `Synced`, while kept conflicts or parked rejections exist,
  including after a restart. UIs that waited for `Synced` should read `Conflicts`/`Rejected` instead.
- **Behaviour:** oversized pushes are split; a document or group too large on its own is parked with
  `payload-too-large`. `retry-later` backs off exponentially. `Changed`/`Subscribe` no longer fire for timestamp-only
  status updates.
- **Custom stores/transports:** `UpdateAsync` may receive an accepted document the engine did not copy (copy what you
  keep); a transport must not keep or change documents after returning them in a push result. `AddBrowserSyncCollection`
  gained an optional `indexes` parameter (recompile).
- **Schemas:** SQLite 3 → 5, IndexedDB 3 → 4 and PostgreSQL 1 → 2 upgrade in place; 0.1.0 then refuses them. Reload
  old browser tabs (closed as `outdated`). New `Bit.Bsync.Server.SqlServer` creates a `bsync` schema at version 3.
- **Wire.** All new protocol members are optional: `limits`, `server-time`, `retention`, `removals`, `hints-multiplex`,
  `pull-batch`, rejection `arguments`, replica id. Older replicas get `reset-required` (`scope-changed`) where a removal
  would be needed, as before. Checkpoint encoding is unchanged.
- **Clock re-stamping:** writes rejected with `clock-skew` are re-stamped from server time. If you stored the `UpdatedAt`
  of a not-yet-uploaded document, set `RestampSkewedWrites = false` or reread it after upload.
- Firefox may ask for persistent storage when the browser recipe opens a replica. `S3BlobStore` and `MauiSync` are
  sample recipes to copy, not packages (S3 needs `AWSSDK.S3`).

#### 0.2.0 → 0.4.0

Mostly additive (accounts, orchestration stores, transfer/cache/package managers, workflows, read models, intents).

- **SQL Server packages** need `System.Security.Cryptography.Pkcs` 9.0.21 or later (security advisories).
- **Direct reads now enforce reader membership.** In all three authorities, `GetAsync`/`ListAsync` apply persisted
  membership whenever `PrincipalKey` is set. Upgrade the server if you use reader membership. Leaving out `CanRead`
  does not bypass membership.
- **Orchestration tables** have their own schema 1; the document store's schema version is unchanged. Handle the new account
  outcomes `CredentialsRequired` and `Migrating`. `StartReplication=false` delays creating the transport.
- **Account resource locks (opt-in).** Every coordinator and worker must share the same lock namespace. Resources
  without `InspectPendingAsync` now count as unknown pending work, and default deletion refuses them. Configure
  inspection, or choose explicit export or discard.
- **Blob providers:** reimport repairs by verified atomic replacement (needs capacity for both copies); custom
  providers must support verified promotion or refuse repair. Custom `IBlobCacheLock` implementations must accept
  `lifetime-` lock names and implement the probe for dead-owner reclamation. Do not let an older app evict managed content.
- **Encrypted blob caches** (optional) migrate explicitly into a separate cache: copy and verify every object, keep the
  source until the host switches, keep old keys until all objects rotate. **Download tickets** are opt-in; an opted-in
  client refuses an older server instead of falling back.
- **Tasks sample and intent recipes.** The sample now scopes stores by server, tenant and user. Old user-only
  databases are not adopted automatically: export pending work under the old account and import it into the verified
  target. Adopting the command-ledger, outbox or external-effect recipes needs your own migrations, a worker and a
  replay/backfill policy.
- **Downgrade:** keep new metadata and cache bytes; there is no automatic downgrade.

#### 0.4.0 → 0.5.0

No document wire or schema change; new APIs are additive. Behaviour changes to check:

- **Stop causes.** Nested operations now report `budget_expired` or `lease_lost` where they used to report
  `caller_canceled`. Diagnostics consumers should accept the new values.
- **Goal waits.** Budgets now include account resolution and opening. A zero budget does no I/O. Check the new
  `SyncGoalResult.HasObservation` before trusting `Pending = 0`; when it is false, the count is unknown.
- **`SyncForAsync`** takes its budget clock from `SyncOptions.TimeProvider`. Cancellation that is not a budget expiry
  now propagates as an exception.
- **`PrepareAsync`/`EnsureUploadsAsync`** apply the budget to the whole operation and can throw
  `OperationCanceledException` before activation. Durable jobs stay resumable.
- Workflow budget expiry returns the last observed (possibly stale) progress; call `GetAsync` for current state.
  Browser `OpenReadAsync` holds a stable snapshot until disposed. Unsupported encrypted schemas throw
  `LocalStoreUnavailableException("outdated")` instead of `InvalidDataException`.
- **Paged cleanup.** If you reopen between passes, persist the continuation from `CollectRetiredPageAsync`. Diagnostics
  consumers must accept new aggregate names.
- **Scrub and key journals.** If you use an explicit payload policy, register the `encrypted-scrub/v1/` and
  `encrypted-generation-key/v1/` namespaces. A legacy generation has no key journal, so keep every key it may have used.
- **Account maintenance:** all participants must share the physical lock namespace; use a new plan identity when cursor
  meaning changes.
- **Protected payloads and chunked v2 blobs (both experimental).** Before enabling either, stop **all** older processes
  and tabs, then call `AccountComposition.UpgradeFeatureStoreAsync` under exclusive ownership. If accounts share one
  database, stop all of them first. Published 0.4.0 refuses feature header 2 on reopen. Third-party stores must
  implement `IOrchestrationFeatureStore` to host these formats.
- **Owned read models.** With the new constructor, dispose snapshots asynchronously before cleanup can reclaim them.
  The legacy namespace keeps its old no-cleanup behaviour. Chunk readers need asynchronous reads and disposal.
- **Downgrade to 0.4.0.** 0.4.0 ignores the new repair and cleanup journals and cannot finish their work. Keep those
  records and bytes for a later upgrade, and never run old and new managers on one cache at the same time.

#### 0.5.0 → 0.6.0 (unreleased)

Apart from the fail-closed endpoints and the package split below, the public APIs add to 0.5.0. Everything new is
experimental.

- **The IndexedDB replica is its own package.** A Blazor WebAssembly app on IndexedDB references
  `Bit.Bsync.Storage.IndexedDb` (it brings `Bit.Bsync.Blazor`); `UseIndexedDb(encryptionKey)` becomes
  `UseIndexedDb(o => o.EncryptionKey = encryptionKey)`, `BsyncIndexedDbReplicaLease` is `BsyncBrowserReplicaLease`, and a
  PWA caches `_content/Bit.Bsync.Storage.IndexedDb/bit-bsync-*.js` too. Stored databases, lease and channel names do not
  change. An app on `UseBlazeDb` or `UseBsqlite` adds `UseBrowserLifecycle()` (and with Bsqlite, optionally
  `UseBrowserTabCoordination()` and `UseBrowserPersistence()`) for what only the IndexedDB storage had.
  `BsyncIndexedDbLocalStore.RequestPersistenceAsync`/`EstimateStorageAsync` are
  `BsyncBrowserStorage.RequestPersistenceAsync(js)`/`EstimateAsync(js)`. A native app that opened
  attachments with `BsyncSqliteAttachments.OpenAsync(directory, account, http)` calls
  `BsyncFileAttachments.OpenAsync(directory, await BsyncSqliteOrchestrationStore.OpenAsync(Path.Combine(directory, "attachments.db"), account), http)`
  and references `Bit.Bsync.Attachments`; the files on disk are the same.
- **Sync and blob routes fail closed (A1).** `BsyncEndpointOptions.ResolveScope` is now required, so code that relied on
  the old `"default"` scope stops compiling. Resolve the scope from a tenant or user claim, or, only when every caller may
  share one data set, use `ResolveScope = BsyncEndpointOptions.SharedScope()` (mapping then logs a warning). Anonymous
  callers now get `401 unauthorized` on every route even without `.RequireAuthorization()`; set `AllowAnonymous = true`
  for public data, demos and tests.
- **The server-connected collection fails closed too (A1).** `AddServerSyncCollection`'s `resolveScope` is required (it
  used to default to `"default"` for every user), and a read or write of a user who is not signed in throws a
  `BsyncTransportException` with `unauthorized` unless `allowAnonymous: true`. To share one data set, pass
  `BitBsyncBlazor.SharedScope()` (the first collection created then logs a warning) - the same scope `MapBitBsync` gives
  the replicas.

- **Packages split (D1, breaking).** Blob caches, transfers, encryption, the `BsyncAttachments` facade, account maintenance
  and offline packages (`BsyncOfflinePackageManager`, package sets and snapshots) moved to `Bit.Bsync.Attachments`;
  workflows, read models, background dispatch and the diagnostics export moved to `Bit.Bsync.Offline`. Namespaces did not
  change. If a project uses those types and references only `Bsync`, add the package it needs: neither brings the other.
  `Bit.Bsync.Attachments.Browser` (the browser's attachment storage) brings `Bit.Bsync.Attachments`. Replace `OfflineDiagnosticExport.ReadJson` with
  `BsyncOfflineDiagnosticReport.ReadJson`.
- **A locked key is a state of its own.** A session whose key callback threw `BsyncReplicaKeyUnavailableException` with
  `locked: true` reports `BsyncState.Locked`: add a case to a `switch` over `BsyncState`. A BlazeDb database opened with
  another key, or without its key, fails with the reason `key`, and `error` is left for a damaged one. That takes the check
  file below, which the first successful open with the key writes: until then, `error` may also mean another key.
- **BlazeDb encrypts a plain replica that gets a key.** `EncryptionKey` over an existing plain database used to fail; now it
  is encrypted in place at the next open. An encrypted database gets a small check file (`bsync-key.blz`) then.
- **BlazeDb records which collections a database holds.** Every database gets a small unencrypted file with their names
  (`bsync-collections.blz`) at the next open. A database whose key is gone is deleted only when that file names no
  collection but those being deleted, so one that was not opened since the upgrade, or that also holds a collection the app
  no longer registers, needs its key. Keep a collection registered until its replica is deleted on the devices.
- **Every package is optional (breaking against earlier 0.6.0 previews).** Offline packages moved from `Bit.Bsync.Offline`
  to `Bit.Bsync.Attachments`, and `Bit.Bsync.Offline` no longer brings `Bit.Bsync.Attachments`: an app that uses
  `BsyncOfflinePackageManager` or a blob cache references `Bit.Bsync.Attachments` itself. `Bit.Bsync.Server.AspNetCore`
  no longer needs `Bit.Bsync.Attachments` either: the blob wire contracts it serves (`BsyncBlobCodes`,
  `IBsyncMultipartUploadProtocol`, `BsyncMultipartUploadSession`, `BsyncMultipartPartTicket`, `BsyncMultipartPartReceipt`)
  moved to `Bsync`, and `Bit.Bsync.Attachments` forwards them, so code built against it keeps working. Stored packages,
  pins and diagnostics reports do not change.
- **The browser's attachment storage is its own package (breaking against earlier 0.6.0 previews).** An app that uses
  `BsyncBrowserAttachments`, `BsyncBrowserBlobStore`, `BsyncBrowserBlobCacheLock` or `BsyncBrowserBlobEncryption`
  references `Bit.Bsync.Attachments.Browser` (it brings `Bit.Bsync.Attachments` and `Bit.Bsync.Storage.IndexedDb`), since
  `Bit.Bsync.Storage.IndexedDb` no longer brings `Bit.Bsync.Attachments`. A PWA also caches
  `_content/Bit.Bsync.Attachments.Browser/bit-bsync-*.js` (the blob modules moved there from
  `_content/Bit.Bsync.Storage.IndexedDb/`). Stored blobs and databases do not change.

- **Sync rules (C1).** Instead of `Readers` and `PrincipalKey`, a collection can replicate by rules that replicas
  subscribe to on demand:

  ```csharp
  var rules = new BsyncRules<TaskItem>()
      .Add("project", t => t.ProjectId, (caller, projectId) => caller.Principal.HasClaim("project", projectId))
      .AddForCaller("mine", t => t.AssigneeId, caller => caller.Principal.FindFirst("sub")?.Value);
  bsync.AddCollection<TaskItem>("tasks", json, configure: c => c with { Rules = rules });

  // Client: inject BsyncSubscriptions<TaskItem>.
  subscriptions.Subscribe("mine");
  subscriptions.Subscribe("project", projectId);   // downloads that project's tasks
  subscriptions.Unsubscribe("project", projectId); // evicts those no other subscription holds
  ```

  Upload local changes before unsubscribing (`BsyncSession.SyncAsync`), since an evicted document with pending changes
  is parked as `forbidden`. Subscriptions belong to the account whose replica is open (changes made while none is open
  go to the next one opened, not to another account synced in the background meanwhile), and they are kept in the
  replica's checkpoint, so they survive restarts and server resets. A collection's replica holds at most
  `BsyncSubscriptions.MaxSubscriptions` (256) subscriptions, since every pull names the others it holds and the server
  answers a pull naming more than 256 with `400 invalid-request`: `Subscribe` beyond it throws
  `InvalidOperationException` and `Set` throws `ArgumentException`, both changing nothing. Additions made while the
  replica's subscriptions are not known yet (no replica open, or before its first pull after a restart) that turn out
  beyond it at the next sync are refused, the latest first, and listed in `BsyncSubscriptions.Refused`. Rule values longer than an id
  or with control characters are hashed: they replicate, but cannot authorize writes on their own. The client names its
  subscriptions on its hint and page streams, so a commit wakes a replica only when it touched one of them; a
  coordinator's multiplexed stream names them when you pass each collection's `BsyncSubscriptions` to
  `BsyncHttpSyncHints.Multiplexed(client, schemaId, basePath, subscriptions)`.

- **EF Core (D9).** If the application already keeps its data in EF Core, add `Bit.Bsync.Server.EntityFrameworkCore` and map
  the entity set instead of writing a handler and publisher by hand:

  ```csharp
  var orders = new BsyncEntitySet<OrderDocument, Order> { ScopeOf = o => o.TenantId, AssignScope = (o, scope) => o.TenantId = scope };
  bsync.UsePostgreSql(dataSource).AddCollection<OrderDocument>("orders", json,
      configure: c => c.WithEntityFramework(connection => new AppDb(new DbContextOptionsBuilder<AppDb>().UseNpgsql(connection).Options), orders));
  // Elsewhere in the application:
  await db.SaveChangesAndPublishAsync(BsyncProjection.For(orders, authority));   // authority: IBsyncPublisher<OrderDocument>
  ```

  Rows are keyed by their primary key alone, so the same id cannot live in two scopes. A row whose scope column changes
  moves: it is deleted from the old scope's feed and published in the new one. The changes are accepted only after they
  are saved, published and committed, so when publishing fails the context still holds them and saving again retries;
  with a retrying execution strategy, wrap the save in `CreateExecutionStrategy().ExecuteAsync`.

- **Live pages on one connection (C2).** A group of collections now also offers `POST {prefix}/stream`. Clients
  registered with `AddBitBsyncServices` and more than one collection (or transports sharing one `BsyncHttpPullBatch`) open one stream per
  account instead of a hint stream per collection; it carries the changed pages themselves, so a change reaches a live
  client without a pull request. Count the connection in your load-balancer timeouts and limits like a hint stream
  (`MaxHintStreamLifetime` applies). `BsyncHttpPullBatch.StreamRequests` and `StreamedPages` show it working.

- **`BsyncServerSyncCollection` notifications are asynchronous** (P15): a subscriber is called once per burst of commits,
  about 50 ms later (`ChangeNotificationDelay`), on a thread-pool thread, not inside the committing call. Components
  already dispatch with `InvokeAsync`; code that read a counter right after a write must wait for it.
- **Encrypted blobs and protected metadata use per-context subkeys** (B12). Data written by 0.6.0 cannot be read by
  0.5.0 (it would fail authentication, never return wrong bytes); 0.6.0 reads everything older. Upgrade every process and
  tab sharing encrypted caches together. `BsyncBudgetedBlobEncryption`, `IBsyncEncryptionUsageBudget` and
  `BsyncOrchestrationEncryptionUsageBudget` are removed: pass the wrapped `BsyncBlobEncryption` directly (what the wrapper
  sealed is an envelope of the wrapped provider and stays readable). Nothing reads the ledger records
  (`encryption-usage/v1/...` in the orchestration store) any more; delete them once no older process uses the key.
- **Authority schemas: PostgreSQL 2 → 4, SQL Server 3 → 5** (P1–P5). Both upgrade in place under a lock on first
  start. PostgreSQL 3 rebuilds `bs_documents`, `bs_receipts` and `bs_document_access` keyed by a `bigint` feed id, so
  the first start after the upgrade copies those tables once; PostgreSQL 4 then alters only `integer` feed id columns an
  earlier 0.6.0 preview left. SQL Server 4 adds table types, a `rowversion` column on `feeds`, a receipt timestamp and a
  head-sample table, and SQL Server 5 makes every `feed_id` column `bigint` (dropping and recreating the indexes on it),
  which rewrites those tables once, one table per transaction. **Plan downtime for large databases:** the first start
  waits for these rewrites with no command timeout, and an interrupted SQL Server upgrade resumes with the tables left
  on the next start. `GetSchemaScript(fromVersion)` returns the same steps for migrations you run yourself. Stop every
  older server instance first; they refuse the new schema.
- **EF Core feed ids are `long`** (breaking against earlier 0.6.0 previews): `BsyncFeedRow.FeedId` and the `FeedId` of
  `BsyncDocumentRow`, `BsyncReceiptRow`, `BsyncDocumentAccessRow` and `BsyncHeadSampleRow` changed from `int`. Add a
  migration after updating (`dotnet ef migrations add`); it alters the `feed_id` columns to `bigint`. Until it is
  applied, the authority refuses to start with `BsyncEntityFrameworkSchemaException` on SQL Server (SQLite stores
  64-bit integers either way).
- **EF Core write handler: the scope is checked on the saved row** (breaking, security; GHSA-qpc2-vhqc-3jcm).
  - A replicated write that leaves its row in another scope than the caller's is `forbidden`, new rows included.
    `ScopeOf` must return exactly the string `ResolveScope` gives (the same letter case, say, for a Guid), and a
    navigation it reads must be auto-included or lazily loaded.
  - `AssignScope` also runs when a document changed the scope of an existing row. Let it set the scope and nothing else;
    a created-at stamp, for example, belongs in the `DbContext`'s save.
  - An id that is not exactly the key of the row the database finds for it (another letter case on a case-insensitive
    collation) is `invalid-document`.
  - Replicas get the values the row was saved with, unless the entity set has a `ToDocument`.
  - Rows that an earlier version put in another scope stay there: look for rows whose scope their author has no access to.
- **EF Core keys are binary** (breaking against earlier 0.6.0 previews): collections, scopes, document ids, operation ids
  and principals are matched by new binary columns holding the UTF-16BE bytes of the text, whatever the database's
  collation: `bs_feeds.collection_key` and `scope_key` (unique together), `bs_documents.id_key` (key with `feed_id`),
  `bs_receipts.operation_key` (key with `feed_id`) and `bs_document_access.principal_key` and `id_key`.
  `bs_document_access.principal_key` used to hold the principal's text: that moved to the new column `principal`. On
  the entities (`BsyncFeedRow.CollectionKey`, `ScopeKey`, `BsyncReceiptRow.OperationKey`, `BsyncDocumentAccessRow.IdKey`,
  `PrincipalKey`) the bytes appear as hexadecimal text. A migration generated with `dotnet ef migrations add` adds the
  columns but cannot fill them, and the new keys need them filled. For a database an earlier preview created, either
  start over (drop the `bs_*` tables, create them with the migration, and begin a new epoch so replicas reset and upload
  their pending work again), or edit the migration: add the columns as nullable, fill them, then make them required and
  create the keys and indexes. The value of each key is `Encoding.BigEndianUnicode.GetBytes(text)` of its text column
  (`collection`, `scope`, `id`, `operation_id`, and for `principal_key` the old `principal_key` text, which also goes
  into `principal`); SQL Server's `CAST(text AS varbinary)` gives the little-endian bytes, not these, so compute them in
  .NET, for example a one-off program that reads each table's text columns and writes the keys, before the first start.
- **Restores need an explicit version floor** (breaking): `BsyncInMemorySyncServerOptions.VersionFloor` is `long?` and
  required with `RestoreFrom`, and `POST {admin}/epoch` refuses a body without `versionFloor` instead of reading 0 (see
  "Restoring the server from a backup").
- **Replica audits can be purged** (new). `AddSyncRetention(o => o.ReplicaAudits.Add(audit))` deletes acknowledgements
  older than `BsyncRetentionOptions.ReplicaAuditHorizon` (400 days by default; `null` keeps them forever), and
  `IBsyncReplicaAudit.PurgeAsync(before)` does it on demand. A replica audit of your own implements `PurgeAsync` before
  it is listed (the default throws `NotSupportedException`). The SQL Server audit adds an index on `acknowledged_at` to
  its existing table the first time it is used: a one-time index build on a large table.
- **Hint timing warnings.** Mapping hints for a collection that filters reads with `CanRead` but has neither
  `Readers`/`PrincipalKey` nor sync rules logs the warning `SyncHintsBypassReadFilter` (event 5) once per collection
  (see "Rate limits and quotas"); behaviour is unchanged. For collections with sync rules, the first hint stream that
  names no subscriptions logs `SyncHintsWithoutSubscriptions` (event 6): set `BsyncEndpointOptions.RequireHintSubscriptions`
  once every client is 0.6.0 or later, and the streams of older clients then get almost no hints (they sync on their
  interval). A collection with sync rules and `CanRead` no longer logs `SyncHintsBypassReadFilter`.
- **`CanRead` only filters, with read membership too** (changed against earlier 0.6.0 previews, which sent removals).
  A document `CanRead` starts refusing after a write stays on the replicas that pulled it. With read membership or sync
  rules, express a rule on content that changes as `Readers` or a rule instead, whose revocations are removals: drafts,
  for example, with `Readers = d => d.IsDraft ? [d.Author] : d.Members`.
- **Admin API: 403 for sign-in-only policies and anonymous groups.** `MapBitBsyncAdmin` answers 403 when the policies
  on its group require nothing but an authenticated user (a plain `.RequireAuthorization()`, `RequireAuthenticatedUser()`)
  or when its group, or a group enclosing it, allows anonymous callers. Name an operator policy that requires a role, a
  claim or a requirement of your own.
- **Stream limits.** One caller holds at most `MaxStreamsPerCaller` (32) hint and page streams per options object; one
  more is answered `429 rate-limited` (clients retry with backoff). Raise it if your clients legitimately open more.
  Behind a reverse proxy, call `UseForwardedHeaders`, or anonymous callers are all counted as the proxy.
- **Blob uploads are bounded per scope.** A scope holds at most `MaxPartialUploadsPerScope` (64) unfinished uploads of
  at most `MaxPartialBytesPerScope` (2 GiB) together; one more is answered `429 blob-uploads-exceeded`. Raise them for
  tenants with many concurrent uploaders. A custom `IBsyncBlobStore` implements `GetPartialUsageAsync` for the bound to
  apply, and `DiscardPartialAsync` so a refused finish deletes its upload; its `AppendAsync` must not create a missing
  upload at a non-zero offset (answer `null`), or callers start uploads past the bound.
- **EF Core refuses snapshot transactions.** A caller's transaction passed to the EF Core authority must see the latest
  commits after the feed lock: SNAPSHOT, REPEATABLE READ on PostgreSQL and MySQL, and SERIALIZABLE on PostgreSQL are
  refused with an `ArgumentException`, as the SQL Server and PostgreSQL authorities refuse theirs. Use READ COMMITTED.
- **Accepted receipts without a document copy** (P5): a replay of an accepted operation is answered from the request
  itself. A 0.5.0 server reading a receipt written by 0.6.0 would answer an accepted outcome without a document, so do
  not run both versions against one database.
- **Receipt fingerprints use the canonical JSON of the request** (protocol section 4.2). New receipts store the `2:`
  format; receipts written by 0.5.0 keep working until they expire. After a downgrade to 0.5.0, the resend of an
  operation 0.6.0 receipted is answered `operation-id-reused`. With `BsyncDocumentCloner.Json` or
  `BsyncDocumentCloner.JsonFingerprint` configured, the in-memory server's receipts no longer depend on the text of its
  `Fingerprint` option. A custom endpoint or authority computes the same receipts with `BsyncOperationFingerprint`
  (`WithReceivedDocuments` keeps each document as received, `Compute` hashes an operation).
- **Checkpoints of an empty feed expire.** A replica whose stored checkpoint was issued for an empty feed may get one
  `expired` reset after the upgrade, if a tombstone purge has passed it; it keeps its pending work.
- **Document and page size limits** (P2): the database authorities reject documents above 4 MiB of JSON with
  `payload-too-large` and end pull pages at 16 MiB. Raise `MaxDocumentBytes` (and `MaxPageBytes`) if you store larger
  documents.
- **Lock timeout** (P1): a push that waits more than `LockTimeout` (10 s) for its feed is answered `unavailable` and
  retried by the replica. Set `TimeSpan.Zero` to wait as before.
- **Retention runs on one instance** (P4): with PostgreSQL or SQL Server, `BsyncRetention` keeps its samples in the
  database and purges receipts of every kind by age (`ReceiptHorizon`, default `MaxOfflineHorizon`), measured by the
  database's clock. After the upgrade, nothing is purged until one horizon has passed, as after any restart before.
- **Write handlers see feed rows at the end** (D8): SQL Server and PostgreSQL now write their own feed rows after all
  handlers of a request ran. A handler that read `bsync.documents` for an earlier operation of the same request must
  read its own tables instead. A handler stores its canonical document as returned, `UpdatedAt` included: keep the
  submitted one, by which the replica recognizes its own write. It may publish other documents of its scope through the
  authority's publisher with `write.Transaction` (they commit with the write, at versions the push hands out), but not a
  document of the same push: that throws `InvalidOperationException` and rejects the operation with `server-error`, so
  return it instead.
- **Writes to unreadable documents skip application hooks** (A5): with read membership, a caller that may not read an
  existing document is answered `forbidden` before `CanWrite` and `Validator` run. In-memory and PostgreSQL used to
  call `CanWrite` (in-memory also `Validator`) first. To restrict who may grant or revoke read access, set
  `CanChangeReaders`; without it, every current reader may change a document's readers.
- **Throwing hooks reject one operation** (A3): a `Validator`, `CanWrite` or write handler that throws now rejects its
  operation with `server-error` instead of failing the request with 503. To make the replica retry, throw a timeout or
  I/O exception or return `BsyncWriteDecision.RetryLater`. A transient database error is retried too, a violated
  constraint is not.
- **Custom `IBsyncLocalStore` implementations** get three members with default implementations: `CountLiveAsync` (pages
  through the documents), `GetStaleAsync(generation, limit, afterId)` (reads every stale record) and
  `PrepareIndexAsync` (false: no stored index keys). Override them with a database count, a keyset continuation and,
  for a store with index keys, a check (and rebuild) of those keys; the shared conformance cases check the first two.
  A store of your own must also persist the new `BsyncConflict.Earlier` (the undecided local changes of earlier
  conflicts) with the record's conflict: dropping it loses changes the user never decided on. It must also store the
  new `BsyncRecord.SentGeneration` and `BsyncRecord.ConfirmedRevision` (nullable 64-bit numbers): without the first, a
  create sent before a reset can be resent and bring back a deleted document; without the second, `BsyncGoal.Accepted`
  is never reached. The local store conformance suite checks the round trip.
- **SQLite and Bsqlite stores: schema 7** (`conflict_earlier`, for `BsyncConflict.Earlier`, in schema 6;
  `sent_generation` and `confirmed_revision` in schema 7). It upgrades in place on first open; older binaries then
  refuse the file at their next open (a SQLite store of 0.5.0 throws its schema exception), and a store of 0.6.0 or
  later that already holds the file is refused at its next write, so upgrade every process and tab sharing it
  together.
- **IndexedDB document schema 6** adds the record fields `conflictEarlier`, `sentGeneration` and `confirmedRevision`.
  It upgrades in place from 3, 4 or 5 without rewriting data, and the version change closes tabs still running an older
  application (`outdated`, reload them), which would drop the fields when they write a record.
- **BlazeDb adds record fields without a version change** (fields 34, 35 and 36). An older application's process that
  rewrites such a record drops them; in multi-tab mode the writer refuses a field it cannot keep with `blocked` ("reload
  every tab") instead. During a deploy, reload every tab: in multi-tab mode upgrade all tabs together, since they
  share one database and its writer.
- **Index keys are rebuilt once.** The index key encoding changed (decimals keep every digit, enums over `ulong` no
  longer overflow, unpaired surrogates become U+FFFD) and is versioned in the index signature (`#2`), so every store
  rebuilds the stored keys of indexed collections once after the upgrade, a pass over each such collection.
- **Hidden records drop their base.** A record hidden as `MissingAfterReset` (not in a restored history, removed, or
  handed away) now has `Base == null` while `BaseVersion` is kept, so a later edit is still sent on it. A custom
  conflict handler gets `AssumedMaster == null` for an edit of such a record.
- **`operation-id-reused` is not a rejection any more.** The replica resends the same change under a new operation id,
  so the answer no longer shows up in `BsyncResult.Rejected` and no longer leaves the record without a pending operation.
  The authorities no longer answer it after a server-side change of the document type, serializer or schema projection:
  receipts fingerprint the request as received (above), and the resend replays its receipt.
- **Conditional saves for editors** ([editors and conditional saves](#editors-and-conditional-saves)). An editor that
  keeps a copy open while sync runs, a form model or a copy included, switches to `collection.SaveAsync(document,
  readUpdatedAt)` (the `UpdatedAt` the document had when it was read), which answers `BsyncConfirmation.Conflict` when
  the document changed meanwhile, and chains later saves on `result.UpdatedAt`. With an engine, `WriteAsync(document,
  expected)` and `ResolveConflictAsync(id, resolved, conflict.Server.UpdatedAt)` throw `BsyncStaleWriteException`
  instead; its `Expected` is nullable (`null` for a create-only save). `BsyncHlcTimestamp.MinValue` means "no live
  document": it creates over nothing, a deleted document or one hidden after a reset, and any other value matches only
  a live document (earlier previews of 0.6.0 counted a deleted document as stored). Conflict UIs pass the server side
  they showed: `collection.ResolveConflictAsync(id, resolved, conflict.Server.UpdatedAt)` answers `Conflict` once a
  newer server state arrived, and `BsyncIssueItem.ResolveAsync` does so with the new `BsyncIssue.ServerUpdatedAt`. A
  local write's `BsyncWriteResult.LocalRevision` feeds `BsyncGoal.Accepted`. A save chained on an edit the replica
  restamped after a `clock-skew` rejection conflicts; read the document again. The plain `SaveAsync(document)` and the
  overloads without a timestamp stay last-writer-wins on local replicas. A custom `IBsyncCollection` inherits a
  conditional `SaveAsync` and `ResolveConflictAsync(id, resolved, expectedServer)` that throw `NotSupportedException`;
  override them to offer the checks.
- **Limits are static properties** (breaking). `BsyncSubscriptions.MaxSubscriptions`, `BsyncQuery<T>.MaxLimit` and
  `BsyncLiveQuery<T>.MaxProbe` are read-only static properties instead of `const` fields (same values). Where code used
  one as a constant (an attribute argument, a `case` label, a default parameter value, a `const`), use the number.
- **A publisher may replace the `UpdatedAt` you pass.** When the content changed and the given timestamp is not later
  than the stored one (a read-modify-publish that kept the timestamp it read), the reference publishers stamp a later
  one, tombstones included, and they ignore a given timestamp further ahead of their clock than `MaxClockSkew` (it no
  longer moves their clock, and every later publisher timestamp, as far ahead). A custom authority must give every
  changed state it writes a new timestamp too (protocol section 2.3), or conditional saves cannot tell its state from
  the one a user read.
- **`BsyncServerSyncCollection` keeps a conflicted instance bound.** After a save answered `Conflict`, saving the same
  instance again conflicts again, also after the collection read the document again. Apply the edit to the instance read
  again, or save with `SaveAsync(document, expected)`. After a conflict, copies and `DeleteAsync` of that id conflict too
  until a read returns it again, and a successful write reports the stored document's `UpdatedAt`.
- **Lazy upgrades and pending work.** `BsyncOptions.Upgrade` now also applies to the base and local edit a conflict
  handler gets and to `GetConflictsAsync`/`GetRejectedAsync`; the delegate must keep `Id`, `UpdatedAt` and `Deleted`. A
  pending operation an older app version made is resent in its stored shape, not upgraded.
- **`SyncForAsync(...).Deferred`** is what is still deferred after the last run, not a total over its runs.
- **Conflicts after a lost answer.** A custom conflict handler whose change is not idempotent (it adds a local increment,
  appends to a list) must honour `BsyncConflictContext.MayAlreadyBeApplied`: keep the conflict or decide without
  applying the change again.
- **Own writes are recognized by a per-instance timestamp.** A conflict counts as the replica's own write when the
  server's state carries the operation's timestamp and that timestamp was issued by one of the replica's per-instance
  clocks, even when the server stored adjusted content. Session engines stamp with node `<incarnation>.<suffix>`
  (`BsyncHybridLogicalClock.ForInstance`); the replica id sent to the server is unchanged. For a shared or bare node the
  content must match too: a `BsyncEngine` you create compares contents only when its cloner comes from
  `BsyncDocumentCloner.Json`, and otherwise sends such a conflict to its policy. Explicit engines sharing a store should
  use `BsyncHybridLogicalClock.ForInstance(identity.Incarnation)`, so they never issue the same timestamp and the replica
  audit sees one replica; keep incarnations within 55 characters, or the node has no room for the suffix.
- **New replica-only rejection `outcome-unknown`** (`BsyncPushErrorCodes.OutcomeUnknown`): a create sent before whose
  answer was lost, once the server's history moved past it. Show it like other rejections and offer retry (create it
  again) or revert (discard it). `PushAsync` may now pull first, before it would resend such a create, and a replica
  that never pulled and has pending work pulls before its first push (protocol section 3.2), so its result can include
  `Pulled`, `Removed` and `ResetPerformed`. A transport of your own must serve the pull a `PushAsync` may make. A later
  local edit or deletion of such a document is stored but keeps it parked (earlier previews of 0.6.0 made it `Pending`
  again): an app that relied on an edit to send it calls `RetryAsync`/`RetryRejectedAsync`, or `RevertAsync`.
- **`BsyncGoal.Accepted` needs the server's acceptance** of that revision or a later one; reverting an edit or settling
  a conflict with the server's state no longer reaches it. For a record stored before the upgrade, it is reached only
  after the record's next accepted upload.
- **`BsyncCoordinator.SyncAsync` refuses unknown names.** Passing the name of a collection that is not coordinated (not
  yet created, misspelled) now throws `ArgumentException`, and a goal no collection evaluates is not reached
  (`HasObservation` is false). A goal over several collections must name each revision's collection
  (`BsyncGoal.Accepted(collection, id, revision)`, or `BsyncDocumentRevision.Collection`); an unnamed revision, or one
  naming a collection outside the wait, throws `ArgumentException`. A collection's own wait accepts its registered
  name also when it is not coordinated, and a coordinated wait does not ask (or need open) a collection none of its
  revisions names.
- **`DependsOn` is best effort.** A parent change that cannot upload now (held back by `ReadyToPush`, deferred) does not
  hold its children. A server that needs the parent answers the child
  `BsyncWriteDecision.RetryLater(BsyncPushErrorCodes.DependencyMissing)`; rejecting it parks the child.
- **Session telemetry.** Session runs emit `bsync.pull` and `bsync.push` spans and run-duration measurements instead of
  one `bsync.sync` span per run; a direct `engine.SyncAsync` is unchanged. Update dashboards that count `bsync.sync`.
- **`account-switched`.** A request of a session whose account is no longer the signed-in one (or whose resolver
  failed) is refused with `BsyncErrorCodes.AccountSwitched` instead of looking refused (`forbidden`): match
  `account-switched` where an app matched `forbidden` from a stale session. Finish the sign-out upload before the app's
  authentication state changes ([README](../README.md#accounts-on-a-shared-device)).
- **Event handlers that throw are isolated.** A `Changed` or `DocumentsChanged` handler that throws is logged
  (`SyncHandlerFailed`, event 4) and skipped; the other handlers and replication go on.
- **Client storage extension point.** A store of your own no longer needs `BsyncSessionOptions`: implement
  `IBsyncReplicaStore<T>` (the store plus `GetReplicaIdentityAsync`) and derive a storage from `BsyncReplicaStorage`
  (`OpenStoreAsync`, `Host`, and optionally deletion, persistence reporting and session extras). `IBsyncClientStorage` is
  unchanged; the IndexedDB, SQLite and Bsqlite stores now implement `IBsyncReplicaStore<T>`. `UseTransport` replicates
  through a transport of your own instead of `UseHttp`. See [Extending Bsync](extending.md).
- **BlazeDb store (O19).** `Bit.Bsync.Storage.BlazeDb` and `UseBlazeDb` keep replicas in Bit.BlazeDb, a database per
  account ([getting started](getting-started.md#durable-storage-on-bitblazedb)). It is new; nothing migrates into it.
- **SQL Server workflow classes** moved from the Tasks sample into `Bit.Bsync.Server.SqlServer.Workflows`. Update the
  namespace and give each receiver a stable `Identity`.
- **IndexedDB replica 4 → 6** (P10 and the record fields above): a base, pending payload or observed copy equal to the
  current document is flagged instead of stored again (schema 5). No data is rewritten; records written by 0.6.0 are
  smaller. The version change closes tabs still running an older application ("outdated", reload them), which would read
  a flagged base as missing.
- **Browser blob database 1/2 → 3** (builds a capacity ledger first). Older modules refuse it, so close older tabs
  first. Existing content stays readable. Where a session refuses Blob persistence, objects above 16 MiB cannot complete
  (partials are kept).
- **Package sets:** first use raises the orchestration feature version to 3, which 0.5.0 refuses. Stop older processes
  and tabs first; never drop child-reference records. Schema-2 set roots (optional children) are refused by older readers.
- **Multipart upload routes** are additive. A 501 at initiation falls back to normal uploads; authentication errors,
  404s and conflicting sessions do not. Keep resume metadata across retries. When the authority no longer holds a
  resumed operation (a provider throws `KeyNotFoundException`, which the routes answer 410) or the object store answers a
  part upload with 404 (the bucket aborted it), the upload drops the resume state and starts one new operation; a 404
  from a control route keeps the resume state. If the new operation is gone too, the upload fails with 410, which the
  transfer manager records as `not-found` (Failed) instead of retrying. A verified completion removes the resume state.
  S3 stays a sample recipe, not a package. A multipart client of your own must send `Bsync-Protocol: 1` on every control
  request: the routes refuse requests without it (`BsyncHttpMultipartUploadProtocol` sends it).
- **Transfers: 410 and oversized content are permanent.** `BsyncBlobTransferManager` fails a 410 (HTTP or
  `BsyncTransportException`) as `not-found` instead of retrying, so a custom `IBsyncBlobTransport` should report only a
  permanent loss as 410. `BsyncEncryptedBlobCache` throws `BsyncBlobCapacityException` (an `IOException`) for plaintext
  above its limit on download, import or migration, and the transfer manager fails that job with `capacity-required`.
  Over a v1-encrypted cache, `BsyncManagedBlobCache` downloads only content whose stored partial and stored object fit
  its hard budget together, about half the budget: raise a small budget if you download large files.
- **`BsyncAttachments.RunMaintenanceAsync` is bounded.** It reconciles one page of cache entries per call instead of the
  whole cache; the full reconciliation runs when `BsyncAttachments` opens the cache. Maintenance no longer adopts
  objects no entry records: `CreateAsync` and `BsyncManagedBlobCache.ReconcileAsync` do.
- **Push depth.** Push documents deeper than 1000 levels are refused with `400 invalid-request` whatever the
  serializer's `MaxDepth` (a higher one could crash the server).
- **Authority conformance (`Bit.Bsync.Testing`).** `BsyncAuthorityCapabilities.All` now includes `WriteHandler`: a driver
  that declares `All` passes `BsyncAuthorityConformanceOptions.WriteHandler` to its authority, or declares the
  capabilities it has.
- **MAUI background downloads:** `BsyncBackgroundDownloadInbox.DrainAsync` records a download that fails verification
  on its receipt (the new `BsyncBackgroundDownloadReceipt.Failure`), imports the others, then throws; later drains skip
  it. Show or clear failed receipts instead of expecting every drain to throw again. `ListAsync` can return fewer
  receipts than are stored: an unreadable one (for example after the budget was lowered) is left out, `DrainAsync` names
  its id once, and `ForgetAsync(id)` removes it. A download larger than the account's cache can hold is recorded as
  `too-large` (`Failure`) and imported by a later drain once the cache can hold it: the drain throws
  `InvalidDataException` for it, like a verification failure, where earlier previews threw `BsyncBlobCapacityException`
  and stopped. `ForgetAsync` waits for a running drain.
- **Bsqlite schema version moves out of `PRAGMA user_version`.** Bsync keeps it in `bs_meta` and leaves `user_version`
  to the app: the first open after the upgrade copies the version into `bs_meta` and sets `user_version` to 0. Nothing to
  do, unless the app relied on Bsync refusing a database whose `user_version` it set. Older binaries cannot open the
  upgraded database (they fail to create tables that exist), so upgrade every tab and process together.
- **`BsyncEndpoints.HintKeepAlive` (static) is now `BsyncEndpointOptions.HintKeepAlive`**: set it on the options of the
  routes it applies to.
- **Update every Bsync package together.** Each package depends on its Bsync siblings at the exact same version, with
  all their assets (so a storage or server package alone brings the `[BsyncDocument]` generator), and restore fails on
  a mix of versions.
- **Retired types are removed**: `BsyncBudgetedBlobEncryption`, `IBsyncEncryptionUsageBudget`,
  `BsyncOrchestrationEncryptionUsageBudget` (above) and `BsyncServerSyncCollection.ScanLimit`.
- **`BSYNC006`**: name every `[BsyncDocument]` collection. Use the name the warning reports (the class name in camel
  case), so existing replicas, pending writes and server data keep it.
- **SQL workflow migrations** run explicitly. Change Tracking capture migrates to version 2. Stop all old capture
  workers first, because old runtimes refuse version 2. Change Tracking needs same-database publication and an external
  restore epoch.
- **`Bit.Bsync.Server.SqlServer` brings `Microsoft.Data.SqlClient` 8.0.0.** A connection string with
  `Attestation Protocol=AAS` needs SqlClient's Azure extension package, in the same version, referenced by the app; open
  one such connection before the cutover. `MultiSubnetFailover` now defaults to `true` on TCP and waiting for a pooled
  connection counts toward `Connect Timeout`, so set either one yourself if you relied on the old default.

### Support matrix

**Tiers.** **Verified**: tests or a recorded run executed on that target. **Build-only**: compiles or publishes but
was never run. **Unverified**: source may exist, but it was neither built nor run. Unless noted, runs used one
Windows x64 machine with .NET 10 and Playwright 1.63, which bundles Chromium, Firefox and WebKit builds.

| Target / host | Tier | Note |
|---|---|---|
| Windows x64 .NET 10 (engine, HTTP) | Verified | Full core suite, repeated green runs; native AOT and trimmed checks. |
| Linux / macOS .NET 10 | Verified in CI only | Unit-test jobs passed in several runs; CI not yet reliably green (R1). |
| SQLite on Windows | Verified | Conformance, process-kill, recovery, migration from published 0.1.0. No power-loss test. |
| SQLCipher on Windows | Verified | `SQLitePCLRaw.bundle_e_sqlcipher` 2.1.11 (community build). |
| SQLite on the Android emulator (API 36) | Verified (sample) | The MAUI sample's replica (`SQLitePCLRaw.bundle_e_sqlite3`) in the background-sync runs; the conformance suite was not run there. |
| SQLite / SQLCipher on Linux, macOS, Android devices, iOS; SQLCipher on Android | Unverified | E6, R4. |
| Blazor WASM + IndexedDB: Chromium, Firefox | Verified | Playwright: conformance, multi-tab, encryption, migrations, AOT harness. |
| Blazor WASM + IndexedDB: WebKit (Playwright) | Verified with gaps | PWA offline reload unverified (Playwright limitation); encrypted blobs to 256 MiB (others 1 GiB). |
| Bsqlite store (`UseBsqlite`), native file on Windows | Verified | Conformance (one session, two sessions, an account next to another and an app table), process-kill, the SQLite store's file format both ways. |
| Bsqlite store, Blazor WASM: OPFS and IndexedDB in Chromium and Firefox, IndexedDB in WebKit (Playwright) | Verified | Conformance with and without an account; `UseBsqlite` with HTTP push, accounts, `DeleteReplicaAsync` and the app's own wipe. Bsqlite's OPFS backend does not open in Playwright's WebKit; Cache Storage and in-memory not run. |
| BlazeDb store (`UseBlazeDb`), in-memory and file backends on Windows | Verified | Conformance (alone and next to another collection), process-kill, durability of an acknowledged write, a failed flush taken back, encryption at rest, `UseBlazeDb` with HTTP push, accounts, `DeleteReplicaAsync`, a second instance refused. |
| BlazeDb store, Blazor WASM: OPFS and IndexedDB in Chromium and Firefox, IndexedDB in WebKit (Playwright) | Verified | Conformance; `UseBlazeDb` with HTTP push, accounts, `DeleteReplicaAsync`; a second tab refused while the first holds the replica and served once it is closed. BlazeDb's OPFS backend cannot be written in Playwright's WebKit; WebCrypto encryption not run in a browser. |
| Native Safari, mobile browsers | Unverified | Never run. |
| Standalone WASM demo | Build-only | Publishes (also AOT); not run in a browser. |
| Blazor Web App (Server, WASM, Auto, static SSR) | Verified | Published sample in all three engines. |
| WPF Blazor Hybrid | Verified | UI write, offline restart, upload (WebView2). |
| MAUI Blazor Hybrid, Windows | Verified | UI write reaches the server; background requests wait for the foreground reconciliation (no OS scheduler). |
| MAUI Android, emulator (API 36, x86_64) | Verified | The sample's Release build: writes, foreground sync, WorkManager background sync ([recorded runs](#qualifying-on-devices)). |
| MAUI Android, devices | Unverified | Never run on hardware. |
| MAUI iOS | Build-only | The sample compiles for `net10.0-ios` (on Windows, without a Mac); no simulator or device run. |
| MAUI Mac Catalyst | Build-only | The sample compiles for `net10.0-maccatalyst` (on Windows); never run. |
| Native background, Android WorkManager (emulator) | Verified | Background upload, backoff, `am kill` and `am force-stop`, offline, account deletion, `dataSync` foreground service (E4). |
| Native background, BGTaskScheduler and background URLSession; WorkManager on devices | Unverified | No OS-delivered run (E4, R7). |
| PostgreSQL authority | Verified | 17.6 and 18.1 on Windows, 17 on Linux CI. Cloud PostgreSQL not run. |
| SQL Server authority | Verified | 2025 LocalDB on Windows, 2022 Linux container in CI. Azure SQL not run. |
| SQL Server workflows / Change Tracking | Verified (experimental) | LocalDB, same database, restore and process-kill drills. |
| S3-compatible storage (sample recipe) | Verified locally | SeaweedFS 4.48 on loopback: expiry, refresh, multipart, CORS in three engines. |
| Amazon S3, MinIO, external TLS/IAM | Unverified | R6. |
| ASP.NET Core endpoints / HTTP transport | Verified | `TestServer` and Kestrel on loopback; no real network. |
| OpenTelemetry export | Verified in-process | No OTLP collector over a network. |
| Published packages | Verified (consumers) | Package-only consumers pass; clean tagged provenance open (R2). |

**Never run:**

- Any physical Android, iOS or Mac Catalyst device, any iOS simulator or Mac Catalyst run, OS-delivered background work
  outside the Android emulator, and locked-device key access.
- Native Safari, mobile browsers and real browser quota pressure; power-loss durability.
- Amazon S3, MinIO, Azure SQL, cloud PostgreSQL, a real network, an OTLP collector.
- Ten consecutive green CI runs (R1) and an independent cryptography review (R5).

### Benchmarks

The benchmarks live in [`src/Utilities/Bsync/Tests/Bit.Bsync.Benchmarks`](../Tests/Bit.Bsync.Benchmarks) and use BenchmarkDotNet plus a
few custom modes. The results come from one development machine in short runs. Use them as orders of magnitude and as
a regression baseline, not as device claims.

**Workloads**

- **Local:** durable write, read by id, full query; 50-item ordered, filtered and indexed pages (10k/50k documents).
- **Replication:** reconnect with 10,000 queued writes; a new replica pulling 10,000 and 100,000 documents; three-way merge.
- **Allocations:** bytes per pushed document (client plus in-process server).
- **Authority throughput:** concurrent sessions pushing then pulling on SQL Server or PostgreSQL, shared or separate feeds.
- **Offline probe:** p50/p95/p99, allocations and peak memory for staging, indexed pages, packages, encrypted range
  reads and reconnect (seed 1729).

**How to run** (from the repository root; build in Release first for the `.dll` modes)

```bash
dotnet run -c Release --project src/Utilities/Bsync/Tests/Bit.Bsync.Benchmarks -- --filter "*LocalWrite*" "*LocalRead*" "*Merge*" --job short
dotnet run -c Release --project src/Utilities/Bsync/Tests/Bit.Bsync.Benchmarks -- --filter "*Reconnect*"
dotnet run -c Release --project src/Utilities/Bsync/Tests/Bit.Bsync.Benchmarks -- --filter "*InitialPull*"
dotnet run -c Release --project src/Utilities/Bsync/Tests/Bit.Bsync.Benchmarks -- --filter "*ScalePull*"
dotnet run -c Release --project src/Utilities/Bsync/Tests/Bit.Bsync.Benchmarks -- --filter "*LocalQuery*" --job short
dotnet run -c Release --project src/Utilities/Bsync/Tests/Bit.Bsync.Benchmarks -- push-alloc memory        # or sqlite-full
dotnet run -c Release --project src/Utilities/Bsync/Tests/Bit.Bsync.Benchmarks -- offline-probe <absolute-report.json>
dotnet src/Utilities/Bsync/Tests/Bit.Bsync.Benchmarks/bin/Release/net10.0/Bit.Bsync.Benchmarks.dll peak <file.db> 50000
dotnet src/Utilities/Bsync/Tests/Bit.Bsync.Benchmarks/bin/Release/net10.0/Bit.Bsync.Benchmarks.dll throughput sqlserver "<connection to master>" 16 500
dotnet src/Utilities/Bsync/Tests/Bit.Bsync.Benchmarks/bin/Release/net10.0/Bit.Bsync.Benchmarks.dll throughput postgres "<connection to postgres>" 16 500
dotnet src/Utilities/Bsync/Tests/Bit.Bsync.Benchmarks/bin/Release/net10.0/Bit.Bsync.Benchmarks.dll server-alloc postgres "<connection to postgres>"
dotnet src/Utilities/Bsync/Tests/Bit.Bsync.Benchmarks/bin/Release/net10.0/Bit.Bsync.Benchmarks.dll hints 10000
```

The throughput mode creates a temporary database and drops it afterwards. For release evidence, run on an idle machine
and keep the JSON report, the exact command, the commit, the device and drive, and the runtime version.

**Latest recorded numbers.** Measured on Windows 10 22H2 with an Intel Core Ultra 7 255H, .NET 10.0.12 (x64) and
BenchmarkDotNet 0.15.8. The storage device was not recorded. Documents were about 1 KiB. The authority was in-process,
so no network was involved. SQLite used `synchronous=FULL` unless noted. Numbers from September and October 2026.

| Workload | In-memory | SQLite |
|---|---:|---:|
| `WriteAsync` (commit + queue), mean | 9.3 µs | 850 µs (258 µs with `NORMAL`) |
| `GetAsync` by id, 10,000 docs | 0.88 µs | 29.6 µs |
| `QueryAsync` of all 10,000 docs | 38.8 ms | 57.2 ms |
| Ordered 50-item page, no index, 10k / 50k docs (p95) | 32 ms / 318 ms | 61 ms / 365 ms |
| Same page with a declared index, 10k / 50k docs (p95) | 0.22 ms / 0.35 ms | 0.37 ms / 0.47 ms |
| Reconnect, 10,000 queued writes | 824 ms (643 MB alloc.) | 2.36 s (900 MB alloc.) |
| New replica pulls 10,000 docs | 243 ms | 1.00 s |
| New replica pulls 100,000 docs | 6.8 s (2.43 GB alloc.) | 14.3 s (3.57 GB alloc.) |
| Allocated per pushed document | 14.5 KB | 47.2 KB (23.6 KB in 0.6.0, same benchmark, `push-alloc sqlite-full`) |
| SQLite file size, 10,000 clean docs | – | 14.5 MB (1,445 B/doc) |
| Peak working set, open SQLite replica and read one page, 10k / 50k docs | – | 63.6 MiB / 154.9 MiB |
| `BsyncThreeWayMerge.Merge`, ~1 KiB doc | 12.6 µs | – |

| Authority throughput, 16 sessions × 500 docs | Push, shared feed | Push, feed per session | Pull, feed per session |
|---|---:|---:|---:|
| SQL Server 2025 LocalDB, 0.5.0 | ~1,300 ops/s | ~5,300 ops/s | ~33,000 changes/s |
| PostgreSQL 17.6 (default config, same disk), 0.5.0 | 813 ops/s | 10,101 ops/s | 41,528 changes/s |
| SQL Server (local default instance), 0.6.0 set-based push | 1,891 ops/s | 3,694 ops/s | 64,295 changes/s |
| PostgreSQL 18.1 (default config), 0.6.0 set-based push | 10,974 ops/s | 9,853 ops/s | 78,803 changes/s |

A feed's writes are serialized by its lock, so a shared feed slows as sessions compete; separate feeds (tenants)
commit in parallel and pulls take no lock. Since 0.6.0 (P1) a push holds the lock for a fixed number of round trips,
so a shared PostgreSQL feed is about as fast as separate ones. The 0.6.0 SQL Server rows ran on a full local instance,
not LocalDB, so compare them with each other, not with the 0.5.0 rows. Measured December 2026 with
`throughput sqlserver|postgres … 16 500`.

| Server-side measurement (0.6.0) | SQL Server | PostgreSQL |
|---|---:|---:|
| Allocated by the authority per pushed document (`server-alloc`, 10,000 new documents in requests of 500) | 10.6 KB | 9.2 KB |
| One session pushing requests of 500 | 7,850 ops/s | 22,521 ops/s |

| Hint streams (`hints 10000`, Kestrel on loopback, one tenant, read membership, client in the same process) | Result |
|---|---:|
| Open 10,000 SSE streams, at most 256 connecting at a time | 2.4 s |
| A commit read by one principal reaches its stream | 17 ms; no other stream wakes |
| A publisher commit (principals unknown) reaches all 10,000 streams | 148 ms |
| Working set, server and 10,000 clients | 417 MiB |

| IndexedDB replica, 100,000 documents of 2 KiB (Playwright, Windows; `BSYNC_BROWSER_SCAN=100000`) | Chromium | Firefox |
|---|---:|---:|
| Full scan (`QueryAsync`) | 3.3 s | 4.1 s |
| First page of 50 (`QueryPageAsync`) | 27 ms | 4 ms |

SQLite-WASM on OPFS in a worker was measured against IndexedDB for the same access patterns and was slower in every one
(writes 5 to 15 times, scans 3 to 13 times; ADR-050), so the browser store stays IndexedDB.

Browser budgets (asserted by `ScanAndFirstPageWithinBudget` in Chromium and Firefox): a full scan within 0.1 ms per
document plus 2 s, a first page within 250 ms. Since 0.6.0 (P9) a read crosses JS interop once, as one UTF-8 JSON array of
the stored documents. Playwright's WebKit build on Windows needs about 0.7 s for a first page even at 100 documents, so it
is not representative of Safari and has no budget; native Safari runs are E6. Measured December 2026.

Desktop p95 targets: local write or 50-item page 50 ms; 1 MiB package staging or a 16 MiB encrypted range read
250 ms; reconnecting 1,000 writes 10 s; probe peak memory 1 GiB. Writes and indexed pages meet them easily; an
unindexed ordered page misses at 50,000 documents (and at 10,000 with SQLite). No offline-probe results are recorded yet.

**Known performance gaps**

| Gap | Plan item |
|---|---|
| IndexedDB writes still send documents as strings inside JSON; WebKit and Safari have no budgets | E6, R8 |
| A filtered `CountAsync` without an index reads every document; while two writers with different index sets alternate, index queries evaluate the collection in memory | P11 |
| Blazor Server streams the whole scope for a custom order or an index range (memory bounded by the page since 0.6.0, time still linear in the scope) | P15 |
| v1 encrypted appends rewrite the whole partial (quadratic for large objects; use chunked v2) | ADR-025 |
| No phone, tablet or network-latency measurements; per-target budgets, peak memory, write amplification and cancellation latency are not measured | R8, E6 |
