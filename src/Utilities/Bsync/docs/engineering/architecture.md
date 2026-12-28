# Bsync architecture

How Bsync works, why it is built this way, what it guarantees and where its limits are. This page holds the design
decisions (ADR-001 to ADR-052), the invariants (I01–I29) and the compatibility policy. Source comments cite ADR and
invariant numbers; they keep their meaning here.

Related: [protocol specification](../protocol.md), [guide](../guide.md) (using and operating Bsync),
[implementation plan](implementation-plan.md) (open work, item ids such as `A1`, `P3`, `C1`), [README](../../README.md).

1. [Overview](#overview)
2. [Core model](#core-model)
3. Decisions: [replication core](#replication-core), [local storage](#local-storage), [server](#server),
   [security and identity](#security-and-identity), [offline orchestration and content](#offline-orchestration-and-content),
   [lifecycle and execution](#lifecycle-and-execution), [compatibility and release](#compatibility-and-release)
4. [Invariants](#invariants)
5. [Compatibility policy](#compatibility-policy)

---

## Overview

Bsync replicates JSON documents between local replicas on devices and an authoritative server. Applications write to
the local replica first; a sync loop pushes pending operations and pulls committed changes. The same application model
and conflict policy run in Blazor WebAssembly (IndexedDB), native hosts (SQLite) and server-connected hosts.

```
 component ─► IBsyncCollection<T> ─┬─► BsyncLocalSyncCollection ─► BsyncSession (loop, triggers, backoff, lease, hints)
                                  │                              │     ▲ BsyncCoordinator (all collections of an account)
                                  │   local write (atomic) ─► BsyncEngine ─► IBsyncLocalStore.UpdateAsync (compare-and-transform)
                                  │                              │          InMemory | SQLite | IndexedDB
                                  │                              ▼
                                  │                       IBsyncTransport: HTTP (pull, push, SSE hints) | in-process
                                  └─► BsyncServerSyncCollection ──────┤ (server-rendered hosts call the authority in-process)
                                                                 ▼
                                  endpoints (scope from auth) ─► IBsyncAuthority: InMemory (tests) | PostgreSQL | SQL Server
                                                                 feeds, versions, receipts, membership, retention, epochs
```

| Component | Role |
|---|---|
| `BsyncEngine<T>` | Protocol logic: prepares operations, correlates outcomes, applies pull pages, runs conflict policies, resets. Single-flight per store. |
| `IBsyncLocalStore<T>` | Durable replica: one atomic multi-record compare-and-transform plus bounded reads. Records hold current, base, base version, local revision, pending operation, rejection, observed state, kept conflict and generation. |
| `BsyncSession<T>`, `BsyncCoordinator` | Own the loop of an account: triggers (writes, interval, hints, online/visibility), backoff, execution lease, account switch, pause/resume, goal waits. |
| `IBsyncTransport<T>` | `BsyncHttpSyncTransport` (with batched pull and multiplexed hints) or `BsyncInProcessTransport`. |
| `IBsyncAuthority<T>` | Controlled write service: per-document compare-and-set, receipts, feed, read membership, retention, epochs. |
| Endpoints (`Bit.Bsync.Server.AspNetCore`) | HTTP binding; scope from the authenticated principal; problem-details codes; blob and multipart routes. |
| Blobs (`Bsync.Blobs`) | Content-addressed (SHA-256) attachments: transfers, durable jobs, managed cache with pins and capacity, optional encryption. |
| Orchestration | Account-scoped metadata beside the replica: orchestration store, account composition, execution leases, offline packages, workflows, read models, maintenance. |

**Data flow.** A local write commits the new state and its pending operation in one store transaction and returns a
`BsyncLocalWriteReceipt`. A push sends operations (id, base version, payload); the authority answers one outcome per
operation (`accepted`, `conflict`, `rejected`, `retry-later`) and replays duplicates from receipts. A pull sends an
opaque checkpoint and receives a page of `(document, version)` and removals; page and checkpoint commit together.
Hints carry no data; they only trigger a pull, so losing them never loses data.

**Packages** (ADR-012, ADR-051): `Bsync` (with its source generator), `Bit.Bsync.Attachments`, `Bit.Bsync.Offline`,
`Bit.Bsync.Blazor` (storage-independent: components, the server-connected collection, browser wake-ups and tab
coordination as session features), `Bit.Bsync.Storage.IndexedDb`, `Bit.Bsync.Attachments.Browser` (the browser's
attachment storage), `Bit.Bsync.Storage.Sqlite`, `Bit.Bsync.Storage.Bsqlite`
(the SQLite store on Bit.Bsqlite, port plan O8),
`Bit.Bsync.Storage.BlazeDb` (a store on Bit.BlazeDb, port plan O19),
`Bit.Bsync.Server.AspNetCore`, `Bit.Bsync.Server.PostgreSql`, `Bit.Bsync.Server.SqlServer`,
`Bit.Bsync.Server.EntityFrameworkCore`; `net10.0` only. `Bit.Bsync.Maui` also targets Android, iOS and Mac Catalyst (ADR-048).

---

## Core model

### Replication metadata (ADR-003)

| Metadata | Owner | Purpose |
|---|---|---|
| Local revision | Replica, local only | Increments on every local write; decides whether an acknowledgement still describes the latest edit. |
| Operation id (GUIDv7) | Replica; wire; receipts | Identifies one immutable logical write for deduplication. |
| Server version (`long ≥ 1`) | Server | Per-document concurrency token, strictly increasing per document. |
| Checkpoint (opaque) | Server | Feed position with epoch and a hash of collection, scope and scope fingerprint. Never parsed by clients. |
| Origin HLC (`UpdatedAt`) | Authoring replica | When the state was authored; input to time-based policies only. Never re-stamped by the server. |

Replication metadata lives in the `BsyncRecord` envelope, not on the entity. 64-bit numbers are decimal strings on the
wire. The hybrid logical clock is bounded, validated and strictly monotonic per node; it is seeded from the store's
clock high-water mark after a restart and corrected, never moved backwards, when the device is ahead (ADR-017).

### Feed, checkpoints and epochs (ADR-005)

- A checkpoint denotes a **committed, gap-free prefix** of a feed (one feed per collection and scope). A page holds at
  most one change per document, in feed order; `hasMore` requires the checkpoint to advance.
- An **epoch** names a feed history. After a restore the authority starts a new epoch above a **version floor**, so an
  old base version can never match a different state. The floor is always explicit (`BeginNewEpochAsync(floor)`, the
  admin route's required `versionFloor`, the in-memory `VersionFloor` with `RestoreFrom`): the epoch alone does not
  protect pending changes, which keep their base version across the reset.
- On `reset-required` the replica starts a new **generation** and resnapshots. Reason `epoch` hides records the server no
  longer has; `scope-changed` and `expired` purge clean records that are no longer visible (locally only). Pending edits,
  operations and kept conflicts always survive.
- Purging tombstones raises a **retention horizon**: older checkpoints get `expired` (an issued checkpoint of an empty feed
  included), and an edit on a purged version is rejected with `base-expired` instead of resurrecting the document.

### Consistency model (ADR-002)

Guaranteed: atomic local writes (state and pending intent together); per-document optimistic concurrency (accept only if
base version equals current; independent documents, partial batch acceptance is normal); all-or-nothing dependency
groups where the authority advertises `groups`; a committed-prefix feed; resumable eventual convergence under the I20
assumptions; truthful confirmation levels (saved locally, pending, accepted by the server, rejected, conflicted).
`BsyncResult.IsComplete` means only that the queue was drained and the pull reached the server's checkpoint at that moment.

Not guaranteed: cross-document ordering on other replicas, read-your-writes across replicas before a pull, causal
consistency, bounded staleness, consistent multi-collection snapshots (C4), field-level changes on the wire (C6).

---

## Replication core

### ADR-001: Build a native protocol rather than adopt an existing system

Build a portable C# protocol and engine, borrowing concepts, not code: document + checkpoint pull and assumed-master
conflicts (RxDB/CouchDB), persisted operation identity and server-authoritative outcomes (Replicache/Zero), checkpoints
that never skip pending uploads (PowerSync), version/ETag concurrency (Datasync). In 2026 no option combined offline
Blazor WebAssembly, native .NET and a document conflict model. Consequence: Bsync owns protocol correctness and every
provider, mitigated by numbered invariants, randomized and fault-injection tests and public conformance suites; a new
provider is supported only after it passes them. Optional capabilities are added on evidence. **Status:** Accepted.

### ADR-002: Consistency model and scope

Per-document optimistic concurrency with an authoritative server and eventual convergence, as described in
[Consistency model](#consistency-model-adr-002); global serializability and causal consistency were rejected (impossible
offline, or need cross-document dependency tracking). Invariants spanning documents must live in one document or use
dependency groups. Cross-collection groups and snapshots are tracked in [implementation plan](implementation-plan.md)
(C4). **Status:** Accepted.

### ADR-003: Separation of replication metadata

Five separate values replace the prototype's server-stamped HLC, which made last-writer-wins depend on upload order (see
[Replication metadata](#replication-metadata-adr-003)). Rejected: version fields on entities (protocol state in domain
models) and content hashes as versions (unordered, costly). An authority may use one global sequence or per-feed
sequences as long as per-document versions increase. **Status:** Accepted.

### ADR-005: Committed-prefix feed ordering and epochs

Checkpoints are opaque, carry an epoch and cover a committed, gap-free prefix. Values assigned before commit
(timestamps, `rowversion`, `IDENTITY`) are never feed positions: a slower transaction could commit a lower value after a
reader passed it. PostgreSQL and SQL Server lock the feed row for the whole push, so version `n+1` becomes visible only
after `n` committed or rolled back (verified with a real uncommitted lower version and with 12 writers on two instances).
Cost: one writer per feed; a `pg_snapshot_xmin` watermark is the fallback if throughput requires it. A new epoch's version
floor also applies to feeds created afterwards, on every authority (A2). Remaining: set-based push (P1), tracked in
[implementation plan](implementation-plan.md). **Status:** Accepted; in-memory, PostgreSQL, SQL Server.

### ADR-006: Conflict model, policies and defaults

The server detects conflicts; an `IBsyncConflictHandler` on the client sees the server state, the edit's base and the latest
local state and returns `AcceptMaster`, `KeepFork`, `Resolve(doc)` or `Defer`. Handlers are pure and never re-run for
replays; a resolution commits only if the local revision is unchanged. The three sides reach the handler in the current
shape (`BsyncOptions.Upgrade`, C5), the one the editor saw, so a field an upgrade fills does not look changed on both sides.
Editors that keep a copy open while sync runs save conditionally: `WriteAsync(document, expected)` and
`ResolveConflictAsync(id, resolved, expectedServer)` take the origin timestamp of the revision (or of the conflict's server
side) the user saw and, checked atomically in the store transform, refuse with `BsyncStaleWriteException` when a pull,
decision, revert or other save replaced it; the server's acceptance of the replica's own edit keeps its timestamp, so saves
chain on their receipts. The check relies on every other server state carrying a new origin timestamp, including content an
authority publishes itself (the reference authorities stamp one when published content changes): a server state that changed
content under the timestamp the editor read cannot be told from that revision. `BsyncHlcTimestamp.MinValue` as the expected
revision means "no live document": it creates over nothing, a tombstone or a record hidden after a reset (what the
collection's reads return as absent), and any other value matches only a live document. One background step renews the
timestamp of the replica's own edit: a `clock-skew` rejection restamps it (ADR-017), so a save chained on that edit's
receipt is refused and the editor reads the document again. Components reach the same checks through
`IBsyncCollection.SaveAsync(document, expected)` and `IBsyncCollection.ResolveConflictAsync(id, resolved, expectedServer)`
(which `BsyncIssueItem.ResolveAsync` uses with the server timestamp the issue was listed with), which return `Conflict`
instead of throwing; `BsyncWriteResult.LocalRevision` names the local revision a write created, for `BsyncGoal.Accepted`.
The unconditional overloads keep last-writer-wins on the local replica. The default `Defer` adopts the server state and
keeps the local change durably as a conflict until the app resolves or discards it. Alternatives: `ClientWins`,
`ServerWins`, `LastWriteWins`, delegate, and `BsyncThreeWayMergeConflictHandler` (field-level JSON merge; sets and counters
only when declared). Delete versus update is an ordinary conflict; server rejections are parked, not conflicts.
Dependency groups (`SaveAllAsync`) are committed, sent and applied all or nothing; a failing member parks its group.
Consequence: with `Defer`, apps must surface conflicts to converge. Field-level wire changes, server mutators and CRDTs
(C6, C7, C11) are tracked in [implementation plan](implementation-plan.md). **Status:** Accepted.

### ADR-013: Recovery of local work and damaged replicas

Never lose or duplicate unsynchronized work silently. Parked rejections can be retried as a **new** operation or
reverted to the newest known server state (after a reset, of the new history: a base the restore lost is never shown
again; a record hidden after a reset, a removal or A4 keeps no earlier server state, so reverting a later edit hides it
again); export/import moves local work between stores with operation ids
preserved, so a write that already reached the server replays from its receipt. A newer server state the destination already
held stays as the newest known one (observed): the imported change still goes on its own base, and reverting it returns there. `BsyncSqliteStoreRecovery` moves damaged
files aside (never deletes them), salvages rows with local work past damaged pages and resnapshots clean data. Domain
upgrades use `upgrade-required`; documents upgrade on read (`BsyncDocumentUpgrade.TryTake`). Limits: no salvage for IndexedDB
(evicted data is lost); an upload in flight across a shape change gets `operation-id-reused`, and the replica resends the same
operation (payload, base, group) under a new id, without parking it or failing its group; if the first attempt was applied, the answer is a
conflict with the replica's own write (its origin timestamp), which the replica takes as the acceptance instead of running its conflict
policy, so a later edit (a counter increment) is sent once on the confirmed state. Each session's engine stamps with a node of its own
(`BsyncHybridLogicalClock.ForInstance`: the replica's node id plus a random suffix; the replica's identity sent to the server stays the node id),
so a timestamp issued by such a node identifies one write and proves it alone, even when the server stored adjusted content (a write handler's
canonical document, a newer type). A bare or shared node (a clock made with the constructor, or a node id too long for the suffix) may issue the
same timestamp from two engines writing to one replica, so the content must match too: compared as JSON with the metadata of a
`BsyncDocumentCloner.Json` cloner (or the client builder's document type); without it the conflict goes to the policy. A pending operation is never rewritten, not by
`UpgradeStoredAsync` either: an upgrade applies to operations prepared after it, and a resend carries the first attempt's payload. A resend
that meets a conflict that is not its own write may have been applied before later writes: the handler gets
`BsyncConflictContext.MayAlreadyBeApplied`, and the three-way merge leaves a counter changed on both sides to its fallback instead of adding the
increment again. Whether a change was sent is persisted with the record (`BsyncRecord.SentGeneration`: the replica generation of the first
attempt, written in the same commit as the operation, before the request leaves), so it survives restarts and the replacement of an operation
(a regrouped or released group) until the change settles; an operation stored by an earlier version without it counts as sent. A new operation
that does not leave after all (its group is incomplete because a member was edited, regrouped or parked while preparing) is taken back in the
next commit with the mark it replaced, and a rejected first attempt (also a local `payload-too-large`) clears the mark: neither was applied.
Narrowing `MayAlreadyBeApplied` further (to replaced or reissued operations) was considered and declined: a conflict on a resend of the same
operation id proves the earlier attempt was not applied only while its receipt is kept, and authorities may expire receipts (protocol section 4)
without the replica knowing; a missed flag counts a counter's increment twice, a spurious one only keeps the conflict for a decision. A create
(no base) sent before is not resent once the server's history may have moved past it: after a reset other than `epoch` since its first attempt
(a new generation; an `epoch` reset carries the mark of a change sent in the generation it ended into the new one, since a restored history
decides a resend with its own receipts, but not an older mark nor a change already parked), or when the replica pulled a deletion of it
meanwhile at or below the last pull's retention horizon (a live state is no reason: the server answers with a conflict). The server could not tell the resend
from a new document and would bring back a document deleted and purged since, so the record is parked with `outcome-unknown`;
`RetryRejectedAsync` re-creates it deliberately, `RevertAsync` discards it; a later local edit or deletion is stored but keeps the record
parked (an edit is no such decision, and a restore must not carry it as an ordinary sent change). The engine resends such a create only after a pull answered after
the lost attempt: `SyncAsync` pulls first, and a `PushAsync` with one pulls once before it (as it does, once, for a replica that
never pulled and has pending work: a later pull from the start would claim it holds nothing and miss removals of what it
pushed, protocol section 3.2). Work imported into another store counts as sent
in the destination's current generation (generations of two stores do not compare), so a reset before the move is not detected there.
`BsyncSqliteStoreRecovery` rebuilds in a generation above both the salvaged records' and the damaged file's own: a change sent in the
damaged file's generation counts as sent in the new one, and one sent before a reset the file went through keeps its older generation, so
it stays parked; only when the damaged metadata cannot be read does every sent change count as sent in the new generation. **Status:** Accepted.

### ADR-017: Correcting a device clock that is ahead of the server

Pull responses carry `serverTime`; a device ahead by a second or more applies `BsyncHybridLogicalClock.PhysicalOffset`
(timestamps never go backwards; a device behind is left alone). Writes stamped before the first pull and rejected with
`clock-skew` are re-stamped once, in order, as new operations, and the clock high-water mark is reset. This is safe
because timestamps above the server bound were never accepted anywhere. Opt out with
`BsyncOptions.RestampSkewedWrites` if the app copied `UpdatedAt` elsewhere before upload. **Status:** Accepted.

---

## Local storage

### ADR-004: Atomic store operations, ownership and queue coalescing

One primitive, `UpdateAsync(updates, checkpoint?)`, applies pure transforms to the committed state of several records
and optionally the checkpoint, atomically; transforms get copies and may run more than once, which allows optimistic
implementations. A generic transaction object was rejected (it cannot span .NET/JS awaits in IndexedDB). One engine
replicates a store at a time; local writes never wait for the network. A record has at most one pending operation:
unsent edits coalesce, a sent operation is immutable. Stores never alias application objects. A store rebuilds index keys another
writer left unusable when the index is next queried (at most once a minute), and a walk without usable keys evaluates
the collection once (P11). **Status:** Accepted; three
stores pass `BsyncLocalStoreConformance`.

### ADR-008: Browser storage: IndexedDB baseline

IndexedDB through a narrow JS bridge: read records with write stamps, run transforms in .NET, then commit in one
strict-durability transaction that aborts if a stamp changed, and retry. Documents are stored as JSON strings to keep
64-bit numbers and unknown members exact. A Web Locks lease elects one replicating tab, but correctness relies on the
stamps. Tabs exchange hints over a BroadcastChannel (E1): committed change ids, and a follower's request that the
holder push; a lost hint only delays work to the next tick or interval. Quota, eviction and private-mode failures are errors, never success. SQLite-WASM on OPFS is deferred until a
benchmark needs it. Not tested: native Safari, mobile browsers, real quota pressure. A cancelled lease request releases a
late grant (A7); an open abandoned after its blocked timeout is closed, a connection the browser closed is reopened
transparently, and transaction failures keep their cause (A14). Reads cross interop once as a UTF-8 JSON array of the
stored documents, parsed in one pass (P9); the documents stay JSON text in IndexedDB, and `[JSImport]` was not adopted:
the store is reached through `IJSRuntime` (whose byte arrays are already binary in WebAssembly), which tests and hosts can
wrap. SQLite-WASM on OPFS and a worker-hosted store were evaluated and not adopted (ADR-050). **Status:** Accepted.

BlazeDb's multi-tab mode (`BsyncBlazeDbOptions.MultiTab`, O19) has no Bsync lease between tabs: BlazeDb's writer lock
elects the tab that writes and replicates, and the others read a read-only replica. A follower's write runs inside a
speculative BlazeDb transaction on its replica (BlazeDb ADR-026) while the follower holds the database's gate, so no read
sees it and no reload or takeover replaces the replica meanwhile; the touched rows (one change set for the store's open
and the write) are taken before the rollback and applied by the writer in one transaction only if each is still as the
follower read it, which keeps the write atomic and isolated across tabs (I03). A forwarded write is never applied after
the follower gave up on it, nor reported failed and applied later: each request carries a deadline on the clock the tabs
share, the writer refuses one it takes up after it before changing anything and otherwise tells the follower it accepted
it, the follower waits for an accepted request's answer for as long as the writer holds the lock, and the writer records
the ids of the requests it applies in the same transaction, so a follower that takes the lock over from a writer that
never answered reads from the database whether its write landed. A follower reloads after each change it
hears of, and BlazeDb replays only the log records appended since (BlazeDb ADR-025), rebuilding from the snapshot only
after a checkpoint, so neither a write nor a catch-up copies the database. A speculative write that fails, or whose rollback fails to undo a
speculative write, marks the replica stale, so the next read reloads it instead of seeing rows the writer never wrote. Earlier, each follower write exported the
replica into a private in-memory database and each reload rebuilt the whole replica.

### ADR-051: A smaller core, with attachments and offline orchestration as packages

D1: the core package carried 288 public types, most of them for attachments and offline content that a typical app
never touches. 0.6.0 splits it along existing dependency lines, keeping namespaces so code that uses the types only
needs a package reference: `Bsync` (213 types: protocol, engine, client session and collection, server authority,
stores, conflicts, testing) ← `Bit.Bsync.Attachments` (68: blob caches, encryption, transfers and repair, pins and their
maintenance, the `BsyncAttachments` facade, account maintenance and composition) ← `Bit.Bsync.Offline` (37: offline packages and
package sets, recoverable workflows, local read models, background work dispatch, offline diagnostics export).
`Bit.Bsync.Storage.IndexedDb` and `Bit.Bsync.Server.AspNetCore` reference `Bit.Bsync.Attachments` (the browser's blob store,
the blob routes); `Bit.Bsync.Blazor` and the other stores do not, `Bit.Bsync.Maui` references `Bit.Bsync.Offline`. The one dependency that pointed upwards, blob maintenance reading
package manifests to resolve package pins, became a reader that `Bit.Bsync.Offline` registers when it loads; without it a
package pin is kept (unknown), never released. `BsyncOfflineDiagnosticReport` stays in the core so diagnostics viewers need
only it. Type forwarding was not possible (the new packages depend on the core), so this is a binary break for 0.5.0
consumers of the moved types; sources compile once the package is referenced. **Status:** Accepted (D1).

**Every package optional** (amends the split above, still 0.6.0): no package may force one the app does not need, so
`Bit.Bsync.Offline` and `Bit.Bsync.Server.AspNetCore` no longer reference `Bit.Bsync.Attachments`; both depend on the core
alone. Offline packages exist to pin blobs, so they (14 public types: `BsyncOfflinePackageManager`, manifests, package
sets, snapshots, readiness and preparation status) moved into `Bit.Bsync.Attachments`, and blob maintenance reads package
manifests directly instead of through the reader `Bit.Bsync.Offline` registered when it loaded (that static hook is gone,
and so is the case of a package pin kept only because the reader was missing). The offline diagnostics export reads
blob, transfer, repair and package records by their stored values and spells their states from its own name tables,
which a unit test keeps equal to the enums; the report format did not change. The core grew by the five blob wire
contracts the ASP.NET Core routes serve (`BsyncBlobCodes`, `IBsyncMultipartUploadProtocol`, `BsyncMultipartUploadSession`,
`BsyncMultipartPartTicket`, `BsyncMultipartPartReceipt`, in `Protocol/`); `Bit.Bsync.Attachments` forwards them
(`[TypeForwardedTo]`), so assemblies built against an earlier preview still bind. The dependencies are now
`Bsync` ← `Bit.Bsync.Attachments`, `Bsync` ← `Bit.Bsync.Offline`, `Bsync` ← `Bit.Bsync.Server.AspNetCore`;
`Bit.Bsync.Maui` references both `Bit.Bsync.Attachments` and `Bit.Bsync.Offline`. The browser's attachment storage
(`BsyncBrowserAttachments`, `BsyncBrowserBlobStore`, `BsyncBrowserBlobCacheLock`, `BsyncBrowserBlobEncryption`,
`BsyncBrowserStorageEstimate` and their two browser modules) moved from `Bit.Bsync.Storage.IndexedDb` to
`Bit.Bsync.Attachments.Browser`, which references `Bit.Bsync.Attachments` and `Bit.Bsync.Storage.IndexedDb`, so
`Bit.Bsync.Storage.IndexedDb` no longer references `Bit.Bsync.Attachments` and an IndexedDB app without files takes
neither the attachments package nor its scripts. **Status:** Accepted.

### ADR-050: Browser storage stays IndexedDB on the page's thread

Evidence for ADR-008 (E2), from `src/Tools/Bsync.BrowserStorageEvaluation` (`node run.mjs 20000 2048`: 20,000 documents
of 2 KiB written in transactions of 1,000, a full scan and an ordered first page of 50; Playwright 1.63 on Windows,
December 2026):

| | IndexedDB write / scan / first page | SQLite-WASM 3.54 (opfs-sahpool, worker) write / scan / first page |
|---|---|---|
| Chromium 153 | 0.30 s / 0.19 s / 0.9 ms | 4.47 s / 2.55 s / 6.7 ms |
| Firefox 155 | 0.59 s / 0.19 s / 9 ms | 2.88 s / 0.58 s / 3 ms |
| WebKit (Playwright build) | 307 s / 0.16 s / 3 ms | fails to open (OPFS access handle error) |

IndexedDB is faster for every pattern the store uses, and the SQLite path adds a worker hop for each call that the
numbers do not include; so SQLite-WASM is not adopted, and IndexedDB stays the only browser store. The store and the
sync loop also stay on the page's thread: Blazor WebAssembly runs the .NET runtime, and with it the engine, the
transforms and the JSON work, on that thread, and a worker could host only the JavaScript half of each call, adding a
message hop without removing .NET work. Revisit when .NET can run a second runtime in a worker for Blazor, or when a
browser's IndexedDB becomes the bottleneck in a measurement. **Status:** Accepted (E2 evaluation).

### ADR-018: Declared secondary indexes in local stores

Index keys are computed in .NET from the typed document (`BsyncIndex<T>.Create(name, d => d.Field, version)`) with one
order-preserving string encoding and stored with the record in the same transaction: SQLite table `bs_index`, one
IndexedDB `multiEntry` index over `ixKeys` (new indexes need no database upgrade). Why: a custom order loaded the whole
collection (p95 above 300 ms for a page of 50,000 documents; now under 0.5 ms), and `json_extract` would sort
differently from IndexedDB. Extractors must be pure; change `version` when one changes. Strings sort ordinally, with
unpaired surrogates keyed as U+FFFD (a store's UTF-16 or UTF-8 key encoding would refuse or replace them); decimals keep
every digit; an enum is keyed as its underlying integer. An index has one value type, so types never interleave. The
index signature stored next to the keys (`name@version;...#encoding`) names the encoding's version, so a new encoding
rebuilds stored keys once, like a new index set. A writer
with another index set marks keys unusable and queries fall back to memory; background rebuild is P11 in the
[implementation plan](implementation-plan.md). While two versions of an app share one IndexedDB database (tabs open
across a deployment that changed an index set, an extractor version or the key encoding), their signatures differ: each
version's writes mark the other's keys unusable, so indexed queries fall back to memory and a store of either version
rebuilds the keys when it opens, until the older tabs are closed. Results stay correct; only the speed is lost.
**Status:** Accepted.

### ADR-023: Full-reconciliation local read-model generations

`BsyncLocalReadModel` builds a derived view from an explicitly captured stable snapshot into a new immutable generation, in
fenced batches, then switches an active pointer atomically; failures keep the previous generation and recovery rebuilds
from scratch. Why: observer callbacks are transient and live pagination is not a snapshot. The host must supply a real
snapshot (database snapshot, immutable export, or a gate quiescing **all** writers and replication). For small and
medium views; generation cleanup comes with the owned variant (ADR-027). **Status:** Accepted.

---

## Server

### ADR-009: Controlled write service and change capture

All writes to synchronized collections go through one authoritative service that does the conditional write, the
receipt and the feed append in one transaction; HTTP and in-process callers share it (I18). Concurrency comes from the
database, never a process lock. PostgreSQL first, on Npgsql directly; SQL Server second (ADR-014). Writes that bypass the
service are unsupported unless published explicitly (ADR-014, ADR-040) or captured (ADR-041). Both durable authorities
run `IBsyncWriteHandler<T>` (D8). EF Core integration and logical decoding (D9, C9) are tracked in
[implementation plan](implementation-plan.md).
**Status:** Accepted.

### ADR-014: SQL Server authority on the application's database

Protocol tables live in a `bsync` schema of the application's database; application tables stay the system of record.
The feed row is locked (`UPDLOCK, HOLDLOCK`) for the push (ADR-005). Write APIs accept a caller `DbTransaction`, so EF
Core `SaveChanges` and a feed append commit together. `IBsyncWriteHandler<T>` runs in the transaction after protocol
checks and returns `Accept(canonical)`, `Conflict`, `Reject` (receipt kept) or `RetryLater` (no receipt); it must not
commit or do network I/O and never runs for replays. `IBsyncPublisher<T>` adds server-originated changes under the same
lock; called by a write handler in the push's transaction and feed, it takes its versions from the push, which writes the
feed's sequence once at the end, and it refuses the push's own documents (decided from the state the push loaded). A
publisher never keeps a supplied `UpdatedAt` further ahead than `MaxClockSkew`, so its clock cannot be dragged forward. Shared writable documents live once in a group scope. After a restore call `BeginNewEpochAsync(versionFloor)`.
Pushes are set-based (ADR-042); commit polling reads only feeds whose `rowversion` changed. **Status:** Accepted;
verified on SQL Server 2025 LocalDB.

### ADR-015: Read membership in the feed and removals without a resnapshot

With `Readers` and `PrincipalKey`, the authority computes a document's readers at every write and keeps one access row
per document and principal, versioned under the feed lock. A pull reads only the caller's rows, so pages are full and
cost follows what the caller sees. Revocation returns the id in `removals`: clean copies are purged, dirty ones hidden
and parked as `forbidden`. `CanRead` only filters pages, with membership as without: the authority cannot tell whether a
caller it refuses ever held a document, so a removal for a refused reader could name a document that reader never saw
(an earlier 0.6.0 preview sent one on every change of it). A document `CanRead` starts refusing therefore stays on
replicas that pulled it before; with membership, `CanRead` must not depend on content that changes, and such rules are
expressed as `Readers` or sync rules (ADR-049), whose revocations are removals. Peers without the `removals` feature get `reset-required` (`scope-changed`) instead. Writes and
direct reads require current membership, checked before anything else about the document, so a non-reader learns only
`forbidden`; an optional `CanChangeReaders` hook authorizes writes that change the readers (A5). A separate grant log was rejected (second allocator, dangling grants). Membership is
still derived from the submitted JSON, so apps with roles beyond "reader" set `CanChangeReaders`; declarative sync rules
build on it (ADR-049). **Status:** Accepted; all three authorities.

### ADR-049: Sync rules as membership buckets

Declarative partial replication (C1) reuses read membership instead of adding a second feed: `BsyncRules<T>` names rules
whose values put a document into buckets (`rule:value`, hashed when the value cannot be an id), computed at every write
as its "readers", so each bucket has versioned access rows and pages stay full. A replica pulls one subscription at a
time; the server resolves it to a bucket from the authenticated caller (a parameterized rule asks the application, a
caller-bound rule takes the parameter from the caller), binds the checkpoint to the bucket, and suppresses the removal of
a document another named subscription still holds. Leaving a subscription is a pull from the start that returns, as
removals, what no remaining subscription holds. Admission for writes and direct reads asks whether the caller may hold
any bucket of the stored document, and a write must leave the document in one, so a replica cannot inject documents
into buckets it cannot read. The client keeps every subscription's checkpoint inside its one replica checkpoint, so
stores and the engine are unchanged; a subscription the server refuses is dropped, and one that was held resets the
replica, the only way to learn which documents it brought. Per-subscription local stores and a server-side subscription
registry were rejected: the first multiplies replicas and queries, the second adds server state the client already
holds. Hints follow the buckets too (feature `hint-subscriptions`): a hint or page stream names the subscriptions its
replica holds (a query parameter on the `GET` hint routes, the pull requests themselves on `POST {prefix}/stream`), the
server resolves them for the caller as it resolves `also` (`IBsyncCommitNotifier.HintPrincipals`), dropping those the
caller may not hold, and registers the stream in the hint hub under every resolved bucket key; commits already name the
bucket keys whose access rows they touched, so the hub needs nothing else. The server resolves the list again at each
wake and ends the stream, before sending anything, when the result differs, so a caller who lost a bucket mid-stream
learns nothing more from it and reconnects with what it may hold now; that costs one resolution per subscription and
check, at most one check per stream a second (a sooner wake waits, coalescing commits, and is checked before it
sends), and a `GET` request names at most 64 subscriptions (clients above that, or above 6 KiB encoded, name none). A
stream that names nothing (an older client) still wakes on every commit of its scope rather than being refused, unless
the server sets `RequireHintSubscriptions`, which treats it as naming an empty list (refusing it was rejected: a 0.6.0
client opens its stream before its first pull names anything, and the page stream would fail as a whole for one
collection); while that is off, the first stream of a collection with rules logs `SyncHintsWithoutSubscriptions`. The
client reopens its stream when the set it names changes, and only then, since a reopened stream makes every replica on
it resync. Deriving the buckets from the caller alone was rejected: parameterized rules
have no caller-side list of parameters. **Status:** Accepted (C1); in-memory, PostgreSQL, SQL Server and EF Core.

### ADR-024: SQL Server capture spike

Kept caller-transaction publication and an explicit projection outbox as the supported routes; automatic capture is
justified only for uncontrolled writers. A LocalDB spike validated a Change Tracking snapshot boundary and recorded the
candidate algorithm (validate minimum valid version, capture in one snapshot, resnapshot on invalid boundary, external
restore epoch, track every related table). CDC was not adopted (high privileges, Agent jobs, unproven snapshot/log
handoff). **Status:** Historical; superseded by ADR-041.

### ADR-040: Relational workflow helpers with caller-owned transactions

`Bit.Bsync.Server.SqlServer.Workflows` provides a command ledger (command id bound to actor and payload fingerprint; result
committed with the domain change; expired results never re-execute), a coalesced projection outbox rebuilt from canonical
state under the feed lock, and an external-effect outbox (durable attempts, claims, receiver deduplication or status
lookup, otherwise `reconciliation-required`), plus `AddBitBsyncWorkflowWorker`. Helpers use the caller's transaction and
never commit it; feed locks are taken in one fixed order before domain rows; migrations are explicit deployment steps.
Broader qualification and PostgreSQL equivalents (D8, O5) are tracked in [implementation plan](implementation-plan.md).
**Status:** Experimental.

### ADR-042: Set-based pushes with feed writes at the end

A push locks its feed row, then loads every receipt, document and access row of the request in the same round trip
(PostgreSQL batch with `= ANY`, SQL Server table-valued parameters), decides every operation in memory in protocol
order, and writes documents, access rows, receipts and the new feed head in one more round trip. The lock is still held
until commit, so versions stay a committed prefix (ADR-005); only its length changes, from four to seven round trips
per operation to a constant. Write handlers run in between, in the transaction, with a savepoint per operation and per
dependency group, and do not see the feed rows of earlier operations of the same request. PostgreSQL notifies after
commit, coalesced per scope. A snapshot watermark that would release the lock before commit (ADR-005 option 1) was
evaluated and not taken: the constant lock length removes most of the contention it would address, and it would make
pulls wait on in-flight versions. **Status:** Accepted; both durable authorities (P1, D8).

### ADR-043: Retention state in the authority's database

`BsyncRetention` purges by version, so it needs to know which version was a feed's head a horizon ago. Authorities with
a database implement `IBsyncRetentionState`: a head-sample table written on each run, receipts stamped with the
database time and purged by age whatever their kind, and a session-level database lock (`pg_try_advisory_lock`,
`sp_getapplock`) so one instance at a time purges a collection. In-memory samples remain for other targets. A
per-version commit timestamp was rejected: it would add a column to every document row for a coarse, hourly need.
**Status:** Accepted (P4, P5, C10).

### ADR-047: EF Core entity sets as sync collections

`Bit.Bsync.Server.EntityFrameworkCore` (D9) maps an EF entity set to a sync collection with `BsyncEntitySet<TDocument,
TEntity>`: the single-property primary key is the document id, members are copied by name as the EF model maps them
(the key, concurrency tokens and values generated on updates are not written), and `ToDocument`/`Apply` replace the copy where shapes differ. Both
directions reuse existing contracts instead of new authority code: replicated writes go through an `IBsyncWriteHandler`
that opens a DbContext on the authority's connection and enlists in its transaction (ADR-014), and the application's own
changes go through `IBsyncPublisher` in the transaction of `SaveChangesAndPublishAsync`, so rows and feed always commit
together on PostgreSQL and SQL Server. Rows are keyed by id alone, so a write to a row of another scope is `forbidden`,
as is one that leaves the row in another scope, which is checked on the row read again after saving.
Interceptors were rejected for publishing: a `SaveChanges` without an explicit transaction has already committed when
`SavedChanges` runs. The package reflects over member names, so it is not trim-safe (EF Core is not either).
**Status:** Accepted (D9).

### ADR-046: A source generator beside System.Text.Json's, not instead of it

The `Bsync` package carries an incremental generator (D4) for `[SyncDocument]` partial classes: the `IBsyncEntity`
declaration, `SyncClone` (object initializer copies; collections of value types and strings are copied, value types and
strings assigned, immutable collections shared; any other member type skips the cloner with `BSYNC003` and the JSON
cloner is used), `SyncIndexes`, `SyncMergeOptions` (JSON pointers from `[JsonPropertyName]` or the context's camel-case
policy) and typed `AddXxx()` registrations bound to the JSON context that serializes the class. Source generators do not
see each other's output, so generating the JSON context or the `Id`/`UpdatedAt`/`Deleted` members would make them
invisible to System.Text.Json's generator: the context stays a declaration the generator finds, and the entity members
come from the `BsyncEntity` base class (in a referenced assembly, so System.Text.Json sees them) or the class itself
(`BSYNC005` otherwise). Moving the members into the envelope was rejected: it changes the wire format and every store.
Everything generated is plain C# without reflection, so it is trim and AOT safe. **Status:** Accepted (D4).

### ADR-045: Live pages on one Server-Sent Events stream per account

A grouped server streams pull pages, not only hints, on `POST {prefix}/stream` (C2). The client names each collection's
next pull request; the server pulls it on connect and after each commit in the caller's scope and continues from each
page's checkpoint, so the stream needs no messages from the client. The client keeps delivered pages keyed by the exact
request they answer and serves its next pull from one when it matches; with sync rules the stream listens for the
subscriptions those requests name (ADR-049), and the client reconnects it when a collection's next request holds others; when the client pulled on its own meanwhile, its
checkpoint and the stream's differ until both reach the feed head, where checkpoints coincide again, so the worst case
is one page sent twice. The pull itself is unchanged (same authority call, validation, audit and metrics), so
correctness still rests on pulls (I13). The transports of an account share one connection through `BsyncHttpPullBatch`; a
collection that starts listening later reconnects it with the larger set. WebSockets or SignalR were rejected for now:
a second transport with its own authentication, proxy and scaling story, for a one-way flow that Server-Sent Events over
`fetch` already carry on HTTP/2 and in the browser; a bidirectional channel can follow if pushes over it prove useful.
**Status:** Accepted (C2).

### ADR-041: Bounded SQL Server Change Tracking capture

`BsyncSqlServerChangeTrackingCapture` stages changed keys (including deletes) from 1–32 tables in one snapshot transaction, at
most 10,000 keys per sealed batch, then publishes current state, applied marker and cursor in one transaction. Callbacks
reread canonical data and derive membership; initial and resnapshot callbacks replace the **complete** scope. Large
resnapshots build isolated generations (up to 1,000,000 keys) and activate them under locks with a bounded final delta.
Limits: one database, single-column keys, no CDC; a restore must change the external epoch; an expired boundary forces a
resnapshot. Promotion from experimental (C9) is tracked in [implementation plan](implementation-plan.md).
**Status:** Experimental; supersedes ADR-024.

---

## Security and identity

### ADR-010: Authentication, scope identity and revocation

Authority comes from the authenticated context, never request bodies. A scope is (tenant, principal or group,
collection, filter, schema version); its fingerprint is bound into checkpoints, and a changed scope gets
`reset-required` (`scope-changed`). Receipts are per scope with a request fingerprint; replays and conflicts are filtered
by read authorization. Replicas have an id and incarnation (new after restore or cloning). Revocation removes local
copies without global deletion. No database credentials or client secrets in WebAssembly; logs redact tokens and
documents. Every route fails closed (A1): `ResolveScope` is required, anonymous callers get 401 unless the application sets
`AllowAnonymous`, and a scope shared by every caller (`SharedScope`) is logged at startup. Blob routes answer with
`nosniff` and attachment downloads, and can require `Bsync-Protocol` so browsers always preflight (A12); a scope holds a
bounded number of unfinished uploads and bytes in them (`MaxPartialUploadsPerScope`, `MaxPartialBytesPerScope`, B9): an
append starts an upload when the store holds none for it, whatever offset it claims, and a store creates one only at
offset 0 (`IBsyncBlobStore.AppendAsync`). The
operator API refuses to serve unless an operator policy guards it and nothing allows anonymous callers on it (O2).
**Status:** Accepted.

### ADR-016: Encryption at rest and replica wipe

Threat model: a lost device or copied file, and the next user of a shared device; not malware running as the user, XSS,
the server, or metadata (ids, sizes, index values, timing). Wipe: `DeleteReplicaAsync` stops replication and deletes the
account's replica; the browser recipe requests persistent storage. SQLite uses SQLCipher (the app adds
`bundle_e_sqlcipher` instead of `bundle_e_sqlite3`; raw 32-byte key, rekey, encrypt in place); IndexedDB uses an AES-GCM
envelope per value with the record key as associated data (keys and index values stay plain). The app supplies keys; a
wrong or missing key fails explicitly, never as an empty replica. SQLite connection strings never carry the key (A10):
each physical connection is keyed with `PRAGMA key` and tagged with a one-way fingerprint, so pools (Bsync's and
Microsoft.Data.Sqlite's) hold no key and a pooled connection is reused only for the same key. Encrypting in place folds
and removes the plain write-ahead log before the swap and closes only that file's pool (A11); deleted plain blocks may
survive on flash storage. An encrypted IndexedDB replica keeps a sealed `bsync:strict` marker once every value is sealed
(a plain replica opened with a key is sealed in place first) and then refuses plain values (A8). `BsyncIndexedDbEncryption.RotateKeyAsync`
re-encrypts under a new key behind an encrypted rotation-target marker, resumable after a crash; commits from handles
opened before the rotation are refused (A15). BlazeDb encrypts whole files with their name as associated data; a small
file sealed with the key (`bsync-key.blz`) tells a wrong key from damage, and an unencrypted one (`bsync-collections.blz`)
names the collections a database may hold, so one whose key is gone is deleted only when nothing unasked goes with it. Its rotation, and encrypting a plain database,
write every file with the new key beside the old ones, decide with one atomic write and then replace the old ones, which
needs no more room than the second copy, so an interruption or a full device leaves the database in one key. In multi-tab
mode every open tab holds a shared Web Lock on the database, and a key change takes it alone. An open database's key crosses
tabs only with `ShareEncryptionKey`, and opens only the database there is: a new or plain one gets the application's own.
Unmaintained SQLCipher
bundle (R4) is tracked in [implementation plan](implementation-plan.md). **Status:** Accepted; opt-in.

### ADR-025: Encrypted blob envelopes (v1)

`BsyncEncryptedBlobCache` encrypts partial and complete blobs with AES-256-GCM (`nonce | ciphertext | tag`), binding account,
plaintext hash, mode, key and length as associated data, and checks digest, length, tag and plaintext hash before
exposing bytes. Platform and Web Crypto only. Objects are capped at 16 MiB; appends rewrite and opens authenticate the
whole object. Rotation and migration (copy-and-verify, source kept) commit through metadata CAS; key or data failures
never trigger repair or empty fallback. Hashes, sizes and timing stay visible. Since 0.6.0 every envelope is sealed with
a subkey derived from the key and its associated data (ADR-044), so random nonces need no per-key budget. Sizes come
from the metadata length (bound into the associated data) without decrypting. Cryptographic review (R5) is tracked in
[implementation plan](implementation-plan.md). **Status:** Accepted; opt-in.

### ADR-027: Account composition, owned read models and protected metadata

`BsyncAccountComposition` opens registered resources under shared physical account ownership and deletes them with the same
registry (lock order: account, execution, content, short metadata transactions). Orchestration feature versions are
permanent barriers (2 for protected payloads and chunked v2, 3 for package sets); older readers refuse them, so close old
processes first (`UpgradeFeatureStoreAsync`). `BsyncProtectedOrchestrationStore` encrypts selected record kinds with an
AES-GCM envelope (fence records stay clear; credentials never belong there; no plaintext fallback). Owned read models
(`read-model-v2/`) add reader lifetimes and bounded collection. Rollback to an older valid snapshot is not detected.
**Status:** Accepted; opt-in; cryptographic review open (R5).

### ADR-028: Experimental chunked encrypted blobs (v2)

`BsyncChunkedEncryptedBlobCache` stores objects up to 1 GiB as immutable AES-256-GCM chunks (64 KiB–1 MiB) plus an
encrypted manifest, binding account, hash, generation, key, index and length; fresh random nonces on every seal.
Journals precede physical writes, so crashes leave accounted orphans, never progress pointing at missing data. Readers
are asynchronous and hold one decrypted chunk. Recovery quarantines old state, which is never collected automatically.
Proposed ceiling: 2^24 seals per actual key across all uses. Manifest sealing 2 (A9) binds the manifest's role
(`manifest/partial` or `manifest/complete`) and length into the associated data, and completion reseals the manifest as
complete, so an earlier partial manifest cannot authenticate as a truncated object. Pre-0.6 manifests (sealing 0) stay
readable: the first `OpenReadAsync` verifies the whole plaintext hash and reseals them; sequential reads to the end also
check the hash. Chunks and manifests are sealed with per-context subkeys (ADR-044); independent review (R5) is tracked
in [implementation plan](implementation-plan.md). **Status:** Experimental.

### ADR-035: Chunk scrubbing and key-retention observations

`ScrubAsync` authenticates a bounded number of chunks per call against the sealed manifest and advances an encrypted
CAS checkpoint, so scans resume; `Complete` means every chunk authenticated over the scan, not at one instant.
A per-generation key journal makes key obligations visible to `GetKeyRetentionPageAsync`. The page is an observation,
not permission: hosts delete keys only after a full scan under exclusive ownership, counting v1 data, metadata and
backups. **Status:** Experimental (with ADR-028).

### ADR-036: Encryption invocation admission and browser capacity ledger

`BsyncBudgetedBlobEncryption` reserves one invocation per seal, keyed by a hash of the actual key so aliases cannot reset it;
reservations are never refunded and the persisted ceiling can only be lowered. Multi-device keys need a shared or
partitioned budget. IndexedDB blob storage (schema 3) keeps a capacity ledger in the same transaction as payload writes,
uses Blob-backed objects with bounded range reads, and reconciles in pages after external changes. The invocation ledger
is superseded by per-context subkeys (ADR-044); its types were removed before 1.0 (envelopes it sealed are ordinary
envelopes of the wrapped provider, so nothing is needed to read them). **Status:** Invocation admission superseded
by ADR-044; capacity ledger accepted, qualification open.

### ADR-044: Per-context envelope subkeys

Every AES-256-GCM seal (blob envelopes v1, chunks and manifests v2, protected metadata) uses the subkey
`HKDF-SHA256(key, salt = empty, info = "Bsync.blob-envelope/2\0" || SHA-256(associated data))`. The associated data
already names the context (account, hash, generation, chunk index, part, record), so each context has its own AES key
and the 96-bit random-nonce birthday bound applies to the seals of one context (a few rewrites), not to every seal ever
made with the key; no durable invocation counter is needed. The envelope layout and size are unchanged, so offsets and
size accounting stay as they are. Opening tries the subkey, then the key itself, so envelopes written before 0.6.0 stay
readable; 0.5.0 cannot read envelopes written since. Native (`HKDF`) and Web Crypto (`deriveKey` with HKDF) derive the
same key; a known-answer vector computed outside the library pins it. A per-envelope random salt was rejected: it
would grow every envelope by 32 bytes and change every size and offset computation. **Status:** Accepted (B12); part
of the cryptographic review (R5).

---

## Offline orchestration and content

### ADR-020: Account lifecycle and versioned orchestration persistence

Document pending operations stay authoritative; orchestration metadata never duplicates the outbox. `BsyncAccountScope`
is a local partition key, not authorization. `IBsyncOrchestrationStore` offers bounded keyset pages and atomic
compare-and-write batches with independent schemas. `BsyncExecutionLease` fences every scheduler commit inside the storage
transaction, so a stale worker cannot overwrite a successor. `BsyncCoordinator` opens, suspends and deletes accounts;
deletion is journaled outside the deleted resources and refuses pending or unknown work by default. Optional physical
account locks block deletion while another participant is live. Locked keys or missing credentials keep local data and
never produce an empty store. **Status:** Accepted; implementation in progress (browser and device gates open).

### ADR-021: Managed content and immutable package activation

`BsyncBlobTransferManager` persists transfer jobs with deadlines and backoff (never credentials or signed URLs). Completion
means verified bytes, not business acceptance. `BsyncManagedBlobCache` records pin owners, reserves capacity before writes and
guards deletion with a **non-expiring** physical lock, because an expiring fence could let a delayed worker delete newly
pinned content. Package manifests are immutable (≤ 256 items); activation verifies every required item and switches one
pointer atomically, so an incomplete candidate never replaces a complete revision. Over a plain store the cache keeps
a running byte total and an LRU index of unpinned entries in the same atomic metadata write as each entry, so a
reservation does not scan the cache; bytes outside any entry are re-measured on an interval and before any refusal.
Over encrypted or chunked stores every reservation measures every entry. Reconciliation removes import staging left
idle for an hour (B6). The full reconciliation runs when `BsyncAttachments` opens the cache; its periodic maintenance
then reconciles one bounded page of entries per call (at most 64, within a quarter of its budget), continuing where the
previous call stopped, and writes only entries that changed, so it can run after each sync. **Status:** Accepted; implementation in progress.

### ADR-022: Recoverable workflows, command identity and controlled publication

`BsyncRecoverableWorkflow` persists step definition and progress before effects, fenced by the execution lease; effects get a
stable identity and must be idempotent (crash after effect means replay, not exactly once). `BsyncBackgroundWorkDispatcher`
persists requests before asking the OS scheduler. Intent contracts separate local persistence, transport and execution
status; command ledgers and outboxes became package helpers in ADR-040. Writers lock feeds before domain rows in one
total order; never call `ReplaceScopeAsync` with an incomplete snapshot. A generic command ledger (C7, I25) and supported
mobile schedulers (E4) are tracked in [implementation plan](implementation-plan.md). **Status:** Accepted;
implementation in progress.

### ADR-026: Verified content repair and cooperative preparation deadlines

`BsyncBlobVerification.VerifyAsync` separates missing, damaged, key, cryptographic, format and I/O outcomes. Providers with
`IBsyncBlobCacheReplacement` stage a replacement and promote it atomically only after full-hash verification, so open readers
keep their bytes. The transfer manager repairs under continuous content ownership with a durable repair journal.
Preparation runs under one cooperative deadline; started work is joined, never abandoned. Limits: no repair without the
capability (encrypted v1, third-party caches); interrupted verification restarts; do not mix versions on one cache.
**Status:** Accepted.

### ADR-029: Exclusive account maintenance and owner reconciliation

`BsyncAccountMaintenance` runs an ordered plan of 1–32 versioned steps under exclusive account ownership (`Busy` while any
participant is live, never takeover), within one deadline and at most 32 pages per call, resuming from a checkpoint bound
to the step list. Steps must be replay-safe and free of network effects; dry runs change nothing. Built-in steps restore
pins from manifests and jobs and remove orphan pins only when every owner is provably gone. Safety is favoured over
availability. **Status:** Accepted; opt-in.

### ADR-038: Resumable multipart upload

`BsyncResumableMultipartUpload` plugs into the existing transfer manager. An operation id is committed before initiation and
every restart reconciles with server receipts. Parts are 5–16 MiB, at most 1,000, sent by a credential-free client
without redirects; completion counts only after server-side verification, and removes the resume state so the operation
is never replayed. An operation or session the authority no longer holds (404, or 410 from the routes) is dropped and
the upload starts once more under a new operation id. Routes require authentication, the `Bsync-Protocol: 1` header
(so a cross-site page cannot send them as simple requests with the user's cookies; `BsyncHttpMultipartUploadProtocol`
sends it) and a host resolver; a 501 at initiation is the only fallback. An S3 recipe ships in the Tasks sample. Real-provider evidence (R6)
and large direct uploads (B3) are tracked in [implementation plan](implementation-plan.md). **Status:** Experimental.

### ADR-039: Atomic package sets

One immutable root binds 1–32 child packages by id, revision and manifest hash; activation switches one active-root
pointer and snapshots open every child through it. Flat only; schema 2 allows optional children reported as unavailable
rather than failing. First use raises the orchestration feature version to 3, which published 0.5.0 refuses; stop old
processes under exclusive ownership first. **Status:** Experimental.

---

## Lifecycle and execution

### ADR-007: Hosting profiles, application API and lifecycle

| Profile | Replica | Offline writes | Confirmation |
|---|---|---|---|
| Browser (WASM, PWA, Auto after activation) | IndexedDB per account | Yes | Local commit, then server |
| Native (MAUI, WPF, WinForms, headless) | SQLite | Yes | Local commit, then server |
| Server-connected (Interactive Server) | None; authority in-process | No | Server commit |
| Request (static SSR, prerender) | None | No | Server commit |

One facade, `IBsyncCollection<T>`, over `BsyncLocalSyncCollection` or `BsyncServerSyncCollection`; explicit DI recipes per profile,
no runtime guessing. Prerendered state is never imported into a replica, so it cannot overwrite unsynced edits. The
session owns its background work; account switch is a barrier. `BsyncServerSyncCollection` reads default-order queries page
by page, streams counts, sorts at most 10,000 documents for a custom order or an index range, and coalesces commit
notifications (P15). Its write base is bound to the returned snapshot: a document instance it returned is saved on the
version that instance was read at, so a later read (a list refresh, a count) never moves an open editor's base, and a save
that conflicted keeps the instance on that version (saving it again conflicts again). Other instances (copies, form models)
and `DeleteAsync` use the version last returned for the id; reads that return no document (counts, item status, a live
query's probes) never move it. After a write of the id conflicted, copies and deletes have no base until a read returns the
id again (they conflict again), so a delete never falls back to a version no read showed. Each write is stamped after the
clock observed the timestamp of the state it replaces (protocol section 2.3), and a successful write reports the stored
document's `UpdatedAt`. Editors that work on copies save conditionally: `IBsyncCollection.SaveAsync(document,
expected)` takes the `UpdatedAt` of the revision the edit was made on and returns `Conflict` when the document changed since,
on every host (the local replica checks it atomically with its commit through `WriteAsync(document, expected)`; the server
collection compares the stored document and bases the write on its version). `BsyncWriteResult.UpdatedAt` carries the
written revision, so one editor's saves chain. A live query judges a
change against published results only: a change that arrives while a run is in flight waits for that run to publish, so
a deletion or a row leaving the filter is never dropped against results that do not show it yet. Builders, live queries and components (D2, D3, D5, D6) are tracked in [implementation plan](implementation-plan.md). **Status:** Accepted; every
profile has a tested sample.

### ADR-030: Execution stop diagnostics and bounded verification

Workflows, read-model rebuilds, transfers and `SyncForAsync` share one monotonic `TimeProvider` deadline including lease
acquisition and joined callbacks; `SyncForAsync` waits (one second, doubling up to 30) after a run that only deferred
work (conflicts that used up a document's conflict budget do not count as progress), and returns when the next try would come after the deadline; its result adds up
the work of every run but reports the last run's deferrals, so a call whose last run drained the queue is complete; after a late callback they return the last observed state instead of reading again;
a zero budget does no I/O; caller cancellation throws. `bsync.execution.stops` counts one stop per invocation with fixed
`bsync.operation` and `bsync.reason` tags (precedence: caller, lease loss, budget); it is not a business-outcome counter.
Verification reads at most the declared size plus one byte. Deadlines are cooperative. **Status:** Accepted.

### ADR-031: Goal-wait deadlines and observation ownership

Each `SyncAsync(goal, budget)` wait owns one deadline that also covers account resolution and opening. The shared loop
only signals; each wait does its own reads and callbacks, so one wait's expiry or exception never affects replication.
On expiry the result is the last observation with `Reached = false`; `HasObservation = false` means `Pending = 0` is
unknown. Shutdown joins goal observations; a callback that blocks on its own session's shutdown deadlocks. A follower's
waits ask the lease holder with a token per wait (`SyncRequested`); the holder names the tokens it received before a run
in `Synced` once a run's pull reads everything, which proves catching up as the follower's own run would. A session runs
the pull and the push of each run separately, so `CaughtUp` is proved by the pull even while uploads remain (held back by
`ReadyToPush`, deferred, or beyond one batch). A revision counts as accepted only when the server accepted it or a later
revision: the engine stores the newest accepted local revision with the record (`BsyncRecord.ConfirmedRevision`, set when an
upload settles as accepted), so neither reverting an edit (of an unsent create or of a confirmed document) nor a conflict
settled with the server's state is an acceptance. A coordinator wait refuses names
that are not coordinated, and a goal no collection evaluates is not reached. Followers also
evaluate again on every `Changed` message and follower tick. Retry and backoff delays (Retry-After, the coordinator's
shared backoff, storage checks, the lease hand-off window, the page stream) use monotonic timestamps, never the wall
clock. **Status:** Accepted.

### ADR-032: Lease admission and joined hint-listener lifetimes

A session checks cancellation around lease acquisition; a late lease is kept and disposed at shutdown, a lost one means
follower behaviour. Hint listeners ignore items after cancellation. A coordinator switching accounts chains the new hint
listener behind the old one, and shutdown joins the chain. Callbacks that ignore cancellation can delay shutdown.
**Status:** Accepted.

### ADR-033: Lease loss between session runs

The session observes an admitted lease's `Lost` token; loss triggers a sync through the normal trigger (reacquire or
become follower) and records `session_ownership`. Pause and server `Retry-After` still win; normal disposal is not
counted as loss. **Status:** Accepted.

### ADR-034: Nested execution stop causes

A private registry maps Bsync deadline tokens and library aliases to their observation scope, so nested invocations
report the parent's real cause (`budget_expired`, `lease_lost`) rather than `caller_canceled`. Diagnostics only;
application-created linked tokens stay caller-relative; do not sum parent and child counts. **Status:** Accepted.

### ADR-037: Maintained native background recipes

Keep the NativeBackground runtime and Android/Apple hosts as versioned recipes, not a second scheduler and not platform
dependencies in the portable package. Consumers own OS registration, signing, credentials and key accessibility.
Foreground recovery is mandatory; late OS callbacks pass the same deletion and ownership checks; no delivery deadline is
promised. Platform builds, device runs and a `Bit.Bsync.Maui` package (E4, E6, R7) are tracked in
[implementation plan](implementation-plan.md). **Status:** Superseded for the runtime by ADR-048; the hosts stay samples.

### ADR-048: `Bit.Bsync.Maui`, a platform package outside the portable graph

The background runtime, the WorkManager and `BGTaskScheduler` schedulers, background URLSession downloads with their
durable inbox, and a secure-storage key provider become the `Bit.Bsync.Maui` package (E4). It targets `net10.0` (the
platform-neutral parts, tested with the core suite) and, with `-p:BsyncMauiPlatforms=true` on a host with the workloads,
`net10.0-android`, `net10.0-ios` and `net10.0-maccatalyst`; the portable solution and CI never need mobile workloads, and
the package is packed by the manually dispatched native workflow rather than the portable release pipeline. It takes
secure-storage accessors as delegates instead of depending on MAUI Essentials, so non-MAUI native hosts can pass their
own Keychain or Keystore access. Long Android transfers run as WorkManager long-running work in a `dataSync`
foreground service rather than a hand-written service, so retries, constraints and uniqueness stay WorkManager's. A
locked device is a deferral everywhere: the key provider reports unavailable, the runtime returns `KeyUnavailable`, and
the schedulers retry. The inbox's drain hashes and imports a download outside the inbox's metadata lock (a drain lock of
its own keeps other drains and `ForgetAsync` waiting), because the iOS download callback must move its temporary file
within seconds and waits for that lock; a download larger than the account's cache can hold is recorded as `too-large`
and retried once the cache can hold it, and a cache full of protected content defers one download without stopping the
others. Support tier: Build-only until device runs (E6, R7). **Status:** Accepted (E4).

---

## Compatibility and release

### ADR-011: Wire, store and domain compatibility

Three independent versions: protocol, store schema per provider, and domain schema. `Bsync-Protocol` and `Bsync-Schema`
headers on every request; unsupported combinations get `upgrade-required` before anything is read or written. Canonical
JSON (64-bit numbers as strings, canonical HLC, ordinal ids, `null` distinct from absent) enforced by strict converters
and fixtures; source-generated serialization for trim/AOT. Pending operations are never rewritten after they may have
been sent. Unknown document fields survive only with `[JsonExtensionData]`; client migrations (C5) and cross-version
fixtures (R3) are tracked in [implementation plan](implementation-plan.md). **Status:** Accepted; see
[Compatibility policy](#compatibility-policy).

### ADR-012: Packaging, support tiers, target framework

`net10.0` only. Packages split at real dependency boundaries and, since 0.6.0, at feature boundaries of the core (ADR-051);
single-SDK integrations (S3, MAUI) are
sample recipes. Native database binaries never enter the WebAssembly graph and server code never enters the client
bundle. Support tiers: *Verified* (executed tests with recorded versions), *Build-only*, *Planned*; nothing is called
supported without Verified evidence. Publishing is a separate, explicitly authorized action. API reduction (D1) and
performance budgets (R8) are tracked in [implementation plan](implementation-plan.md). **Status:** Accepted.

### ADR-019: Release provenance and audited package consumers

Releases build from a clean checkout at a protected `v-<version>-bsync` tag with a dated changelog heading. Tooling verifies
nuspec metadata, records checksums, toolchain, API baseline hashes and Source Link maps, and `Bsync.PackageVerifier`
checks PDB/DLL pairing and sources. NuGet audit findings are errors. A green candidate is not permission to publish, and
published versions are never reused with different bytes. The 0.2.0 packages name an earlier commit, so their
provenance is unresolved; green CI and tagged qualification (R1, R2) are tracked in
[implementation plan](implementation-plan.md). **Status:** Accepted.

### ADR-052: Pre-1.0 review decisions kept as they are

The December 2026 review proposed six changes that were weighed and not made. They are recorded here so they are not
reopened without new evidence:

- **No removals for a content-dependent `CanRead`, with or without read membership.** An authority does not know whether
  a caller `CanRead` refuses holds a document (membership says who may read, not who pulled while `CanRead` allowed it),
  so a removal for every refused document changed since a checkpoint would list ids, and the timing of their changes,
  the caller may not see. `CanRead` must not depend on content that changes; express such a rule as read membership or
  sync rules, which do produce removals (protocol section 3.2, ADR-015, ADR-049).
- **No fence on `IBsyncExecutionLease`.** The interface only says when an owner must stop (`Lost`): its network work is
  replay-safe (immutable operations, base versions), so a stale owner cannot apply a change twice. Local persistence
  that must be fenced uses the built-in `BsyncExecutionLease.Fence` with `IBsyncOrchestrationStore.TryWriteAsync`, as
  the attachment, read-model and workflow runners do; a custom lease that needs fenced writes exposes its own.
- **No `supersedes` field for group membership changes.** A replaced member operation that may already have applied
  carries a base version that no longer matches, so its replacement conflicts instead of applying twice (protocol
  section 4.1), and a conflict against the replica's own write (a timestamp its own engine instance issued, or for a
  shared node the timestamp and the content) is recognized as an acknowledgement (section 5).
- **No `[Experimental]` markings.** Every package is pre-release and the API baselines (Public API baselines, below)
  already make every public change visible; per-member markings would add noise without protecting anyone.
- **Server types stay in the core package.** The in-memory authority and the server contracts are used by tests,
  samples and single-process apps on every platform; the database authorities and ASP.NET Core endpoints are already
  separate packages (ADR-012, ADR-051).
- **Arrays in public records stay arrays.** They map one to one onto the wire shapes and the source-generated JSON
  contexts; replacing them would break every caller for no change in behaviour. Treat them as read-only.

**Status:** Accepted.

---
## Invariants

Tests name the invariants they check in their display names (`dotnet test --filter "DisplayName~I04"`). Durable
providers must pass the public conformance suites in `Bit.Bsync.Testing` (`BsyncLocalStoreConformance`,
`BsyncLocalStoreIndexConformance`, `BsyncAuthorityConformance`) before claiming an invariant. Status: **Enforced** (tested; the
qualifier says where), **Partial** (gap stated), **Open**.

| ID | Invariant | Status | Key evidence or limitation |
|---|---|---|---|
| I01 | A local write and its pending intent survive supported crashes together. | Enforced (SQLite process kill, IndexedDB reload) | `ProcessKillTests`. Power loss untested; in-memory store not durable. |
| I02 | Acknowledging operation N never clears or overwrites a later edit. | Enforced (reference) | Local revision checks, also across tabs. |
| I03 | Page and checkpoint commit together; never advance past unrepresented data. | Enforced (reference) | `CrashDuringPageApplyIsAtomic`. |
| I04 | Retries reuse id and payload; duplicates replay; a reused id with other content fails. | Enforced (reference) | Receipts with fingerprints over the canonical JSON of the document as received (protocol §4.2), so a server-side type or serializer change does not turn a resend into `operation-id-reused`, and a resend carries the first attempt's payload. A replay after receipt purge becomes a conflict; the replica takes one with its own write (timestamp and content) as the acceptance, but once another write followed its policy runs, told that the change may already be applied (a counter is then not merged but kept), so receipts must outlive offline periods (C10). |
| I05 | Base-version compare and write are one atomic server operation. | Enforced (reference, PostgreSQL) | Feed row locked for the push. |
| I06 | A cursor covers a committed, gap-free prefix in an explicit epoch. | Enforced (reference, PostgreSQL) | `DelayedCommitIsNeverSkipped`; conformance "a feed first written after a new epoch starts above the version floor" (A2). |
| I07 | Isolation across tenant, principal, collection, filter, replica. | Enforced (reference) | Scope from principal, fingerprint in checkpoints. Fail-closed default open (A1). |
| I08 | Work is bounded; exhaustion reports resumable remaining work. | Partial | Custom query order reads the whole collection (P11); no pull byte budget (P2). |
| I09 | No regression of versions or cursors; bad outcomes never mark data clean. | Enforced (reference) | `CorrelateOutcomes`, `ValidatePullPage`, invalid fixtures. |
| I10 | Tombstones propagate; revocation removes projections without global deletion; purge is distinguishable. | Enforced (reference) | Reset reasons, removals, `base-expired`, and `outcome-unknown` for a create sent before a purge passed it (ADR-013). Local work and conflicts are never purged. |
| I11 | Deterministic conflicts, no repeated side effects, forks preserved. | Enforced (reference) | No re-run on replay; durable kept conflicts. |
| I12 | Bounded, validated HLC; origin time separate from version and cursor. | Enforced (reference) | Strict parser, high-water seeding, skew bound. |
| I13 | Repair after notification loss. | Enforced (reference, browser) | `LostHintsStillConverge` drops every hint. |
| I14 | Recovery and reset preserve pending edits. | Enforced (reference, SQLite) | `RandomSchedulesWithRestoresConverge`; SQLite rebuild. |
| I15 | No partial logical writes on cancellation; post-commit cancellation is an unknown outcome. | Partial | Cooperative only; ignored cancellation delays shutdown. |
| I16 | Truthful confirmation levels. | Partial | No server "current up to" watermark exposed. |
| I17 | Schema compatibility; old clients cannot erase unknown fields. | Yes | With a schema history (`BsyncEndpointOptions.Migrations`, C5) the server keeps the stored members an older client does not send; otherwise with `[JsonExtensionData]`. Store schemas migrate forward; newer refused. |
| I18 | Equal authorization and business rules on every host. | Enforced (reference) | All hosts call the same authority (`HostEquivalence`). |
| I19 | Rejected or conflicting records do not block independent work. | Enforced (reference, PostgreSQL) | Parking, conflict budget, groups. Deterministic server exceptions reject their operation (A3). |
| I20 | Eventual convergence under stated assumptions after quiescence. | Partial | 60 seeded schedules, four policies, restores, groups; assumptions below. |
| I21 | Readiness requires available, verified required content. | Partial | External deletion can race an already-open stream. |
| I22 | An incomplete candidate never replaces a complete active package. | Enforced | One conditional pointer transaction. |
| I23 | Eviction preserves pending-work, package, reader and transfer pins. | Enforced (managed participants) | Custom and legacy owners stay pinned. |
| I24 | An account switch cannot reuse another account's transport or identity. | Partial | Builder: every request re-resolves the signed-in account and is refused with `account-switched` (the stale session closes) when it changed, outside the sync-rule layer so no subscription is refused and nothing evicted, while a resolver that throws fails the request as transient (`AccountSwitchTests`), names its account in `HttpRequestMessage.Options`, and `UseHttp(server, (sp, account) => client)` binds the client to it; coordinator pending counts refuse another account's replica. A credential change between the check and the send still needs the host to bind credentials to the request's account or suspend first. |
| I25 | Local persistence, transport acceptance and business execution are distinct. | Partial | Generic command ledger open (C7). |
| I26 | Lease loss cancels work; stale owners cannot commit progress. | Enforced | Fences in the storage transaction; remote effects need idempotency. |
| I27 | Unknown newer orchestration schemas are refused without destructive fallback. | Partial | Full migration and browser newer-schema qualification open. |
| I28 | Background scheduling claims match demonstrated host capabilities. | Open | Upheld by making no native background claim; device runs open (E6, R7). |
| I29 | A read model never advertises rows or a boundary it has not fully applied. | Enforced (given a host snapshot) | Atomic batches and fenced activation. |

**Assumptions behind I20.** The randomized suite covers the in-memory authority and store, one collection without
scopes, policy-based whole-document resolution, server restores and a finite schedule followed by reliable connectivity
(SQLite in one seeded run). It assumes one available authority, no schema change, unbounded receipt retention,
terminating conflict handlers and, with `Defer`, that every kept conflict is eventually decided. Revocation, filter
changes, receipt expiry and tombstone purge have targeted tests only; clocks beyond the skew bound are not covered.
Passing a finite suite is evidence, not proof.

---

## Compatibility policy

### Versioning

- **Before 1.0:** a *minor* release (`0.x` → `0.(x+1)`) may break the public API, behaviour, store schemas or optional
  wire features; every break is recorded with a migration path in the [CHANGELOG](history.md). A *patch* release
  never breaks: fixes, additive API and documentation only, no store schema change, and no wire change that an older
  peer of the same minor version cannot ignore.
- **From 1.0:** semantic versioning; public API compatibility checked in CI; protocol, store schema and domain schema
  versioned independently (ADR-011); a documented client/server compatibility window.
- Behavioural changes count as breaking even when signatures do not change. A published version is immutable.

### Wire protocol

- `Bsync-Protocol` and `Bsync-Schema` headers on every request; unsupported combinations get `upgrade-required` and
  nothing is applied.
- New capabilities are additive and negotiated through `features` (for example `groups`, `removals`, `server-time`,
  `retention`, `limits`, `pull-batch`, `hints-multiplex`). Receivers ignore unknown members. New clients fall back with
  old servers; old clients receive only what they understand (for example `reset-required` instead of `removals`). Only
  explicit refusals (such as 501 at multipart initiation) trigger a fallback, never authentication failures.
- Every wire change gets a feature flag, fixtures, an update to the [protocol](../protocol.md) and old/new peer tests (R3).

### Local and server storage schemas

- Each store versions its schema (SQLite: a `bs_meta` row, which the SQLite store mirrors in the `user_version` of the
  file it owns, again on open when a file comes back with another value, and the Bsqlite store never writes, since the app
  shares its database; recovery reads the row and falls back to the mirror only when the metadata is damaged; IndexedDB
  version, server `meta` tables). Upgrades migrate
  forward in place under a lock, keeping records, pending operations, groups, conflicts and rejections. Newer schemas are
  refused and left untouched; there is no automatic downgrade. Server upgrades that rewrite tables run without a command
  timeout (the first start waits for them: plan downtime for large tables); SQL Server rewrites each table in a
  transaction of its own, so an interrupted upgrade resumes with the tables still left.
- Upgrade every process that opens a database together (all server instances; all processes and tabs of a replica; old
  tabs are closed as `outdated`).
- Orchestration records and encrypted formats carry their own versions, independent of the document schema; unknown
  versions are retained and refused (I27). Feature barriers require closing older processes under exclusive account
  ownership first, because a version check cannot revoke an already-open connection. New formats are opt-in, and
  rollback preserves new metadata and bytes.

### Domain schema

- Declare `[JsonExtensionData]` so older writers keep unknown fields; upgrade on read with `IJsonOnDeserialized` and
  `BsyncDocumentUpgrade.TryTake`.
- Rolling upgrade: the server accepts both schema ids for a window; afterwards old clients stop with `upgrade-required`
  and keep their work. Drain queues before changing a document's shape. Sent operations are never rewritten.

### Public API baselines

1. Baselines live in `src/Utilities/Bsync/Tests/api/*.txt` and are checked by `PublicApiTests`; any public surface change fails it.
   Signatures include nullable reference annotations (`string?`) and the attributes that are part of the contract
   (`Obsolete`, `Experimental`, `RequiresUnreferencedCode`, `RequiresDynamicCode`, `EditorBrowsable`, `Flags`,
   `AttributeUsage`, ...), so changing one of those fails it too.
2. Every package enables NuGet package validation (`EnablePackageValidation` in `Directory.Build.targets`): a pack checks
   that the package's target frameworks expose compatible APIs. No version has shipped yet, so there is no baseline
   version; set `PackageValidationBaselineVersion` to the first shipped version once there is one.
3. After review, regenerate on purpose with
   `BSYNC_UPDATE_API=1 dotnet test src/Utilities/Bsync/Tests/Bit.Bsync.Tests --filter PublicApiTests` and review the diff.
4. Record every non-additive change with a migration path in the [CHANGELOG](history.md).

### Release rules

- Each user-visible change adds a line under *Unreleased* in `CHANGELOG.md` in the same change.
- A release sets `VersionPrefix` in `src/Directory.Build.props`, adds `## <version> - YYYY-MM-DD`, and packs from a clean
  tree at the protected `v-<version>-bsync` tag with green qualification runs and package consumers (ADR-019).
- Publishing to NuGet is a separate, explicitly authorized step; nightly builds produce preview packages as artifacts only.
- New decisions get a new `ADR-NNN` subsection here; superseded ones are marked, never deleted.
