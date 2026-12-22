# Bsync implementation plan: from 0.6 to a production-grade 1.0

- **Prepared:** 2026-11-24, from the source at `7a49daf` (unreleased 0.6.0 on top of published 0.5.0).
- **Status:** active. This is the single plan for the repository. It replaces `docs/Improvement-Plan.md`,
  `docs/roadmap.md` and the dated execution records in `docs/review/`. Those files remain readable in the
  history of the source repository at commit `7a49daf` (archived; not carried into bitlabs).
- **Inputs:** a full review of the source (engine, client session, stores, Blazor layer, server authorities,
  endpoints, blobs, encryption, orchestration) and a survey of comparable sync engines as of November 2026.
- **Release and verification status:** [README](../../README.md#what-this-release-does-not-claim). **Evidence:** [support matrix](../guide.md#support-matrix).
  **Design decisions:** [architecture](architecture.md). **Invariants:** [I01–I29](architecture.md#invariants).

Item ids (`A1`, `P3`, …) are stable; tests and commits should reference them. Each item has a priority:
**P0** blocks any further release, **P1** is required for 1.0, **P2** is required to be competitive after 1.0, **P3** is
optional and taken on evidence (ADR-001).

---

## 1. Where Bsync stands

### 1.1 Strengths to keep

- A sound, documented replication core: atomic local write plus pending operation, immutable retry-safe operations
  with server receipts, per-document optimistic concurrency, a gap-free committed-prefix feed with epochs, resets by
  epoch, scope change and expiry, and kept (never silently overwritten) conflicts.
- Executable guarantees: invariants I01–I29, public store and authority conformance suites, wire fixtures, process-kill
  and seeded randomized convergence tests.
- First-class Blazor WebAssembly (IndexedDB, multi-tab lease) and native (SQLite/SQLCipher) replicas; PostgreSQL and
  SQL Server authorities on the application's own database; one `ISyncCollection<T>` across every render mode.
- No injection or blob path-traversal problems were found; feed ordering under concurrency is correct on both durable
  authorities.

### 1.2 Market position (November 2026)

| Option | Blazor WASM offline | Licence / hosting | Main weakness |
|---|---|---|---|
| PowerSync .NET SDK | No (MAUI/WPF/console only, beta) | FSL service, cloud or self-host | Writes need your own API; no browser .NET story |
| Couchbase Lite .NET | No | Commercial | Couchbase stack only |
| Ditto .NET | No (web SDK is in-memory) | Commercial | Proprietary cloud |
| Datasync Community Toolkit | Weak | MIT | Polling, per-table, no realtime/blobs/merge |
| Dotmim.Sync | No | MIT, one maintainer | Database-to-database polling, no reactive client |
| **Bsync** | **Yes** | MIT, self-hosted on Postgres/SQL Server | See section 2 |

Realm/Atlas Device Sync reached end of life in September 2025, Electric's hosted cloud is being shut down after the
Databricks acquisition, and Amplify DataStore ends in May 2027. "Open source, self-hosted on your own database" is
now a selling point. Bsync's lane is: **the first-class offline-first engine for Blazor WebAssembly, Blazor Hybrid/MAUI
and desktop .NET, on the application's own PostgreSQL or SQL Server**.

What leading engines now offer that Bsync lacks: declarative partial replication (PowerSync Sync Streams, Electric
shapes, Couchbase channels), query-driven sync (Zero, TanStack DB), real-time data push instead of hints plus polling,
reactive live queries over a real query engine, server-side mutators with optimistic rebase (Replicache/Zero),
OPFS/worker-based browser storage, client data migrations, devtools and an admin surface.

---

## 2. Summary of findings

| Area | Most important findings | Workstream |
|---|---|---|
| Security defaults | Endpoints open by default; membership derived from client-written JSON; plaintext accepted by an encrypted IndexedDB store | A |
| Correctness | PostgreSQL restore can reissue versions; poison operations block a replica forever; committed writes reported as `forbidden`; leaked browser lease stops all sync | A |
| Server scale | One writer per scope with N+1 round trips under the feed lock; no pull byte budget; hint fan-out per tenant; in-memory retention | P |
| Client performance | Triple JSON encoding across interop; quadratic index fallback; follower tabs re-query every 2 s; in-memory `Where`/`Order` queries | P |
| Attachments | Download appends per socket read; full cache scans; pins never released; large direct uploads livelock; transient errors become terminal | B |
| Developer experience | About 345 public types; manual wiring; no live queries or Blazor components; business rules only on SQL Server | D |
| Capabilities | No sync rules, no real-time data push, no cross-collection atomicity, whole-document writes only, no client migrations | C |
| Platforms | No OPFS/worker store, no BroadcastChannel, background sync only as samples, no device runs | E |
| Operations | Thin server telemetry, no admin API, no devtools, CI not reliably green, release provenance open | O, R |

---

## 3. Workstream A: security and correctness (P0)

Ship as 0.6.x before any new feature work. Every item needs a regression test that fails before the fix.

| Id | Problem | Where | Change | Done when |
|---|---|---|---|---|
| ~~A1~~ | Sync endpoints are open by default: `ResolveScope` returns `"default"` for every caller, and collection and blob routes do not require authorization (multipart routes do). | `SyncEndpointOptions.cs:28`; `SyncEndpoints.cs:141-227`; `SyncBlobEndpoints.cs:56` | Fail closed: require an explicit `ResolveScope`, refuse unauthenticated principals unless `AllowAnonymous = true`, and log a startup warning for a shared scope. Apply the same rule to every Bsync route. | An unconfigured mapping refuses anonymous requests; HTTP binding tests cover each route group. **Done** (0.6.0): `EndpointAdmissionTests`. |
| ~~A2~~ | `PostgreSqlSyncAuthority.BeginNewEpochAsync` raises only existing feeds and stores no version floor, so a feed created after the backup restarts at version 1 and an old `baseVersion` can match a different state. Violates protocol §6.1. | `PostgreSqlSyncAuthority.cs:909-919`, feed creation `:202`, `:558` | Store `version_floor` in `bs_meta` and create new feeds at it (as SQL Server does). | New conformance case "feed created after restore" passes on all authorities. **Done** (0.6.0): in-memory and HTTP pass; SQL Server and PostgreSQL pass. |
| ~~A3~~ | Any unexpected authority exception becomes a retryable 503. A deterministic failure (validator bug, undeserializable stored document, constraint violation) makes the replica resend the same batch forever. | `SyncEndpoints.cs:532-537`; authorities' push loops | Per-operation savepoint; deterministic failures become `rejected` with stable codes (`server-error`, `invalid-document`); keep 503 for infrastructure faults; count repeated 503s per replica. | A throwing validator rejects one operation while the rest of the batch commits. **Done** (0.6.0): hooks, the SQL Server write handler (savepoint) and unreadable stored documents reject one operation (`server-error`, `invalid-document`); conformance case "Authority A3" passes on in-memory, HTTP and SQL Server; PostgreSQL passes too. Repeated 503s for the same push are counted and logged (O1); a throwing `Readers` callback is handled in A5. |
| ~~A4~~ | A write that removes the caller's own read access commits, but the outcome is rewritten to `rejected(forbidden)`, so the replica parks it and its group as failed. | PostgreSQL `:225,256,1047-1052`; SQL Server `:632,662,1284-1289` | Return `accepted` with the version and without a document (or a new `accepted-hidden` kind behind a feature flag); the replica removes its copy. | Reassigning a task away from oneself ends clean on the device and on the server. **Done** (0.6.0): accepted without a document for replicas that send `features: ["removals"]` on push; the engine purges the clean copy (`HandingAwayEndsClean`, conformance case "Authority A4"). |
| ~~A5~~ | Read membership is computed from submitted JSON. Without app checks, a reader can add principals or remove co-owners. Creating an existing unreadable id is an existence oracle. Check order differs between authorities. | PostgreSQL `:410-446`; SQL Server `:832-834` | Pass previous and new reader sets to `CanWrite`; default policy "only current readers with owner rights may change readers"; identical outcome for unreadable and absent ids; same order on both authorities. | Conformance cases for reader escalation and the oracle. **Done** (0.6.0): a new `CanChangeReaders` hook (all three authorities) gets the readers before and after a write instead of a changed `CanWrite` signature, so existing hooks keep compiling; without it every current reader may change the readers, which is the old behavior (the library has no notion of an owner). All authorities check in one order: clock skew, horizon, membership, stored document, `CanWrite`, reader change, `Validator`, base. A non-reader gets a plain `forbidden` whatever the base, content or hooks. Creating an id that exists but is unreadable still differs from creating an absent one (`forbidden` against `accepted`); hiding that would mean refusing new ids, so the protocol documents it and recommends unguessable ids. A `Readers` callback that throws rejects with `server-error`. Conformance cases "Authority A5" (two) and "Authority A3 A5". |
| ~~A6~~ | Pull batches accept duplicate JSON property names and start one database pull per part, unbounded, and buffer the whole response. | `SyncEndpoints.cs:584-613` | Reject duplicates, cap parts at the mapped collection count, bound concurrency, stream the response. | A request with repeated parts is refused with 400. **Done** (0.6.0): `PullBatchHardeningTests`. |
| ~~A7~~ | Cancelling `IndexedDbReplicaLease.TryAcquireAsync` after JavaScript granted the lock leaks it; every tab then stays Follower until reload. A rejected `navigator.locks.request` never settles. | `IndexedDbReplicaLease.cs:34`; `bsync-indexeddb.js:667-685` | Call with `CancellationToken.None` and release a late grant (as `BrowserAccountResourceLock` does); add `.catch` that resolves `false`. | Browser test: account switch during acquisition leaves another tab able to lead. **Done** (0.6.0): browser tests in all three engines; a refused request fails as `unavailable` rather than resolving `false`. |
| ~~A8~~ | Encrypted IndexedDB accepts records without the `enc1:` prefix, so forged plaintext bypasses the AAD binding; the browser recipe cannot pass a key; there is no rotation. | `bsync-indexeddb.js:213`; `IndexedDbSyncServiceCollectionExtensions.cs:61` | Record an "encrypted from" marker and refuse plaintext afterwards; add paged re-seal and rotation; expose the key in the recipe. | ADR-016 updated; browser test with a forged plaintext record. **Done** (0.6.0) except rotation, moved to A15: sealed `bsync:strict` marker, in-place sealing of plain records, `encryptionKey` recipe parameter. |
| ~~A9~~ | Chunked encryption (v2) manifest AAD has no partial/complete flag or final length, so an earlier partial manifest can authenticate a truncated blob. | `ChunkedEncryptedBlobCache.cs:99,128,290` | Bind `complete` and final length in the manifest AAD and re-seal on publication; optionally verify SHA-256 at end of sequential reads. | Substitution test returns an authentication failure. **Done** (0.6.0): `ChunkedManifestSealingTests`; pre-0.6 manifests verified and resealed on first read. Add a sealing-2 case to the independent Node vector before R5. |
| ~~A10~~ | SQLCipher keys stay in a static connection-string dictionary for the process lifetime. | `SqliteStorePool.cs:14-31,72-96` | Remove pool entries on release and delete; avoid keeping key material in connection strings. | Test asserts no key bytes remain after account deletion. **Done** (0.6.0): `KeyRetentionTests` (no key in any process-wide structure, even while open). |
| ~~A11~~ | `SqliteEncryption.EncryptAsync` replaces the database before removing `-wal`/`-shm` (a crash can leave a plaintext WAL) and clears every pool in the process. | `SqliteEncryption.cs:49-52,178` | Checkpoint and delete WAL first, clear only the affected pool, document that flash storage may retain plaintext. | Process-kill test around the swap. **Done** (0.6.0): `EncryptionProcessKillTests` with a SQLCipher crash host. |
| ~~A12~~ | Blob routes accept CORS-simple requests and reveal existence by status; downloads lack `nosniff` and `Content-Disposition`. | `SyncBlobEndpoints.cs` | Require the `Bsync-Protocol` header on all routes; add security headers. | HTTP tests. **Done** (0.6.0): clients send the header; `RequireProtocolHeader` opt-in until pre-0.6 clients are retired (flip the default in 0.7); plain redirectable reads stay exempt. |
| ~~A13~~ | Blob `finish` deletes the partial before recording access; a lost response forces a full re-upload. | `BlobStores.cs:154-163`; `SyncBlobEndpoints.cs:150` | Record access first, or keep a per-scope completion marker. | Retried finish after a fault returns success. **Done** (0.6.0): completion marker in `FileSystemBlobStore`. |
| ~~A14~~ | IndexedDB edge cases: a blocked open leaks a connection; a closed connection (iOS Safari backgrounding, clearing site data) is never reopened; request-level failures lose their classification (quota). | `bsync-indexeddb.js:88-94,102-127,153` | Close abandoned opens; reopen transparently on `unavailable`; reject only from `onabort`. | Browser tests for each path. **Done** (0.6.0); the quota path has no browser test (quota pressure cannot be produced reliably). |
| ~~A15~~ | Encrypted IndexedDB has no key rotation (split from A8). | `bsync-indexeddb.js` (`enc1:` values carry no key id) | Add a key id to sealed values (`enc2:`), paged re-seal under the new key with both keys available, then retire the old key; record progress so a crash resumes. | Browser test: rotation killed midway resumes and ends with only the new key. **Done** (0.6.0) without a format change: an encrypted rotation-target marker, values that already open with the new key are skipped, and commits re-check the key inside their transaction. |

---

## 4. Workstream P: performance and scale (P1)

Declare budgets before optimizing; record results in [benchmarks](../guide.md#benchmarks) on named hardware.

### 4.1 Server

| Id | Problem | Change | Target |
|---|---|---|---|
| ~~P1~~ | Pushes serialize per scope (usually a tenant) and hold the feed lock across 4–7 round trips per operation; SQL Server runs the app's write handler under the lock; PostgreSQL `pg_notify` inside the transaction serializes commits across all feeds. | Set-based push: load receipts, documents and access rows for all operations in one query each; write with `unnest`/TVP; hold the feed lock only to assign versions; NOTIFY after commit, debounced. Add `lock_timeout`/`statement_timeout`. Evaluate ADR-005 option 1 (snapshot watermark) for PostgreSQL. | Publish a concurrent throughput benchmark (many scopes, many writers per scope) for both authorities. **Done** (0.6.0): set-based push on both authorities (one round trip to lock and load, one to write; PostgreSQL `unnest`, SQL Server table-valued parameters), `LockTimeout`/`StatementTimeout`, PostgreSQL NOTIFY after commit coalesced per scope; snapshot watermark evaluated and not taken (ADR-042). Benchmark in [guide](../guide.md#benchmarks): PostgreSQL shared feed 813 → 10,974 ops/s. |
| ~~P2~~ | Pull pages are bounded by count only; 1,000 documents of up to 4 MiB each can be materialized per request. | Byte budget per page and a maximum document size enforced on push; stream serialization. | Peak server memory per pull bounded by configuration. **Done** (0.6.0): `MaxPageBytes` (default 16 MiB) ends pages early with `hasMore`; `MaxDocumentBytes` (default 4 MiB) rejects larger documents with `payload-too-large`; conformance case "Authority P2" on every authority. |
| ~~P3~~ | Hints fan out per scope, so every commit wakes every client of a tenant (pull stampede, timing leak); the multiplexed channel is unbounded; SQL Server polls every feed every 5 s per instance; subscriber add/remove is O(n). | Subscriber registry keyed by scope and principal; bounded channels; maximum stream lifetime with re-authorization; a small recent-commits table (or global counter) instead of scanning feed heads. | 10,000 SSE clients per instance without O(n²) reconnect cost. Endpoint part **done** (0.6.0): per-scope hub, bounded multiplexed queue, `MaxHintStreamLifetime` (`HintFanOutTests`). Open: per-principal filtering, the SQL Server recent-commits table, the 10,000-client measurement. **Done** (0.6.0): commits name the principals whose access rows changed and hint streams subscribe per principal (`ISyncCommitNotifier.HintPrincipal`); SQL Server polls by `rowversion` below `MIN_ACTIVE_ROWVERSION()`; measured 10,000 SSE streams (`hints 10000`). |
| ~~P4~~ | Retention keeps per-scope samples in memory, never purges in apps that redeploy more often than the horizon, and runs on every instance. | Persist a `(scope, version, recorded_at)` watermark or commit timestamps; purge by age; run on one leader (advisory lock / `sp_getapplock`). | Purge survives restarts; memory independent of scope count. **Done** (0.6.0): `ISyncRetentionState` on both durable authorities: persisted head samples, one runner per collection through a database lock (ADR-043); `DurableRetention` tests. |
| ~~P5~~ | Receipts store a full document copy; conflict and rejected receipts and revoked access rows are never purged; PostgreSQL keys repeat `collection`/`scope` text in every index. | Purge every kind by age; drop the document copy (re-read on replay); compact revoked rows; move PostgreSQL to an integer feed id. | Storage per document close to one copy. **Done** (0.6.0): every receipt kind purged by age, accepted receipts keep no document copy, revoked access rows compacted with the tombstones, PostgreSQL schema 3 keyed by an integer feed id. |
| ~~P6~~ | Each PostgreSQL operation serializes the same document about six times; each pull opens two connections; `BeginNewEpochAsync` briefly exposes an empty epoch. | Serialize once; read the epoch inside the pull transaction; swap it atomically. | Allocation benchmark per pushed document. **Done** (0.6.0): one serialization per pushed document, epoch read in the pull transaction on one connection, atomic epoch swap; `server-alloc` measures 9.2 KB allocated per pushed document. |
| ~~P7~~ | PostgreSQL publications in a caller transaction never hint on the same instance; there is no `NotifyCommitted`; the listener stops silently on unexpected exceptions. | Accept own-instance NOTIFYs flagged as caller transactions; expose `NotifyCommitted`; restart and log on any listener fault. | Single-instance EF publication produces a hint. **Done** (0.6.0): caller-transaction NOTIFYs flagged and delivered on the same instance, `NotifyCommitted`, listener restarts and logs on any fault, throwing subscribers isolated. |
| ~~P8~~ | `ScopedAuthority` and `InMemorySyncServer` grow without bound and sort all documents under a global lock. | Mark them test-only in docs and API; optional eviction. | — **Done** (0.6.0): documented as test, sample and in-process only (XML remarks, production checklist). No eviction: evicting an in-memory authority loses its data. |

### 4.2 Client and browser

| Id | Problem | Change | Target |
|---|---|---|---|
| ~~P9~~ | Documents cross JS interop as JSON strings embedded in JSON (three encodings each way); queries return one giant string; cursors clone whole stored values. | `[JSImport]`/`[JSExport]` with UTF-8 `byte[]`/`MemoryView`; store documents as UTF-8 bytes; return `current` only via `getAll(range, count)`. | 100,000 × 2 KB documents: full scan and first page within declared budgets in Chromium, Firefox and WebKit. **Done** (0.6.0): reads (`query`, `queryPage`, `queryIndex`) return one UTF-8 JSON array of the stored documents as a byte array, parsed in one pass with the document metadata (no strings inside JSON, no second parse). Budgets declared and met at 100,000 × 2 KiB: full scan 3.3 s (Chromium) / 4.1 s (Firefox), first page 27 ms / 4 ms (`ScanAndFirstPageWithinBudget`; guide, browser budgets). Documents stay JSON text in IndexedDB (exact 64-bit numbers, ADR-008) and `IJSRuntime` is kept instead of `[JSImport]` (binary byte arrays already, and wrappable); Playwright WebKit on Windows is recorded without a budget (Safari: E6). |
| ~~P10~~ | Clean IndexedDB records store the document twice; a local write costs three interop round trips plus re-deserialization. | Mirror SQLite's `base_same`; combined read-transform-commit operation that returns the dirty count; skip `ToRecord` when the result is unused. | One interop call per local write. Part **done** (0.6.0): schema 5 flags copies equal to the current document instead of storing them (`SameAsCurrentDocumentsAreStoredOnce`); results the engine ignores are not deserialized again. One interop call per local write **done** (0.6.0): the store remembers the stamped records it read or wrote, a commit answers with the new stamps and the dirty count from its own transaction, and a stale guess is answered with the current records (`LocalWriteIsOneInteropCall`: one call, two after another tab changed the record). |
| ~~P11~~ | When stored index keys are unusable (`"!"` written by a writer with another index set), every page of an index query loads and sorts the whole collection; nothing rebuilds the keys. | Materialize once per walk; a writer with the right set rebuilds in the background; SQLite checks `user_version`/schema epoch inside each write transaction. | Index query cost independent of collection size after rebuild. **Done** (0.6.0): `PrepareIndexAsync` rebuilds on demand (rate-limited) instead of in the background; one evaluation per walk (`IndexRecoveryTests`); SQLite already checked the set in each write transaction. |
| ~~P12~~ | `CountAsync` deserializes everything; the default interface implementation pages with `Skip` (quadratic); the stale sweep restarts from the beginning each batch. | Store-level counts (`IDBIndex.count`, `SELECT COUNT`); `afterId` continuation for sweeps. | — **Done** (0.6.0): `CountLiveAsync`, `GetStaleAsync(..., afterId)`, single-read server count (conformance case "Store P12", `SweepContinuesAfterEachBatch`). |
| ~~P13~~ | SQLite store allocates about 47 KB per pushed document (vs 14.5 KB in memory); `RebuildIndexesAsync` loads everything under the write lock. | Fewer JSON round trips on the push path; paged rebuild. | Within 2× of the in-memory path. **Done** (0.6.0): 47.2 → 23.6 KB per pushed document (in memory 14.3 KB): raw SQLite statements with UTF-8 documents on the update path, SQL-side comparison of equal documents, byte reuse for pure transforms, unused results skipped (`SqlitePushPathTests`, `push-alloc`). The index rebuild streams; it still runs in one write transaction. |
| ~~P14~~ | `LocalReadModel` reads staged keys one by one; the IndexedDB orchestration store opens the database on every call. | Batched reads; cached connection with `onversionchange`. | — **Done** (0.6.0): rows written "must not exist" (`StagingDoesNotReadEachRow`); cached IndexedDB connection (`OrchestrationStoreReusesItsConnection`). |
| ~~P15~~ | `ServerSyncCollection` (Blazor Server and prerendering) reads the whole scope per query and per commit for every circuit and component, and throws above 10,000 documents. | Push `SyncQuery` paging and indexes into the authority reader; coalesce notifications. | Bounded work per query. Paging, streaming counts and coalesced notifications **done** (0.6.0): `ServerCollectionScaleTests`. Ordered and index-range queries **done** (0.6.0): one streaming pass keeps only `Skip + Limit` documents (top-k heap, ties by id), so there is no scan limit and memory is bounded by the page. Pushing index ranges into SQL is not possible without persisted index keys on the server, because index keys are computed by application code; queries that need it belong in an application read model. |

### 4.3 Attachments and blobs

| Id | Problem | Change |
|---|---|---|
| ~~B1~~ | Downloads append whatever one socket read returns (16–64 KB), not `ChunkSize`; each append costs an fsync, a cache scan, and on v1 re-encryption of the whole partial (O(n²)). | `ReadAtLeastAsync(buffer, buffer.Length, throwOnEndOfStream: false)`; align appends with the v2 chunk size. (`HttpBlobTransfer.cs:258`) **Done** (0.6.0): `HttpBlobDownloadChunkingTests`. |
| ~~B2~~ | `ManagedBlobCache.Reserve` scans the whole cache on every write; v1 `SizeAsync` decrypts a whole blob under one global lock. | Running byte total and an LRU index; plaintext length in v1 metadata; per-hash locks. (`ManagedBlobCache.cs:104-156`; `EncryptedBlobCache.cs:20,49-56`) **Done** (0.6.0): running total and LRU index over plain stores, v1 sizes from metadata (`BlobCacheAccountingTests`); the v1 global lock stays for mutations (v1 is bounded to 16 MiB; chunked v2 is the scalable format). |
| ~~B3~~ | Large direct (presigned) uploads restart from byte 0 every time the 30 s attempt budget cancels them. | Skip direct PUT above a size threshold or exempt it from the attempt deadline; make multipart the default for object stores. (`HttpBlobTransfer.cs:31,118-140`; `BlobTransferManager.cs:354,378`) **Done** (0.6.0): `MaxDirectUploadBytes` (default 8 MiB); multipart stays opt-in while experimental. |
| ~~B4~~ | Pins are never released automatically and terminal jobs are never pruned, so the cache fills and downloads fail with `capacity-required`. | Release download pins on completion; "keep offline" as an explicit opt-in pin; prune terminal jobs; fix the Tasks sample. (`BlobTransferManager.cs:199,213,341`) **Done** (0.6.0): download pins released on completion, `keepOffline`, `TerminalJobRetention` pruning (`TransferPinReleaseTests`). The Tasks sample releases attachment pins once the server accepted the task (`TaskAttachments.ReleaseAcceptedAsync`). |
| ~~B5~~ | Locked keys make jobs permanently `Failed`; credential waits resume only per hash and jobs cannot be listed; unexpected exceptions leave jobs `Running` and make `DrainAsync` throw. | Treat key-locked as deferred with retry; `ListAsync(state)`/`ResumeAsync(filter)`; auto-resume after credential renewal; catch-all per job. (`BlobTransferManager.cs:384-397`) **Done** (0.6.0): `TransferJobRecoveryTests`; resume after renewal is the host call `ResumeCredentialWaitsAsync()`. |
| ~~B6~~ | Orphaned import staging is never collected and counts as protected capacity. | Sweep staging older than the lock lifetime during reconcile. **Done** (0.6.0): native (`ReconcileCollectsAbandonedImports`) and browser (`AbandonedImportStagingIsCollected`; an idle mark cleared by any write, removed by a later pass). |
| ~~B7~~ | Synchronous disposal of a pinned stream leaks the pin and the lifetime lock. | Release in the background on `Dispose`. (`ManagedBlobCache.cs:386-391`) **Done** (0.6.0): `SynchronousDisposeReleasesPin`. |
| ~~B8~~ | Every `ReadyToPush` call re-confirms every completed upload with an HTTP request. | Record "confirmed at"; re-check only after the server's collection grace period. **Done** (0.6.0): `UploadConfirmationValidity` (default ten minutes) over `FinishedUtc`. |
| ~~B9~~ | Per-scope blob quotas are missing; `FileSystemBlobStore` lock objects are never removed and are process-local. | Per-scope byte/count quotas; lock eviction; file or distributed lock for shared storage. **Done** (0.6.0): `AuthorizeUploadAsync` quota hook; lock files shared across processes. |
| B10 | Sharing-violation detection uses errno 11; Apple platforms use 35. | Verify on device and add 35. (`BlobCacheLock.cs:43`, `AccountResourceLock.cs:44`) 35 added (0.6.0); still to verify on iOS/Mac Catalyst (E6). |
| ~~B11~~ | `CredentialRenewals.Coalesce` shares one renewal under the first caller's cancellation token. | Run the shared renewal under its own token. **Done** (0.6.0): `CredentialRenewalCoalescingTests`. |
| ~~B12~~ | The nonce-budget ledger costs a durable transaction per seal and is off by default. | Derive per-generation or per-envelope subkeys with HKDF; retire the ledger types. **Done** (0.6.0): per-context subkeys `HKDF-SHA256(key, info = "Bsync.blob-envelope/2\0" || SHA-256(aad))` on native and Web Crypto, legacy envelopes still open, ledger types obsolete (ADR-044, `BlobEnvelopeKeyTests` with an independently computed vector, `BlobEncryptionInteroperatesWithNativeAesGcm`). |

---

## 5. Workstream D: developer experience (P1)

Goal: a typical app reaches offline sync with about three concepts and twenty lines, while every advanced capability
stays reachable.

| Id | Item | Notes |
|---|---|---|
| ~~D1~~ | **API surface reduction.** Audit the roughly 345 public types (core baseline 2,360 lines). Move advanced orchestration (workflows, packages, read-model generations, maintenance, encryption formats, budgets) into separate packages (`Bit.Bsync.Offline`, `Bit.Bsync.Attachments`) or `internal`. | Breaking changes are allowed before 1.0 ([compatibility](architecture.md#compatibility-policy)); record each in the CHANGELOG and the [upgrade notes](../guide.md#upgrading-between-versions). **Done** (0.6.0): the core went from 288 public types (2,397 baseline lines) to 213 (1,741 lines); `Bit.Bsync.Attachments` (68 types: blob caches, encryption, transfers, repair, pins and maintenance, the facade) and `Bit.Bsync.Offline` (37: packages, workflows, read models, background dispatch, diagnostics export) are new packages with unchanged namespaces (ADR-051; upgrade notes). |
| ~~D2~~ | **One builder for clients**: `services.AddBsync(o => o.UseHttp(url).UseIndexedDb()/UseSqlite(path).AddCollection<Note>("notes"))` that wires clock, replica identity, cloner, JSON context, session and coordinator. | Keep the current constructors for tests and custom hosts. **Done** (0.6.0): `services.AddBsync(b => b.UseHttp(url).UseIndexedDb()/UseSqlite(dir)/UseInMemory().UseAccount(…).AddCollection<T>(name, json))` wires cloner, HTTP transport, replica, lease, peer channel and lifecycle (`IBsyncClientStorage` for other stores); the Notes client uses it; `BuilderTests`. |
| ~~D3~~ | **One builder for servers**: `services.AddBsyncServer(o => o.UsePostgreSql(…)/UseSqlServer(…).AddCollection<Note>(…))` plus `app.MapBsync()` with fail-closed authorization (A1). | — **Done** (0.6.0): `services.AddBsyncServer(b => b.UsePostgreSql(…)/UseSqlServer(…)/UseInMemory().AddCollection<T>(name, json, configure: hooks))` and `app.MapBsync(resolveScope)` (fail-closed, one group with shared hints and batched pulls); authorities are also registered as `ISyncAuthority<T>` and retention targets; the Notes server uses it. |
| ~~D4~~ | **Source generator**: generates the JSON context, cloner, field accessors for indexes, merge metadata and typed collection accessors from annotated models. Removes `ISyncEntity` boilerplate (`Id`, `UpdatedAt`, `Deleted` can be generated or moved fully into the envelope). | Must stay trim/AOT-safe. **Done** (0.6.0): `[SyncDocument]` partial classes get `SyncClone`, `SyncIndexes` (`[SyncIndexed]`), `SyncMergeOptions` (`[SyncMergeAsSet]`, `[SyncMergeAsCounter]`) and typed `AddXxx()` client and server registrations bound to the JSON context that serializes them; the `SyncEntity` base class removes the `ISyncEntity` boilerplate. The JSON context stays a declaration (generators cannot feed System.Text.Json's), with `BSYNC001` when missing (ADR-046, `GeneratorTests`). |
| ~~D5~~ | **Live queries**: `ISyncCollection.Subscribe(Action<SyncChange>)` carrying changed ids (already computed by the engine, discarded at `SyncSession.cs:112`), and `LiveQuery<T>` that re-evaluates only when touched ids or index ranges intersect. | Basis for E2 and D6. **Done** (0.6.0): `ISyncCollection.Subscribe(Action<SyncChange>)` with changed ids (`SyncSession.DocumentsChanged`, peer messages, server commits gathered per burst; `SyncChange.Unknown` when not known) and `LiveQuery<T>`, which re-runs only for a shown document, a newly matching one, or an unknown change (`LiveQueryTests`). |
| ~~D6~~ | **Blazor components**: `<SyncQuery>`/`<LiveQuery>` component, cascading `SyncStatus`, conflict and issue UI building blocks, and a `PersistentComponentState` hand-off so Auto mode does not fetch twice or flash empty. | Register-time error when `AddBrowserSyncCollection` is used in a server project. **Done** (0.6.0): `LiveQueryView<T>` (with prerender hand-off through `PersistentComponentState`, so Auto mode neither fetches twice nor flashes empty), `SyncStatusProvider<T>` (cascading `SyncStatus`), `SyncIssueList<T>` with retry, revert, discard and resolve actions (`ComponentTests`); registering a local replica in a server project fails at registration (`LocalReplicaRefusedOnServer`). |
| ~~D7~~ | **Attachments facade**: `Attachments.ImportAsync/OpenAsync/EnsureLocalAsync/EnsureUploadedAsync/RunMaintenanceAsync(budget)` with automatic pin release, retry, resume and reconcile (replaces about seven hand-wired objects). | Depends on B4, B5. **Done** (0.6.0): `Attachments` (`ImportAsync`, `OpenAsync`, `IsLocalAsync`, `EnsureLocalAsync`, `EnsureUploadedAsync`, `ReadyToPush<T>`, `ReleaseAcceptedAsync`, `RunMaintenanceAsync(budget)`), opened by `BrowserAttachments.OpenAsync` or `SqliteAttachments.OpenAsync`; the Tasks sample uses it (`AttachmentsFacadeTests`). |
| ~~D8~~ | **PostgreSQL write handler** with the same contract as SQL Server's `ISyncWriteHandler`, so business rules and domain-table writes run in the sync transaction on both authorities. | — **Done** (0.6.0): `PostgreSqlSyncAuthorityOptions.WriteHandler`, `PushAsync(…, transaction)` and the SQL Server contract (savepoints, A3 rejections, receipts); `PostgreSqlWriteHandlerTests`. |
| ~~D9~~ | **EF Core integration**: map an EF entity set to a sync collection (projection publisher and write handler generated from the model), for both authorities. | **Done** (0.6.0): new package `Bit.Bsync.Server.EntityFrameworkCore`: `SyncEntitySet<TDocument, TEntity>` maps an entity set to a collection from the EF model, `EntityFrameworkWriteHandler` (or `collection.WithEntityFramework(...)`) applies replicated writes in the sync transaction, and `SaveChangesAndPublishAsync` publishes the application's own changes in its transaction; on PostgreSQL and SQL Server (`EntityFrameworkConformance`, ADR-047). |
| ~~D10~~ | **Documentation reset**: a short getting-started per host (WASM, MAUI, WPF, Server), a concepts page, and the README reduced to a landing page. | — **Done** (0.6.0): [getting started](../getting-started.md) per host in about twenty lines each, a [concepts](../concepts.md) page, and a README reduced to status, a quick start and links. |

---

## 6. Workstream C: sync capabilities (P1/P2)

| Id | Priority | Item |
|---|---|---|
| ~~C1~~ | P1 | **Declarative partial replication (sync rules).** Server-defined, parameterized, claim-aware rules (`Rule("my-tasks", (caller, t) => t.AssigneeId == caller.UserId)`) evaluated at write time into membership buckets; clients subscribe to rules and parameters on demand (`collection.Subscribe("project", projectId)`) with eviction when unsubscribed. Builds on ADR-015 membership and removals. New ADR required. **Done** (0.6.0): `SyncRules<T>` (`Add` with an authorization callback, `AddForCaller` bound to the caller) set as `Rules` on all three authorities and the server builder; pulls name a `subscription` (feature `rules`), removals respect the replica's other subscriptions, `leaving` pulls evict; on the client `SyncSubscriptions<T>.Subscribe/Unsubscribe/Set` with per-subscription checkpoints inside the replica checkpoint and refusal handling (ADR-049; conformance cases "Authority C1" on every provider, `SyncRulesTests`). |
| ~~C2~~ | P1 | **Real-time data push.** WebSocket/SignalR stream that carries pages, not just hints, with resumable checkpoints; SSE hints and polling stay as fallbacks. One connection for all collections. **Done** (0.6.0): `POST {prefix}/stream` (feature `pull-stream`) carries pull pages of all of a group's collections on one Server-Sent Events connection per account, continuing from each page's checkpoint after every commit; `HttpPullBatch` shares the connection between an account's transports, and a pull is answered from the delivered page that matches it. Hints and polling stay as fallbacks. SSE over `fetch` instead of WebSocket/SignalR (ADR-045). |
| ~~C3~~ | P1 | **Batched multi-collection push** in one request, matching the existing batched pull. **Done** (0.6.0): `POST {prefix}/push` (feature `push-batch`) on `MapSyncCollections`/`MapBsync` groups; `HttpPullBatch` batches pushes too and the client builder shares one per account (`PushesAreBatched`). |
| C4 | P1 | **Cross-collection dependency groups and consistent multi-collection snapshots** (a shared sequence for a collection group), so parents and children arrive and commit together. Open (0.6.0): blocked on storage layout. IndexedDB and SQLite keep one database per collection, so a parent and its children cannot commit together on the device; a shared per-account store (with a migration of existing replicas) comes first, then cross-collection groups in push batches over one database transaction (PostgreSQL and SQL Server already push in a caller's transaction, D8). |
| ~~C5~~ | P1 | **Client data migrations.** Versioned document schemas with migration functions applied lazily or in pages; server-side upcasters for stored JSON; per-client projection by schema version. Close I17 for documents without an extension-data bag. **Done** (0.6.0): `SyncSchemaMigrations` (JSON `Up` with the stored document, `Down`) served per client schema by the endpoints (`SyncEndpointOptions.Migrations`), closing I17 for migrated schemas (`SchemaMigrationTests`); on the client `SyncOptions.Upgrade` upgrades lazily on read and before push, and `SyncEngine.UpgradeStoredAsync` rewrites the store in pages (`LazyUpgradeTests`). |
| C6 | P2 | **Field-level changes on the wire** (JSON patch or changed-member sets with per-field bases), so concurrent edits of different fields merge without full conflict handling. |
| C7 | P2 | **Named mutators with server execution and client rebase** (Replicache/Zero style) as an alternative to document push for commands that must run server-side; integrate with the existing intent pattern and close I25 (generic command ledger). |
| C8 | P2 | **Integrity checksums** per scope or bucket so replicas detect divergence and self-repair. |
| C9 | P2 | **Change capture from application tables.** PostgreSQL logical decoding; promote SQL Server Change Tracking capture (ADR-041) from experimental. |
| ~~C10~~ | P2 | **Receipt retention safety**: persisted, time-based receipt horizons tied to the offline horizon (see P4) so a replayed success cannot become a conflict. **Done** (0.6.0): receipts carry their database write time and are purged by age, never before `ReceiptHorizon` (validated ≥ `MaxOfflineHorizon`), with persisted head samples (P4, ADR-043). |
| C11 | P3 | **CRDT types for text and lists** via Yjs (yrs/YDotNet) or Loro interop, stored as a document member. |
| C12 | P3 | Peer-to-peer/LAN sync; end-to-end encrypted collections; MySQL and Cosmos DB/MongoDB authorities; an MCP endpoint for agent access. Only on evidence from real use. |

---

## 7. Workstream E: platforms (P1)

| Id | Item |
|---|---|
| ~~E1~~ | **Cross-tab coordination**: BroadcastChannel messages `{collection, ids}` after each commit; followers notify only on real changes (today every follower fires `Changed` every 2 s, `SyncSession.cs:891`); followers ask the leader to push immediately (today writes wait up to the 30 s interval, longer when the leader tab is throttled); hand leadership to a visible tab. Change announcements and push requests **done** (0.6.0): `ISyncPeerChannel`, `BrowserPeerChannel` (`SessionPeerChannelTests`, `PeerChannelConnectsTabs`). Visible-tab handoff **done** (0.6.0): `SyncSession.ReportVisibility` (fed by the browser lifecycle watcher), peer signals `Visible` and `Released`; a hidden lease holder releases between runs and does not take the lease back while a shown session exists (`LeaseMovesToTheVisibleSession`). |
| E2 | **Worker-based browser store**: run the store and the sync loop in a dedicated or shared Web Worker; evaluate SQLite-WASM on OPFS against IndexedDB (ADR-008 asks for evidence; record it). Keep IndexedDB as the fallback. Evaluation **done** (0.6.0): IndexedDB beats SQLite-WASM on OPFS for every access pattern of the store (ADR-050, `src/Tools/Bsync.BrowserStorageEvaluation`); SQLite-WASM is not adopted. Hosting the store and sync loop in a worker is open: Blazor WebAssembly runs the .NET runtime on the page's thread only. |
| ~~E3~~ | **Storage pressure**: react to `persist()` returning false, surface `navigator.storage.estimate()` warnings, document Safari's 7-day eviction for non-installed sites. **Done** (0.6.0): `SyncStatus.Storage` and `StorageNearlyFull` from `navigator.storage.estimate()`, persistence asked again every `PersistenceRetryInterval` after a refusal (`StoragePressureTests`); Safari's seven-day eviction and private windows documented in the [guide](../guide.md#5-lost-browser-storage). |
| ~~E4~~ | **`Bit.Bsync.Maui` package**: supported WorkManager and BGTaskScheduler adapters (today only samples), background URLSession/foreground-service blob transfer, secure-storage key integration, locked-device deferral. **Done** (0.6.0, Build-only): the `Bit.Bsync.Maui` package (`net10.0`, and `net10.0-android`/`-ios`/`-maccatalyst` with `-p:BsyncMauiPlatforms=true`): `BackgroundSyncRuntime`, `WorkManagerScheduler`/`BsyncSyncWorker` with long-running `dataSync` foreground work for transfers, `ProcessingTaskScheduler` (BGTaskScheduler), `UrlSessionBackgroundDownloads` with `BackgroundDownloadInbox`, `SecureStorageLocalKeys`, and locked-device deferral (ADR-048). Device behavior is qualified under E6/R7. |
| ~~E5~~ | **Browser background**: document that sync is foreground-only; optional service-worker integration for Background Sync where available. **Done** (0.6.0): documented as foreground-only; Background Sync is not used because it runs a service worker without the .NET runtime and exists only in Chromium (rationale in the [guide](../guide.md#5-lost-browser-storage)). |
| E6 | **Device qualification**: run SQLite/SQLCipher and the MAUI sample on Android, iOS and Mac Catalyst; run browser tests on native Safari and mobile browsers; run SQLite on Linux and macOS. |

---

## 8. Workstream O: operations and tooling (P1/P2)

| Id | Item |
|---|---|
| ~~O1~~ | Server `ActivitySource`, latency histograms, feed-lock wait, replication lag per scope, poison-operation and repeated-503 metrics, hint subscriber counts (today two counters, `SyncEndpoints.cs:48-52`). Endpoint part **done** (0.6.0): `Bsync.Server` activities, `bsync.server.request.duration`, `bsync.server.hints.subscribers` (`ServerTelemetryTests`). Open: feed-lock wait and replication lag in the authorities, poison-operation metrics. Rest **done** (0.6.0): `bsync.authority.push.lock_wait`, `bsync.authority.pull.versions_behind` (replication lag), poison operations as `bsync.authority.operation_failures` (A3) and `bsync.server.push.repeated_unavailable` with a warning log (`RepeatedUnavailablePushesAreCounted`, `AuthorityMetricsAreRecorded`). |
| ~~O2~~ | Admin API: feed heads, replica audit, stuck replicas, conflicts and rejections per scope, retention state, epoch operations. **Done** (0.6.0): `ISyncAdministration` (feed heads, retention horizons, accepted/conflict/rejection receipts per scope, epoch) on all authorities, `ISyncReplicaAudit.GetQuietAsync` (stuck replicas) and `app.MapBsyncAdmin(audit)` (authenticated callers only; put an operator policy on it) (`AdminEndpointTests`, `FeedStates`). |
| ~~O3~~ | Devtools: an in-app diagnostics component (queue, conflicts, last errors, checkpoint, storage) and an offline diagnostic export viewer. **Done** (0.6.0): `SyncDiagnosticsPanel<T>` (status, storage, issues with retry/revert/keep-server actions) and `OfflineDiagnosticReportView` with `OfflineDiagnosticReport.ReadJson` (`ComponentTests`). |
| ~~O4~~ | Rate limiting and quotas guidance with ASP.NET Core rate limiter recipes per scope and per principal. **Done** (0.6.0): per-tenant and per-user recipes with `Retry-After`, hint-stream concurrency and size quotas in the [guide](../guide.md#9-rate-limits-and-quotas-o4). |
| ~~O5~~ | Lock-order guidance (domain rows before feed or the reverse, consistently) and `AcquirePublicationLockAsync` on PostgreSQL too. **Done** (0.6.0): `PostgreSqlSyncAuthority.AcquirePublicationLockAsync`; lock order (feed before domain rows) documented on both authorities and in ADR-042. |
| ~~O6~~ | Restore drill scripts (`pg_dump`/`pg_restore`, SQL Server backup/restore) wired into CI. **Done** (0.6.0): `PostgreSqlRestoreDrillTests` (pg_dump/pg_restore; CI installs the PostgreSQL 17 client) and `SqlServerRestoreDrillTests` (BACKUP/RESTORE via the server backup folder) run in the CI database jobs. |

---

## 9. Workstream R: qualification and release (P0 for every release)

Carried forward from the previous plans; still open.

| Id | Gate |
|---|---|
| R1 | Make CI reliably green: ten consecutive designated qualification runs on Windows, Linux and macOS, with infrastructure failures separated from product failures. |
| R2 | Releases only from a clean checkout at an immutable tag; archive checksums, assembly/PDB pairing, Source Link and remote source verification recorded per release; never reuse a published version with different bytes. Resolve or formally close the 0.2.0 provenance mismatch. |
| R3 | Old-client/new-server and new-client/old-server process fixtures for every wire-affecting change; fixtures captured from published 0.4.0 and 0.5.0 binaries. |
| R4 | Qualify a maintained SQLite/SQLCipher distribution per supported native target. |
| R5 | Independent cryptography review of the blob envelopes (after A9 and B12) and of IndexedDB record encryption (after A8). |
| R6 | Real object-store evidence: S3-compatible service and MinIO, browser CORS without forwarding credentials. |
| R7 | Physical-device evidence for every advertised background, locked-key and lifecycle behavior (E4, E6); no support claim without it (I28). |
| R8 | Performance and storage budgets declared per target and measured: p50/p95/p99 latency, allocations, peak memory, physical write amplification, cancellation latency. |
| R9 | Public API baselines, source-generated contexts, docs, support matrix and compatibility notes agree for every release. |

---

## 10. Milestones

| Version | Content | Exit criteria |
|---|---|---|
| **0.6.x** | A1–A15, B1, B3, B4, B5 (minimum), R1 | All P0 items closed with regression tests; CI green ten runs in a row. |
| **0.7** | P1–P15, B2, B6–B12, E1, O1 | Published server throughput and browser 100k-document benchmarks within declared budgets. |
| **0.8** | D1–D8, D10, C3, C5 | New getting-started under twenty lines per host; public surface audited and baselines updated. |
| **0.9** | C1, C2, C4, E2, E3, E4, O2, O3 | Sync rules and real-time push pass conformance on both authorities; worker store decision recorded. |
| **1.0** | R2–R9, E6, D9 | Release gates met on the declared support matrix; API frozen under semantic versioning. |
| **1.x** | C6–C12, E5, O4–O6 | Taken on evidence from real use. |

---

## 11. Rules for implementation

1. Every change names its item id; every bug fix starts with a failing test.
2. Protocol changes get a feature flag in `features`, fixtures in `src/Utilities/Bsync/Tests/Bit.Bsync.Tests/Fixtures/protocol`, and an update to
   [protocol v1](../protocol.md); older peers keep working (ADR-011).
3. Store and authority changes must pass the public conformance suites on every provider.
4. New decisions get a new `ADR-NNN` section in [architecture](architecture.md); superseded ADRs are marked, not deleted.
5. Evidence goes into the [support matrix](../guide.md#support-matrix) and the CHANGELOG; breaking changes and upgrade steps go into the CHANGELOG and the
   [upgrade notes](../guide.md#upgrading-between-versions). Do not add dated execution records
   to `docs/`; put run artifacts in CI artifacts and summarize results in the pull request.
6. Keep this plan current: tick items in the tables (add a "Done in" column entry or strike through) in the same change
   that completes them.

---

## 12. Known limitations today

- Durable authorities: PostgreSQL (verified with PostgreSQL 17.6 and 18.1) and SQL Server (verified on SQL Server 2025 LocalDB and a local default instance);
  the in-memory authority is for tests and samples.
- SQLite is verified on Windows only; IndexedDB in Playwright's Chromium, Firefox and WebKit on Windows. No Android,
  iOS, Mac Catalyst or native Safari runs.
- Full-document replacement drops fields unknown to an older writer unless the document declares
  `[JsonExtensionData]` or the server maps the writer's schema with `SyncSchemaMigrations` (I17; C5 done, C6 open).
- With the default conflict policy, replicas converge only after kept conflicts are resolved or discarded; an app must
  surface them.
- Parents and children in different collections are not committed together: each collection's replica is its own
  database, so cross-collection dependency groups and snapshots (C4) need a shared per-account store first.
- `Bit.Bsync.Maui` builds for Android, iOS and Mac Catalyst but has not run on a device (E6, R7).
- Queries evaluate `Where` and custom `Order` in memory; a custom order reads the whole collection (P11, D5).
- CI is not yet reliably green; browser, WPF and MAUI tests have run on Windows only (R1, E6).
