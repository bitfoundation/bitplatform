# Changelog

User-visible changes per release. Pre-1.0: a minor release may break, a patch release never does
([compatibility policy](architecture.md#compatibility-policy)); every breaking change also has a migration note in
[docs/guide.md#upgrading-between-versions](../guide.md#upgrading-between-versions). Release status: [README](../../README.md#what-this-release-does-not-claim).

## Unreleased (0.6.0)

- **Security: a replicated write could put a row in another scope** (GHSA-qpc2-vhqc-3jcm).
  `BsyncEntityFrameworkWriteHandler` copied the document onto the row after it had checked and assigned the scope, so when
  the document type has a member named like the entity's scope column (and `IgnoredMembers` does not list it), a client
  could create rows in another tenant's scope or move its own there. `AssignScope` is now applied again when a document
  changed the scope, of existing rows too, and a write whose saved row, read again from the database, is in another scope
  than the caller's is `forbidden` and undone. Without `AssignScope`, that includes a new row whose scope nothing sets: set
  it in `AssignScope`, the document or your `DbContext`'s save. A row whose scope comes from another row that has not
  arrived yet is retried (`dependency-missing`); when a query filter hides that other row, its scope is still used instead of
  failing with `server-error`. A constraint no longer tells a caller that another scope has a value.
  [Upgrade note](../guide.md#upgrading-between-versions).
- **Security: an id in another letter case reached another document's row.** On a case-insensitive collation (SQL Server's
  and MySQL's default), a replica that could not write `plan` could create or delete `PLAN`, and the EF Core write handler
  changed or removed the row `plan`. Such an id is now `invalid-document`, as is one that is the key type's default (`0`).
- **Fixed: rows whose scope comes from another row, in the application's own saves.** Moving such a row to another scope
  left the document in the old scope's feed, and adding one by its foreign key alone failed the save.
- **Fixed: the EF Core write handler publishes the values the row was saved with** (the scope column, what the database or
  the application's `DbContext` set) instead of the submitted ones, so the next change does not reset a generated value.
- **Fixed: contexts configured not to track.** With `QueryTrackingBehavior.NoTracking` or `AutoDetectChangesEnabled = false`,
  replicated changes were accepted but not stored by the write handler and the EF Core authority.
- **Replicas encrypted with a key the user unlocks, such as a passkey** (#16054). `BsyncState.Locked` (new) reports a
  replica whose key callback threw `BsyncReplicaKeyUnavailableException` with `locked: true`; before, the session looked
  stopped. `BsyncCoordinator.LockAsync` closes every collection and forgets the key before anything can open again, and
  opening one collection of an account opens the others that were locked and refreshes their live queries. BlazeDb
  (`UseBlazeDb`): `ShareEncryptionKey` gives a new tab the key of one that is unlocked, so the user is
  asked once, and `EncryptionKeyReceived` hands it to the app; `RotateBlazeDbKeyAsync` changes the key in place, and a plain
  database that gets a key is encrypted in place,
  both safe to interrupt; a wrong or missing key is the reason `key` and no longer looks like damage (`error`); and an
  encrypted database is deleted without its key once all the collections it holds are, which a file beside it names
  (`BsyncCoordinator.DeleteReplicasAsync`, `DeleteReplicaAsync` for each, and an account deletion that was already started;
  `BsyncReplicaStorage.DeleteReplicasAsync` for a storage of your own). Attachments:
  `BsyncBrowserAttachments.OpenEncryptedAsync`, `RotateKeyAsync` and `DeleteAsync` keep an account's files encrypted with a
  key derived from the replica's. `Samples/Passkey` and [getting started](../getting-started.md#encrypting-with-a-passkey)
  show the whole.
- **Commit hints between servers for the EF Core authority on PostgreSQL** (#16054). `UsePostgreSqlCommitHints`
  (`Bit.Bsync.Server.PostgreSql`) announces commits to the other server processes with `LISTEN`/`NOTIFY`, beside the poll;
  `IBsyncCommitRelay` takes another message bus, and `BsyncAuthorityCommit.IsRemote` marks a commit
  that must not be sent on. With this authority, `SaveChangesAndPublishAsync` and `BsyncPublishingInterceptor` now
  announce the commits of their own transactions too. The listening connection, here and in the PostgreSQL authority, is probed
  while it is quiet, so one that was dropped without being closed is replaced within seconds, with a warning in the log.
- **Breaking: `Bit.Bsync.Server.SqlServer` needs `Microsoft.Data.SqlClient` 8.0.0** (was 7.1.1): `MultiSubnetFailover`
  defaults to `true` on TCP, waiting for a pooled connection counts toward `Connect Timeout`, and Azure Attestation needs
  its own extension package. `Microsoft.Bcl.Cryptography` 10.0.16 (GHSA-jhxf-6qff-p2jg) replaces the
  `System.Security.Cryptography.Pkcs` minimum, which SQL Client now covers.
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
- **Breaking: the Bsqlite store no longer owns `PRAGMA user_version`.** Its schema version is a row of `bs_meta`
  (database scope, key `schema_version`), so the application's database keeps its own `user_version`: a database whose
  `user_version` the application set is no longer refused (`outdated`), and Bsync never changes it. A database an earlier
  Bsync wrote has the version moved into `bs_meta` the first time it opens, in the schema transaction, and `user_version`
  set back to 0, so the application gets it back clean and an earlier Bsync opening the database fails to recreate its
  tables (nothing changed) instead of misreading a later schema. The SQLite store, which owns its file, writes the row too
  and keeps mirroring the version in `user_version`; both stores read the row first, so a file moves between them as
  before (`BsqliteStoreTests`, `SqliteStoreTests`).
- **Breaking: `BsyncEndpoints.HintKeepAlive` is `BsyncEndpointOptions.HintKeepAlive`.** The keep-alive interval of
  hint, multiplexed hint and page streams was a settable static shared by every endpoint in the process; it is now an
  init-only option per options object (default 15 seconds, must be positive).
- **Breaking: retired types removed.** `BsyncBudgetedBlobEncryption`, `IBsyncEncryptionUsageBudget` and
  `BsyncOrchestrationEncryptionUsageBudget` (obsolete since per-context subkeys, B12) and the obsolete constant
  `BsyncServerSyncCollection.ScanLimit` (unenforced since P15) are gone. Nothing they wrote needs them to be read: the
  wrapper's envelopes are the wrapped provider's, and its ledger records (`encryption-usage/v1/...` in the orchestration
  store) were read only by the ledger itself. An earlier preview of this change still shipped their source files (a merge
  had kept them); they are gone now.
- **Generator: `BSYNC006` asks for an explicit collection name.** A `[BsyncDocument]` class without one takes the class
  name in camel case, so renaming the class silently orphans its replicas, pending writes and server data. The warning
  names the derived collection; pin it with `[BsyncDocument("name")]` (the same name keeps existing data).
- **API baselines record nullability and contract attributes; packages are validated.** `Tests/api/*.txt` now include
  nullable reference annotations, the `abstract`, `virtual`, `override` and `sealed` modifiers of properties and events,
  and attributes such as `Obsolete`, `JsonRequired`, `RequiresUnreferencedCode`/`RequiresDynamicCode`,
  `EditorBrowsable`, `Flags` and `AttributeUsage`, so changing one fails `PublicApiTests`. Every package enables NuGet
  package validation (`EnablePackageValidation`); there is no baseline version until one has shipped.
- **Breaking: Bsync packages depend on each other at an exact version, with all assets.** A package's dependency on
  another Bsync package was NuGet's default for a project reference: a minimum version (`>=`) that left out the other
  package's analyzers and build assets. An app that installed only a storage or server package got no `[BsyncDocument]`
  source generator from `Bit.Bsync` (builds could fail, and merge attributes were silently ignored) and no static web
  assets from `Bit.Bsync.Blazor`; and since several packages read each other's internals, updating one package alone
  restored cleanly and then failed at run time with `MissingMethodException` or `TypeLoadException`. Sibling
  dependencies now pin the exact version (`[0.6.0]`) and keep every asset (`PrivateAssets="none"`,
  `Directory.Build.targets`), so a mismatch fails at restore: update every Bsync package together.
- **Fixed: the status could say "nothing pending" right after a save.** The replication loop counted the pending changes,
  then set `BsyncSession.Status`; a write saved in between was reported as pending and then hidden by the older count until
  the loop's next update. Every count of the replica (the loop's, a local write's, a goal wait's) is now numbered when it
  starts, and one that started earlier never replaces a later one's result; a write whose caller cancels after the commit
  is counted too.
- **Fixed: `BsyncSession.Status` and `BsyncCoordinator.Status` could show counts or a state that were not true.** A replica
  opened with replication off (`StartReplication = false`, `OpenAccountAsync`) said "Starting, 0 pending" whatever it held;
  it is now counted while it opens and reported as `Paused`. A store that cannot be read (IndexedDB upgraded by another tab)
  keeps the last known counts instead of 0. A stopped session no longer reports the closed replica's conflicts and
  rejections, nor a late count of the previous account. `SyncAsync` returns after its run's status is published, and a
  follower counts again when the lease holder announces a change, so a reached `BsyncGoal.Complete` agrees with
  `Status.Pending`. A parent collection synced for its child keeps the state its own loop reported, and the coordinator
  no longer replaces a session's status with one it read earlier.
- **Fixed: browser attachments in WebKit.** A chunked file of 1 MiB or more read back short (`EndOfStreamException`)
  in Safari/WebKit: WebKit frees the data of a Blob read from IndexedDB, and of an object stored from the Blob of its
  partial pieces, once another Blob sharing that data is garbage-collected. The browser blob store now keeps one Blob
  handle per stored object for as long as the page reads it (the Blob it stored, after a verified commit) and drops it
  when the object is removed or the store cleared; the handles hold no bytes in memory. The browser chunk
  qualification counts only unbounded cursors over the payload store as inventory scans, so the bounded cursor that
  completes a chunk from its partial pieces no longer fails it.
- **Fixed: a deleted document came back after its tombstone was purged.** When an edit based on a purged document was
  answered `base-expired` while a later local edit of it existed, the replica forgot the base but did not park the record,
  so the later edit went out as a new document and recreated what someone else had deleted. The record is now parked
  whatever was edited since; recreating it stays an explicit choice (a new write or `RetryRejectedAsync`).
- **Fixed: a resend across a document type change was parked as a replica bug.** An operation whose response was lost
  and that the authority serialized differently on its resend (a type with a new member deployed in between, the C5
  projection, or an upgraded pending payload) was answered `operation-id-reused` and parked. The replica now sends the
  same change (payload, base, revision and group) again under a new operation id in the same run: if the first attempt
  was applied it is a conflict with the replica's own write, taken as its acknowledgement, never a second write
  (protocol section 5). The answer is not counted in `BsyncResult.Rejected`, does not park its dependency group and does
  not leave the record without a pending operation, so a counter edited after the lost response counts the edit once.
  Since then the authorities fingerprint a request as they received it (below) and a pending payload is never upgraded,
  so a server-side change no longer causes the answer: it is left to a replica whose own document type changed while the
  operation was pending, or to an in-process authority whose type changed.
- **Fixed: a repeated conflict replaced an undecided one.** With the default server view, an edit of a record that keeps
  a conflict is pushed; when it conflicted again and was kept too, the first local change was dropped without a
  decision. `BsyncConflict.Earlier` (and `BsyncDocumentConflict.Earlier`) now keeps the undecided local changes of
  earlier conflicts, oldest first; resolving or discarding decides them all. SQLite and Bsqlite stores add
  `conflict_earlier` (schema 6; 0.6.0 ships schema 7, below), BlazeDb adds field 34 (without a version change) and
  IndexedDB records a sealed `conflictEarlier` (document schema 6, below); the local store conformance suite checks the
  round trip. Lazy upgrades (`BsyncOptions.Upgrade`,
  `UpgradeStoredAsync`) upgrade the documents in `Earlier` too. When an edit of a kept conflict's server state conflicts
  again and the policy settles that conflict, the kept conflict's `Server` and `ServerVersion` move to the newer server
  state, so the undecided change is offered against it.
- **Fixed: a conflict with the replica's own write ran the conflict policy.** A resend whose first attempt had been
  applied (its receipt expired, it was answered `operation-id-reused`, or its group changed) conflicts with the state it
  wrote, and the policy merged the write into itself: a `BsyncThreeWayMergeConflictHandler` counter counted the
  increment twice, and `Defer` kept a conflict with no other side. A conflict whose state carries the operation's own
  origin timestamp is now taken as its acceptance (protocol section 5) when that timestamp was issued by one of this
  replica's per-instance clocks: each session's engine stamps with a node of its own (`<incarnation>.<suffix>`: the
  replica's node id, a dot and eight random hex digits; `BsyncHybridLogicalClock.ForInstance`, now public with
  `BsyncHybridLogicalClock.Replica`), whose timestamps each identify one write, so the acknowledgement holds even when
  the server stored adjusted content (a write handler's canonical document, a newer document type that added members).
  The replica id sent to the server is unchanged. A timestamp of a shared or bare node (an explicit engine whose clock
  was made with the constructor, or an incarnation longer than 55 characters, which leaves no room for the suffix) is no
  proof on its own, since two engines writing to one replica could issue the same one for different content: the
  content must match too, compared as JSON (with the metadata of a `BsyncDocumentCloner.Json` cloner, or of the client
  builder's document type), and an engine with another explicit cloner sends the conflict to its policy. Once another
  write followed, the replica cannot tell whether its write was applied: the policy runs, told so by
  `BsyncConflictContext.MayAlreadyBeApplied` (below). Keep receipts longer than replicas stay offline.
- **Fixed: `SyncForAsync` spun while work was held back.** When everything left was deferred (retry-later answers,
  documents `ReadyToPush` holds back until their attachments are uploaded), it pulled and pushed again at once until its
  budget ran out. A run that moves nothing and defers work now waits before the next one (one second, doubling up to 30
  seconds), and the call returns when the next try would come after its budget. Conflicts do not count as progress
  either: a document that conflicted on every attempt used up its conflict budget in each run, and `SyncForAsync` ran
  again at once until its own budget ran out. Its result adds up the work of every run but reports the last run's
  `Deferred`: it added up deferrals that a later run had uploaded, so a call whose last run drained the queue looked
  incomplete.
- **Added: conditional saves for editors that keep a copy open.** `BsyncEngine.WriteAsync(document, expected)` and
  `BsyncEngine.ResolveConflictAsync(id, resolved, expectedServer)` take the origin timestamp (`UpdatedAt`) of the
  revision the user saw, or of the conflict's server side, check it atomically with the write and throw the new
  `BsyncStaleWriteException` when a pull, a decision, a revert or another save replaced it, instead of overwriting it.
  The server's acceptance of the replica's own edit keeps its timestamp, so an editor chains its saves on
  `BsyncLocalWriteReceipt.UpdatedAt` while they upload. `BsyncHlcTimestamp.MinValue` means "no live document": it
  creates a document only if none is stored for its id, it was deleted, or the replica hides it after a reset (exactly
  when `GetAsync` returns `null`), and any other value matches only a live document, so a save on a document deleted
  since it was read is refused. The exception's `Expected` is then `null` (`BsyncStaleWriteException.Expected` is
  nullable; an earlier preview of this release reported `MinValue`, also from `ResolveConflictAsync`). Breaking against
  earlier previews: they counted a tombstone or a hidden record as stored, so a create-only save over a deleted document
  conflicted every time, and a save expecting the tombstone's timestamp was accepted. The overloads without a timestamp
  keep last-writer-wins on the replica. `IBsyncCollection.SaveAsync(document, expected)` saves conditionally on every
  host and answers `BsyncConfirmation.Conflict` instead of throwing: a local replica checks with the engine's conditional
  write, and `BsyncServerSyncCollection` compares the stored document's `UpdatedAt` and bases the write on its version, so
  the authority refuses a change committed in between too. The new `BsyncWriteResult.UpdatedAt` (the timestamp the
  written revision got) chains one editor's saves; a custom `IBsyncCollection` inherits a default that throws
  `NotSupportedException`. Conflict screens get the same check through the new
  `IBsyncCollection.ResolveConflictAsync(id, resolved, expectedServer)` (both collections implement it; a custom one
  inherits a default that throws `NotSupportedException`), which answers `Conflict` and writes nothing once a newer
  server state arrived. `BsyncIssueItem.ResolveAsync(resolved)` uses it with the new `BsyncIssue.ServerUpdatedAt` (the
  server timestamp the conflict was listed with), so the Blazor issue list never overwrites a server state its user did
  not see, and `ResolveAsync(resolved, expectedServer)` takes the timestamp explicitly. The new
  `BsyncWriteResult.LocalRevision` names the local revision a local replica's write created, for
  `BsyncGoal.Accepted(id, revision)` (it is `null` for a server-connected collection, whose writes are accepted already).
  A save chained on the receipt of an edit that the replica then restamped after a `clock-skew` rejection
  (`RestampSkewedWrites`) conflicts: read the document again. The check relies on the authority giving every changed
  server state a new timestamp, which the reference publishers now guarantee (below).
- **Fixed: a publisher could replace content under an old timestamp.** A read-modify-publish (`IBsyncPublisher`) that
  passed the `UpdatedAt` it read kept that timestamp for the changed content, so a replica could not tell the new state
  from the one it read, and a conditional save made on the old state was accepted over it. The in-memory, PostgreSQL,
  SQL Server and EF Core publishers now stamp a timestamp later than the stored one when the content changed and the
  given `UpdatedAt` is not later, tombstones included; whether the content changed is decided without the timestamp.
  Protocol section 2.3 makes this a MUST for every authority. A supplied `UpdatedAt` further ahead of the authority's
  clock than `MaxClockSkew` counts as none (the publisher stamps a fresh one): kept, it moved the publishers' shared clock
  as far ahead, so every later publisher timestamp was too, and replicas absorbing them were refused with `clock-skew`.
- **Fixed: lazy upgrades and conflicts.** With `BsyncOptions.Upgrade`, the conflict handler got the stored base and
  local edit in their older shape next to an upgraded server state, so a field the upgrade fills looked changed on both
  sides and independent edits became conflicts; all three sides now reach it in the current shape. `GetConflictsAsync`
  and `GetRejectedAsync` returned the stored records unchanged and are now upgraded like `GetAsync`,
  `BsyncConflict.Earlier` included. A pending operation's payload is never rewritten, neither by a lazy upgrade nor by
  `UpgradeStoredAsync`: a resend carries the first attempt's payload (an operation an older app version made is resent
  in its stored shape), and an upgrade applies to operations prepared after it. An `Upgrade` delegate must keep `Id`,
  `UpdatedAt` and `Deleted`.
- **Fixed: a record hidden by leaving a subscription stayed hidden after rejoining it.** A record with local changes
  that was hidden when its subscription was left was not shown again when the subscription was rejoined and a page
  brought the document back at the version the replica already knew.
- **Fixed: importing local work over a newer copy showed an older base.** `ImportLocalChangesAsync` into a store that
  held a newer clean copy of the document dropped that newer server state, so reverting the imported change showed the
  older base. The newer state stays the newest known one; the imported change still goes out on its own base.
- **Fixed: a dependency group could be uploaded in part.** Parking the other members of a failed group was committed
  apart from the conflict decision, so a restart in between could upload them alone; both now commit in one
  transaction. A push response that lacked one member's outcome applied the members that had one and resent the rest as
  a smaller group under new ids, which no receipt recognizes; it now applies nothing of the group, which is resent later
  with its original operations (protocol section 4.1). A document written in a new group while its change in an earlier
  group is unconfirmed merges the two groups, imported local work is imported per group, whole or not at all, and an
  edit made while `ReadyToPush` decides is checked again before it is sent.
- **Fixed: a resend after a lost answer could apply a change twice.** A resend that meets a conflict that is not its own
  write may have been applied before other writes followed, and the policy merged the change in again (a
  `BsyncThreeWayMergeConflictHandler` counter counted its increment twice). The handler now gets
  `BsyncConflictContext.MayAlreadyBeApplied`: the three-way merge leaves a counter changed on both sides to its
  fallback (by default the conflict is kept for a decision) instead of adding the increment again, and a custom handler
  whose change is not idempotent should do the same. Whether a change was sent is persisted with the record (the new
  `BsyncRecord.SentGeneration`, written in the same commit as the operation, before the request leaves), so the mark
  survives restarts and the replacement of a pending operation (a regrouped or released group) until the change
  settles; an operation stored by an earlier version counts as sent. A new operation that does not leave (its group
  became incomplete while it was prepared, or a member was parked) is taken back with the record's earlier sent mark, in
  a commit the caller's cancellation no longer interrupts (a cancellation between the two commits left changes that
  never left marked as sent), and
  a first attempt that was rejected (by the server, or locally as too large even on its own) clears the mark: neither
  was applied, so neither is later flagged `MayAlreadyBeApplied`, parked as `outcome-unknown` or made to wait for a
  pull.
- **Fixed: a create whose answer was lost could bring a deleted document back.** Once the server's retention purged the
  create's receipt and, after another replica deleted the document, its tombstone, resending the create made the
  document again. The replica now parks such a create with the new replica-only rejection `outcome-unknown`
  (`BsyncPushErrorCodes.OutcomeUnknown`) after a reset other than `epoch` since its first attempt, or when it pulled a
  deletion of the document meanwhile at a version at or below the last pull's retention horizon (protocol section 5). A
  live state pulled meanwhile does not park it: the document exists, and the resend meets a conflict. An `epoch` reset
  carries only the sent marks of the generation it ended, so a create sent before an earlier reset of another kind, or
  already parked, stays parked. `RetryRejectedAsync` creates it again deliberately and `RevertAsync` discards it; a later
  local edit or deletion is stored but keeps the record parked (still listed as rejected, its `Rejection.Revision` the
  new local revision), since an edit is no decision to create the document again. Breaking against earlier previews: an
  edit released the parking (the record became `Pending`), and an edit made before an epoch restore was carried as an
  ordinary sent change and resent, which could bring back a document deleted and purged since.
  `PushAsync` pulls once first when it would resend such a create, so its result can include `Pulled` and
  `ResetPerformed`.
- **Fixed: `BsyncGoal.Accepted` was reached without the server accepting.** Reverting a write the server never confirmed
  (an unsent create, an edit of a confirmed document) or a conflict settled with the server's state counted as
  acceptance. The new `BsyncRecord.ConfirmedRevision`, the newest local revision the server accepted (set when an upload
  settles as accepted), is now the only evidence: the goal is reached when the server accepted that revision or a later
  one. A record stored before the upgrade has none until its next accepted upload.
- **Changed: SQLite and Bsqlite stores move to schema 7, IndexedDB to document schema 6.** Schema 7 adds
  `sent_generation` and `confirmed_revision` to `bs_records` in place (older binaries then refuse the file); BlazeDb
  adds fields 35 and 36 without a version change. IndexedDB records `sentGeneration` and `confirmedRevision` (and
  `conflictEarlier`, above) as plain record fields in document schema 6, upgraded in place from 3, 4 or 5: no data is
  rewritten, but the version change closes tabs of an older application (`outdated`), which would drop the three fields
  when they write a record (I17). An earlier preview of this release added them without a version change. A custom
  `IBsyncLocalStore` must persist
  `SentGeneration` and `ConfirmedRevision` ([extending](../extending.md)); the local store conformance suite checks the
  round trip.
- **Fixed: SQLite and Bsqlite `GetPendingAsync(int.MaxValue)` threw `OutOfMemoryException`,** which broke
  `ExportLocalChangesAsync` and the re-stamping of writes rejected with `clock-skew`. The SQLite store's
  `QueryIndexAsync` did the same with `limit = int.MaxValue`, which `BsyncLocalSyncCollection` passes.
- **Fixed: a live query kept a row it should have dropped.** A deletion, or a change that took a row out of the query's
  filter, that arrived while the query's first run, a refresh or a re-run was in flight was judged against results that
  did not show the row yet and was lost; such a change now waits for the run in flight to publish.
- **Fixed: `BsyncServerSyncCollection` moved an open editor's base.** A write's base was the version last read for the
  id, so a count or a list refresh after an editor opened a document made saving it overwrite a newer server state
  instead of conflicting. A write's base is now bound to the instance the collection returned (the version it was read
  at); other instances use the version last returned for the id. Item-status reads and live-query probes no longer move
  that version for copies or for `DeleteAsync`. Breaking: an instance whose save conflicted stays bound to the version
  it was read at, so saving it again conflicts again, also after the collection read the document again (an earlier
  preview unbound it, and in 0.5.0 a retry after any read overwrote the newer state); apply the edit to the instance read
  again, or save with `SaveAsync(document, expected)`. After a write of an id conflicted, copies and `DeleteAsync` have
  no base for it until a read returns it again, so a repeated delete conflicts again instead of deleting a version no
  read showed (it fell back to the version it read itself). Each write is stamped after the server's clock observed the
  timestamp of the state it replaces (protocol section 2.3), so a server edit never carries an earlier timestamp than
  that state (last-writer-wins preferred the older edit), and a successful write reports the stored document's
  `UpdatedAt` (a write handler's canonical document), so saves chain on what the authority stored.
- **Fixed: goal waits and coordinated collections.** A `CaughtUp` (or background) wait now completes after a full pull
  even while uploads are held back (`ReadyToPush`) or deferred, and a lease holder answers followers' waits with
  `Synced` by the same rule, also when the push after that pull fails (offline, unauthorized, refused).
  `BsyncCoordinator.SyncAsync` throws `ArgumentException` for a name that is not coordinated, and a goal that no
  collection evaluates is not reached (`HasObservation` is false). It sends each collection only the revisions that name
  it (`BsyncDocumentRevision.Collection`, set by the new `BsyncGoal.Accepted(collection, id, revision)`): in a wait over
  several collections a revision without a collection, or naming one outside the wait, throws `ArgumentException`, and a
  session refuses a revision of another collection (its own registered name is accepted also when it is not
  coordinated); before, one collection's revision could be reached by another collection's document of the same id. A
  coordinated wait does not ask a collection that none of its revisions names, so that collection's replica need not
  be open. `BsyncGoal.Documents` is now reached for an accepted write that took away the
  caller's read access (A4). `DependsOn` ordering is best
  effort: a parent change that cannot upload now (held back by `ReadyToPush`, deferred) does not hold its children, so a
  server that needs the parent answers the child `BsyncWriteDecision.RetryLater(BsyncPushErrorCodes.DependencyMissing)`
  rather than rejecting it.
- **Changed: a session's run traces its pull and push separately.** Sessions pull and then push as two engine
  operations, so a run emits `bsync.pull` and `bsync.push` spans and `bsync.run.duration` measurements (`bsync.operation`
  `pull` and `push`) instead of one `bsync.sync` span; a direct `BsyncEngine.SyncAsync` is unchanged.
- **Fixed: the in-memory client storage refused some account names.** `UseInMemory()` now opens replicas for any account
  text (a 64-character storage key, an e-mail address).
- **Fixed: a resend after a server deploy was answered `operation-id-reused`.** Receipts fingerprinted the authority's
  own serialization of the operation, so a resend after a change of the server's document type, serializer or schema
  projection (C5), or of the in-memory server's `Fingerprint` output, no longer matched its receipt: it was answered
  `operation-id-reused`, and the write could be reissued and counted twice. Every authority now fingerprints the
  canonical JSON of the document as the request carried it (protocol section 4.2), so the resend replays its receipt.
  New receipts store `2:` followed by 62 lower-case hex digits; receipts stored before still compare until they expire.
  With `BsyncDocumentCloner.Json` or `BsyncDocumentCloner.JsonFingerprint` configured, the in-memory server's receipts no
  longer depend on its `Fingerprint` option's text. Custom endpoints and authorities get the same receipts through the
  new public `BsyncOperationFingerprint` (`Compute`, and `WithReceivedDocuments`, which keeps each document's JSON as
  received in the new `BsyncPushOperation<T>.ReceivedDocument`).
- **Fixed: the canonical request JSON could refuse what the serializer accepts.** Push parsing and canonicalization
  follow the serializer's options (its `MaxDepth`, comments and trailing commas) on the single push route, in push
  batches and for in-process pushes, so a request the serializer reads is not refused for its canonical form. The depth
  is capped at 1000 levels (2 more in a batch), the deepest document the server can store and serve, and the canonical
  form is written without recursion: with a high `MaxDepth` one deeply nested push could crash the server process
  (stack overflow), and `MaxDepth = int.MaxValue` failed at startup. A deeper request is `400 invalid-request`. A member
  name with a lone surrogate is canonicalized as written instead of failing, and raw JSON content with a lone surrogate,
  which the reference authorities cannot store, rejects its operation with `invalid` instead of failing the request.
  Canonicalization runs after the operation-count check and allocates less.
- **Fixed: a checkpoint issued for an empty feed never expired.** It now gets `expired` once a tombstone purge passes it,
  like any other checkpoint; before, a replica that pulled an empty feed kept documents that were deleted and purged
  elsewhere since. A revocation after such a checkpoint is now a removal too: the replica may hold documents it wrote
  after that pull, and kept them after losing access.
- **Fixed: a replica that pushed before its first pull missed removals.** A pull from the start claims the replica holds
  nothing, so a document it had pushed and then lost access to before its first snapshot began never reached it as a
  removal, and it kept the copy. `BsyncEngine.PushAsync` now pulls first, once, while the replica never pulled (its
  stored checkpoint is the start) and has pending work, as `SyncAsync` does; its result then includes the pull's counts
  (protocol section 3.2).
- **Fixed: a write handler's own writes survived a failed readers computation.** The EF Core, PostgreSQL and SQL Server
  authorities now roll back what a write handler wrote when computing the readers of its canonical document fails;
  PostgreSQL and SQL Server reject only that operation.
- **Fixed: the EF Core authority failed every write with a retrying execution strategy.** With `EnableRetryOnFailure` on
  its contexts every push and publication was answered `503` (an `ObjectDisposedException` in the log), because the
  authority disposed the context its strategy was created from before running it.
- **Fixed: a transient database error in an EF Core write handler rejected the change.** A deadlock, lock timeout or lost
  connection in the handler's `SaveChangesAsync` arrives wrapped (`DbUpdateException`), and the EF Core, PostgreSQL and
  SQL Server authorities rejected the operation with `server-error`. They now answer a retryable `unavailable`, and the
  replica sends the change again; a constraint violation still rejects the operation. The EF Core authority also
  recognizes SQL Server's transient errors, SQLite's busy and locked errors and PostgreSQL's `statement_timeout`, which
  those providers do not mark.
- **Fixed: more failures of application code are told apart as lasting or passing (A3).** Every hook (`CanWrite`,
  `Validator`, `Readers`, `CanChangeReaders`, sync rules, the write handler) now follows the same rules on every authority.
  Retryable (`unavailable`) instead of `server-error`: a wrapped cancellation (the hook's own time limit), an exhausted
  SqlClient connection pool, and more SQL Server errors (952, 1204, 3960, 8645, 8651, 10936, 413xx). Rejected with
  `server-error` instead of blocking the replica's uploads with a `503` forever: a constraint violated by a plain command
  (ADO.NET, Dapper, `ExecuteSqlAsync`), a regular expression that times out, and PostgreSQL's `55000`.
- **Fixed: a trigger that fails in a write handler blocked the replica's uploads on SQL Server.** It ends the whole
  transaction, so the push failed every time. The SQL Server and EF Core authorities now run the push again without that
  handler call and reject only its operation.
- **Fixed: the EF Core write handler and the application's own writes.** `BsyncEntityFrameworkWriteHandler` accepts a
  context with `EnableRetryOnFailure` on every authority (each push was rejected), and answers `RetryLater` when the
  application changed or deleted the row meanwhile (`DbUpdateConcurrencyException`), instead of rejecting the change. A
  retrying context of the EF Core authority also works in a caller's transaction.
- **Fixed: the EF Core authority under a retrying strategy and at start.** A write takes one context (and connection) unless
  it is retried; a write whose commit answer was lost still reports what it wrote and raises its commit hint; and an
  unreachable database fails the start as itself instead of as `BsyncEntityFrameworkSchemaException`.
- **Fixed: outages hid their cause.** The endpoints log the exception inside an authority's `unavailable` as
  `SyncAuthorityFailed`, the PostgreSQL authority keeps it as the inner exception and also answers a pull on a lost
  connection with `unavailable`, and `bsync.authority.operation_failures` counts an operation once however often its push
  was retried.
- **Fixed: a sync requested after an outage waited for the whole backoff.** `RequestSync`, new edits and a returning network
  were ignored for the rest of the session's backoff (up to `MaxBackoff`) when the server had sent a `Retry-After`. They
  are ignored only until that has passed.
- **Fixed: the in-memory server announced nothing when a hook aborted a push.** The operations it had applied before raise
  `Committed` now.
- **Fixed: a write handler could not publish into its own push's feed.** On PostgreSQL, SQL Server and EF Core a handler
  that published another document of its scope through the authority's publisher in the push's transaction
  (`write.Transaction`) took the same feed versions the push was about to write, so the push failed on the feed's unique
  versions every time and the replica's change never left its queue (the in-memory authority accepted it). The publisher
  now takes its versions from the push's own counter, which writes the feed's sequence once at the end. Publishing a
  document the same push writes is refused with `InvalidOperationException`, which rejects the operation with
  `server-error`, in-memory too: return that document from the handler instead. A handler's canonical document is
  stored as returned, `UpdatedAt` included: keep the submitted one, by which the replica recognizes its own write.
- **Breaking (Testing): conformance drivers declaring `All` must apply a write handler.** The new
  `BsyncAuthorityCapabilities.WriteHandler` (128) marks the case that publishes from a write handler in the push's
  transaction (`ADR-014`), which passes its handler in the new `BsyncAuthorityConformanceOptions.WriteHandler`.
  `All` is now 255, so a driver that declares `All` passes that handler to its authority, or declares the capabilities
  it has instead.
- **Fixed: the SQL Server publisher republished documents with invalid reader ids.** Its check whether anything changed
  compared the readers with null or empty ids included, which are never stored, so every upsert or rebuild of such a
  document wrote a new version with a fresh timestamp (replicas pulled it again, and conditional saves made on it
  conflicted). It ignores them, as PostgreSQL and EF Core do.
- **Fixed: the in-memory authority accepted invalid reader ids.** A null reader id threw in the middle of a write, after
  the feed's sequence had advanced, and an empty one (or an empty principal key) became a principal whose membership
  pulls were served; both are ignored now, as on PostgreSQL, SQL Server and EF Core. `ReplaceScopeAsync` refuses a
  document listed twice with `ArgumentException` and writes nothing, like the others.
- **Fixed: a pull or push batch whose body is not a JSON object was answered `500`.** It is `400 invalid-request`.
- **Changed: messages no longer name a release number.** The `SyncHintsWithoutSubscriptions` warning and the
  documentation of `RequireHintSubscriptions` and `RequireProtocolHeader` said "0.6.0 or later"; the packages ship at
  bitplatform's version, so they speak of clients of this release or later.
- **Changed: with read membership `CanRead` only filters.** An earlier preview of this release sent a member a removal
  (`scope-changed` for replicas without `removals`) whenever a write made `CanRead` refuse it a document. Membership says
  who may read a document, not who pulled it while `CanRead` allowed it, so members `CanRead` refused got a removal on
  every change of documents they never held, which revealed their ids and the timing of their changes. No removal is
  sent for a `CanRead` refusal any more, with or without read membership or sync rules (ADR-052): a document `CanRead`
  starts refusing stays on the replicas that pulled it. A rule on content that changes belongs in `Readers` or sync
  rules, whose revocations are removals (drafts: `Readers = d => d.IsDraft ? [d.Author] : d.Members`). The authority
  conformance suite checks that a member or subscriber `CanRead` refuses learns nothing about a document it never held.
- **Fixed: reverting after a restore brought back lost state.** After an epoch reset, a pending change still carried
  the base it was made on, from the lost history. `RevertAsync` returned to that base when the snapshot brought the
  document at a lower version, and showed it when the restored history did not have the document at all. It now returns
  to the state the snapshot brought, whatever its version, and hides a document the completed snapshot did not contain
  (missing after reset; protocol section 6.1). A hidden record (missing after a reset, removed, or handed away under A4)
  keeps its base version but drops its base and observed copies (`Base` is `null`), so reverting a later edit of it
  cannot show the lost history's or a revoked state: it stays hidden. A `RevertAsync` racing a reset that completes
  before the revert commits also hides a record the restored history lacks.
- **Fixed: the PostgreSQL authority used up its feed ids.** Every push and every publication tried to insert the
  scope's `bs_feeds` row (`ON CONFLICT DO NOTHING`), and PostgreSQL takes the `feed_id` identity value before it finds
  the conflict, so each write consumed one; after 2^31 writes the sequence would have run out and every write failed.
  The row is now inserted only when it is missing.
- **Fixed: the EF Core authority compared collections, scopes, document ids, operation ids and principal keys by the
  database's collation.** On a case-insensitive or space-padding collation (SQL Server's and MySQL's defaults) scope
  `acme` reached tenant `ACME`'s feed, and a new document `README` next to `Readme` failed on the primary key for good.
  The model matches them by their UTF-16BE bytes in binary columns, which compare ordinally everywhere (protocol §2.2):
  `bs_feeds` is unique on `(collection_key, scope_key)`, `bs_documents` is keyed by `(feed_id, id_key)`, `bs_receipts`
  by `(feed_id, operation_key)`, and `bs_document_access.principal_key` holds those bytes (the text moved to
  `principal`) next to `id_key`. `BsyncFeedRow.CollectionKey`, `BsyncFeedRow.ScopeKey`, `BsyncReceiptRow.OperationKey`,
  `BsyncDocumentAccessRow.IdKey` and `BsyncDocumentAccessRow.Principal` are new; on the entities the key properties hold
  the bytes as hexadecimal text. Add a migration after updating; a database an earlier preview created needs the new
  key columns filled before the authority starts ([guide](../guide.md#050--060-unreleased)). The authority conformance
  suite holds every authority to ordinal scopes, document ids and principals.
- **Fixed: attaching held content again could make the server copy it over and over.** Every upload start or finish of
  content the caller's scope already held called `IBsyncBlobStore.TouchAsync`, which `BsyncStagedBlobStore` implements
  by reading the whole object and writing it again, so cheap repeated requests made the server copy large objects. The
  blob routes now touch one object at most once per `BsyncBlobEndpointOptions.TouchInterval` (five minutes) and only
  check that it exists in between; keep the collector's `minimumAge` well above the interval. When the cache of recent
  touches is full it forgets its oldest entry instead of clearing itself, so a burst of distinct hashes does not make
  every held object copyable again at once.
- **Fixed: the blob upload quota could be bypassed.** `BsyncBlobEndpointOptions.AuthorizeUploadAsync` was asked only for
  the first chunk, with that chunk's length, so a caller could start with one byte and append up to `MaxSize` (200 MiB)
  per hash, under hashes of its choosing; and a refused finish left the partial upload behind. The quota is now asked
  before every chunk with the size the upload reaches with it (also when a client appends without starting), and a
  finish refused as too large or over the quota deletes its partial upload through the new
  `IBsyncBlobStore.DiscardPartialAsync` (the file system and staged stores implement it; the default leaves it to
  `PurgePartialsAsync`). The routes also bound each scope's unfinished uploads: `MaxPartialUploadsPerScope` (64) and
  `MaxPartialBytesPerScope` (2 GiB), answered `429 blob-uploads-exceeded` with a `Retry-After`, through the new
  `IBsyncBlobStore.GetPartialUsageAsync` (implemented by the file system and staged stores; a store without it is not
  bounded). An append counts as a new upload whenever the store holds none for it, whatever offset the client claims,
  and the file system store no longer creates an upload at a non-zero offset (a caller could start empty uploads past
  the bound by claiming one). The bounds hold under concurrent appends to one scope: each append reserves the bytes it may still add until
  the store returns. A chunk without `Content-Length` is limited to what the scope's partial uploads may still hold
  instead of being refused.
- **Fixed (sample): the S3 recipe's presigned uploads ignored the size.** The presigned upload and part URLs sign
  `Content-Length`, and `S3BlobStore` implements `DiscardPartialAsync` and `GetPartialUsageAsync`.
- **Fixed: one caller could hold any number of hint and page streams.** `BsyncEndpointOptions.MaxStreamsPerCaller`
  (default 32, per scope and user, or remote address when anonymous) bounds the long-lived streams of the routes of one
  options object; one more is answered `429 rate-limited` with a `Retry-After`. Callers without a user id are counted
  per remote address and, without one either, per connection, never in one shared budget. A hint, multiplexed hint or
  page stream whose setup throws in application code (the scope resolver, sync rules) gives its slot and the
  subscriptions it made back and answers `503 unavailable`; it used to leak both.
- **Changed: a pull names at most 256 other subscriptions.** The server de-duplicates a pull's `also` and answers more
  than 256 distinct entries (`BsyncRules` authorizes each one at every pull) with `400 invalid-request` rather than
  ignore some, since a subscription left out would let a document it still holds be removed (protocol section 8). A
  page stream counts each collection's distinct subscriptions against 64 in all, and listens for a collection whose
  subscriptions do not fit as for one that names none. The client refuses earlier: a collection's replica holds at most
  `BsyncSubscriptions.MaxSubscriptions` (256) subscriptions, so even a pull that leaves one (it names all the others)
  stays within the bound; `Subscribe` beyond it throws `InvalidOperationException` and `Set` throws
  `ArgumentException`, both changing nothing. Additions made while the subscriptions the replica holds were not known
  (no replica open, or before its first pull after a restart) that turn out beyond the bound at the next sync are
  refused, the latest first (`BsyncSubscriptions.Refused`), instead of failing every pull, which blocked uploads too;
  only a replica stored by an older version that holds more itself still makes the pull throw
  `InvalidOperationException`.
- **Breaking: limits are static properties.** `BsyncSubscriptions.MaxSubscriptions` (256), `BsyncQuery<T>.MaxLimit`
  (1000) and `BsyncLiveQuery<T>.MaxProbe` (64) were `const` fields, whose values are compiled into the calling
  assembly; they are read-only static properties now, so a later change reaches an app without rebuilding it. Code that
  used them where a constant is required (an attribute argument, a `case` label, a default parameter value, a `const`)
  uses the number instead.
- **Fixed: hint and page streams outlived the caller's credentials.** Authorization was checked only when a stream
  opened, so a page stream kept sending documents for up to `MaxHintStreamLifetime` (an hour) after the caller was
  revoked. A stream now also ends when the authentication ticket expires (`ExpiresUtc`, or an `exp` claim) and when
  `ResolveScope` no longer answers its scope. The resolver is asked again before anything is sent after a wake, at most
  once a second per stream (a busy scope wakes its streams at its commit rate, and the check runs application code);
  nothing more is sent first.
- **Fixed: the operator API accepted a policy that only required sign-in.** The guard took any named policy or policy
  object as an operator policy, so `.RequireAuthorization("signed-in")` with `RequireAuthenticatedUser()` made every
  signed-in user an operator of every tenant. The policies are now combined as ASP.NET Core combines them and must
  require more than an authenticated user (a role, a claim, a custom requirement). The API also answers 403 when its
  group, or a group enclosing it, allows anonymous callers (`AllowAnonymous`): that skipped the policies, so every
  signed-in user got through.
- **Replica audits are purged by age.** Replica ids come from clients, so a caller could add one acknowledgement per
  completed pull under ids of its choosing, and nothing removed them. The new `IBsyncReplicaAudit.PurgeAsync(before)`
  (in memory and SQL Server; the default implementation throws `NotSupportedException`) deletes old acknowledgements, and
  `AddSyncRetention` purges the audits listed in the new `BsyncRetentionOptions.ReplicaAudits` after the new
  `ReplicaAuditHorizon`: 400 days by default, `null` to keep them forever. The SQL Server audit deletes 1,000 rows per
  statement, finds them by an index on `acknowledged_at` (added to an existing table on first use) and runs one purge
  at a time per table: `PurgeAsync` returns 0 while another instance purges.
- **Breaking: feed ids are 64-bit.** `feed_id` was `integer` on PostgreSQL and `int` on SQL Server and in the EF Core
  model, so a database that created 2^31 feeds (scopes times collections, or identity values lost to rolled-back
  inserts) could create no more and every write to a new scope failed. New databases create `bigint` columns; existing
  ones upgrade in place on first start. PostgreSQL schema 3 creates its feed ids as `bigint`, so a 0.5.0 database
  rewrites each table once, and schema 4 alters only the `integer` columns (and the identity sequence) an earlier
  preview left. SQL Server schema 5 drops the indexes on `feed_id`, alters the columns and recreates the indexes, one
  table at a time in a transaction of its own, so an interrupted upgrade resumes with the tables still left. Schema
  upgrades of both run without a command timeout: with the default 30 seconds a large rewrite rolled back on every
  start. `BsyncFeedRow.FeedId` and the `FeedId` of `BsyncDocumentRow`, `BsyncReceiptRow`,
  `BsyncDocumentAccessRow` and `BsyncHeadSampleRow` are `long`: add an EF Core migration after updating; until it is
  applied the EF Core authority refuses to start with a `BsyncEntityFrameworkSchemaException`.
- **Breaking: a restore needs an explicit version floor.** `BsyncInMemorySyncServerOptions.VersionFloor` and the admin
  route's `versionFloor` defaulted to 0, so a restore could issue again versions the lost history had issued. The new
  epoch does not make that harmless: a replica's pending change keeps its base version across the reset, and a change
  made on the lost state was accepted over the state that now had that version, without a conflict (protocol 6.1).
  `VersionFloor` is now `long?` and required with `RestoreFrom` (the constructor throws without it), and
  `POST {admin}/epoch` answers 400 to a body without `versionFloor` (`BsyncAdminEpochRequest.VersionFloor` is
  `[JsonRequired]`). An explicit floor, 0 included, is the operator's statement about the lost history.
- **Fixed: hints revealed write timing without a word.** With `CanRead` but no read membership, a hint stream cannot
  tell which commits its caller may read, so every stream of a scope wakes on every commit and learns when anyone in the
  scope wrote. Mapping hints for such a collection now logs the warning `SyncHintsBypassReadFilter` (event 5, category
  `Bsync.Server`) naming the collection and the remedies (read membership or sync rules, or `Hints = false`);
  `IBsyncCommitNotifier.HintsBypassReadFilter` (default `false`) tells the endpoints, and the in-memory, PostgreSQL,
  SQL Server and EF Core authorities implement it (`false` for a collection with sync rules, whose streams name their
  subscriptions, below); `BsyncScopedAuthority` forwards it.
- **Fixed: with sync rules, every hint stream woke on every commit of the scope.** Buckets are access rows whose
  principal is the bucket key, but a hint stream named no bucket, so each replica learned when any bucket of its tenant
  was written and pulled in vain. A hint request now names the subscriptions its replica holds (feature
  `hint-subscriptions`, advertised in the pull responses of a collection with rules; protocol §8):
  `?subscriptions=[...]` on `GET .../hints`, `?subscriptions={"collection": [...]}` on the multiplexed `GET {prefix}/hints`,
  and each pull request's `subscription` and `also` on `POST {prefix}/stream`. The server resolves them as a pull
  resolves `also` (`IBsyncCommitNotifier.HintPrincipals`, implemented by the in-memory, PostgreSQL, SQL Server and EF
  Core authorities and forwarded by `BsyncScopedAuthority`), ignores those the caller may not hold, and wakes the stream
  only on commits that touched one of their buckets. It resolves them again before it sends anything after a wake (at
  most once a second per stream) and ends the stream, sending nothing, when they changed, so a caller who lost a bucket
  hears nothing more of it. A `GET` hint request names at most 64 subscriptions (more is `400 invalid-request`); the
  client names none when it holds more than 64 or their encoded list would exceed 6 KiB. `BsyncHttpSyncTransport` names
  the subscriptions of its last pull and reopens its stream when a pull holds others (a change of subscriptions requests
  a sync at once); the live page stream reconnects likewise; `BsyncHttpSyncHints.Multiplexed(client, schemaId,
  basePath, subscriptions)` names each collection's `BsyncSubscriptions` and reopens when they change
  (`BsyncSubscriptions.Changed` fires only when they really change: it used to reopen the stream, and resync every
  collection, on events that changed nothing). A stream that names none, as clients before this change open them, still
  wakes on every commit of its scope unless `BsyncEndpointOptions.RequireHintSubscriptions` (default `false`; turn it on
  once every client is 0.6.0 or later) makes it listen as if it named an empty list; while the option is off, the first
  hint stream of each collection with sync rules logs the warning `SyncHintsWithoutSubscriptions` (event 6). Sync rules,
  with or without `CanRead`, no longer log `SyncHintsBypassReadFilter`. `BsyncScopedAuthority` now also forwards
  `HintPrincipal`, so read membership behind it filters hints too. Page streams keep each collection's request in
  compact form, at most 64 KiB per collection (a larger one gets hints instead of pages), and no longer parse it again
  at every wake.
- **Fixed: the Tasks sample issued development tokens everywhere, signed with a key in its source.** `POST /api/token`
  (a token for any user and tenant) is now mapped only in the Development environment or with
  `Tasks:DevelopmentTokens=true`, and tokens are signed with `Tasks:SigningKey` (at least 32 bytes) or else a random
  key of the process; outside Development the server does not start without a key.
- **Breaking: the server-connected collection fails closed.** `AddServerSyncCollection`'s `resolveScope` defaulted to
  `"default"` for every user, anonymous ones included, without a warning, while the HTTP routes refused anonymous
  callers. It is now required, and a read or write of a user who is not signed in throws a `BsyncTransportException`
  with `unauthorized` unless `allowAnonymous: true`. `BitBsyncBlazor.SharedScope()` gives every user one data set (the
  first collection created then logs a warning), the same scope `BsyncEndpointOptions.SharedScope()` gives replicas.
- **Fixed: a pooled EF Core context kept a connection open after a caller's transaction.** The EF Core authority moves a
  context of the factory to the caller's connection for a write in the caller's transaction and back afterwards; a
  context configured with a connection string came back not owning the connection it then created, so disposing it or
  returning it to its pool never closed that connection, and every pooled context that had served a caller's
  transaction held one open for good. It owns it again, as before the move.
- **Fixed: the browser storage estimate in Native AOT apps.** `BsyncBrowserStorage.EstimateAsync` and
  `BsyncBrowserBlobStore.EstimateStorageAsync` read their JS result as a `JsonElement` instead of `long[]`, whose
  converter reflection-based System.Text.Json cannot build in a Native AOT app.
- **Fixed: an error code longer than 256 characters failed the push on every retry.** A `Validator` or write handler
  answering such a code made SQL Server and the EF Core authority (on SQL Server or PostgreSQL) fail to store the
  rejection's receipt, so the whole push failed and the replica resent it forever. Every authority now rejects that
  operation with `server-error`, as when the hook throws (A3), and stores that; the rest of the batch commits. Error
  codes are at most 256 UTF-16 code units (protocol section 3).
- **Fixed: a large retention purge could block every push on SQL Server.** Tombstone, receipt and head-sample purges ran
  as one statement each, which SQL Server escalates to a table lock past about 5,000 rows. The SQL Server, PostgreSQL and
  EF Core authorities now delete at most 1,000 rows per statement, each batch committed on its own (a tombstone batch
  holds the feed's lock and raises the horizon over what it removed), until everything is removed. Each batch continues
  where the previous one stopped instead of reading the rows it kept again, and access rows are compacted once, after
  every tombstone batch.
- **Fixed: a SQL Server membership pull could pair an old access row with newer content.** A page now ends at a document
  whose version differs from its access row's (defense in depth; EF Core already checked it).
- **Fixed: the EF Core authority accepted a caller's transaction that reads a snapshot.** Its reads after the feed lock
  must see the latest commits; a SNAPSHOT transaction, or REPEATABLE READ or SERIALIZABLE on PostgreSQL, failed on the
  feed lock once another write committed, and REPEATABLE READ on MySQL silently read an older state. Such a transaction is
  now refused with an `ArgumentException`, as the SQL Server and PostgreSQL authorities do.
- **Fixed: an account switch could mix two users' data (I24).** The builder's sessions switch account lazily, so a
  collection nobody used since sign-out kept replicating the previous account on the shared `HttpClient`, whose handler
  already attached the next account's credentials: its pending pushes could land in the new user's scope and the new
  user's pages in its replica. With `UseAccount`, every request now resolves the signed-in account first; a session of
  another account sends nothing and closes its replica, keeping its pending work for that account's next sign-in. Every
  request names its account in `HttpRequestMessage.Options` (`BsyncHttpSyncTransportOptions.AccountOption`;
  `BsyncHttpSyncTransportOptions.Account` and `BsyncHttpPullBatch.Account` set it, and the multiplexed hint stream names
  its account too), so a shared handler can attach that account's credentials, and `UseHttp(server, (services, account)
  => client)` gives a client per account. The account check also wraps the sync-rule subscription layer: an account
  switch, or an account resolver that threw, used to make a replica's subscriptions look refused, and the replica reset
  and purged the previous account's documents. Such a request now fails with `account-switched` (the new
  `BsyncErrorCodes.AccountSwitched`, never `forbidden`), and a resolver that throws is a transient failure.
- **Fixed: goal waits never completed in a follower tab.** Only a session's own runs woke its waits, and a tab without
  the replication lease runs none, so the sign-out recipe (`SyncAsync(BsyncGoal.Complete, budget)`) always ran out of
  budget there. A follower now asks the lease holder for its waits; the holder answers with the new
  `BsyncPeerSignal.Synced` after a run that started after the request and left no work, and followers evaluate again on
  every change the holder announces. The holder keeps at most 1,024 follower wait tokens, and per-account pull batchers
  are held weakly, so neither grows without bound.
- **Fixed: one throwing event handler stopped sync for good.** `BsyncSession.Changed` was raised inline from the sync
  loop, so a handler that threw (a UI update off its dispatcher) faulted the loop, nothing restarted it, and stopping
  replication rethrew before releasing the lease and the store (in a browser every tab then stayed a follower);
  `BsyncLiveQuery.Changed` froze its query the same way. Every handler of `BsyncSession.Changed` and `DocumentsChanged`,
  `BsyncCoordinator.Changed` and `BsyncLiveQuery.Changed` now runs on its own: one that throws is logged
  (`SyncHandlerFailed`, event 4, at error level) and skipped, and the other handlers and replication go on.
- **Fixed: account pending-work checks read whichever replica was open.** `BsyncCoordinator.GetPendingWorkAsync`, and the
  `PreservePending` check of account deletion, counted a session's open replica even when it belonged to another
  account, so a deletion could discard unsynced work (or refuse for someone else's). They now count the coordinator's
  account in every collection, opening its replica where none is open, and refuse when a session holds another
  account's replica.
- **Fixed: retrying an account deletion closed the open account.** `DeleteAccountAsync` stopped whichever account the
  coordinator had open, even when it was not the one being deleted (an interrupted deletion retried after another user
  signed in). It now stops only the deleted account, with or without `AccountResourceLock`.
- **Fixed: retry delays followed the wall clock.** The session's Retry-After wait, the coordinator's shared backoff, the
  storage and persistence re-checks, the lease hand-off window and the live page stream's page lifetime and reconnect
  guard measured time with `GetUtcNow`/`DateTimeOffset.UtcNow`, so setting the clock back stalled retries (by up to the
  size of the change) and setting it forward skipped them. They use monotonic timestamps now.
- **Fixed: multi-line Server-Sent Events.** The client kept only the last `data:` line of an event in the live page
  stream and the multiplexed hint stream, so a server that splits an event's data over several lines (as the
  specification allows) broke the page stream. Lines are now joined with a line feed, one leading space is removed per
  field, and protocol §8 states the format.
- **Fixed: a torn SQLite cursor.** `BsyncSqliteLocalStore.GetCursorAsync` read the checkpoint, generation, resnapshot
  and purge flags in four statements, so a pull committed in between by another process or store instance could pair a
  checkpoint with another write's generation. It reads them in one statement (one snapshot), as the Bsqlite store did.
- **Fixed: measuring a file blob cache failed on a file deleted meanwhile.** `BsyncFileBlobCache.GetStoredBytesAsync`
  and `Evict` measured each listed file again by path and threw `FileNotFoundException` when an import, a completed or
  discarded partial or an eviction removed it in between, failing an unrelated download's capacity check. A vanished
  file now counts as no bytes, and the same holds for the MAUI background download inbox's reservation.
- **Fixed: a multipart upload replayed an operation the authority had collected.** `BsyncResumableMultipartUpload` kept
  its resume state after a verified completion, so a later upload of the same content replayed the finished operation:
  it reported success for an object the server had since collected, or failed for good. A verified completion now
  removes the resume state. When the authority no longer holds the operation (a provider throws `KeyNotFoundException`,
  which the multipart routes answer 410 Gone; an abandoned upload it swept) or the object store answers a part upload with
  404 (the bucket's lifecycle rule aborted it), the upload drops its state and starts over once, under a new operation
  id. A 404 from a control route (a route not mapped, a proxy) keeps the resume state. If the new operation is gone too,
  the upload fails with 410, which the transfer manager records as `not-found` instead of starting new remote operations
  on every retry. `AbortAsync` treats a gone operation as nothing left to abort. The S3 recipe throws
  `KeyNotFoundException` for an aborted or lifecycle-aborted upload.
- **Breaking (custom clients): the multipart upload routes require `Bsync-Protocol: 1`.** Like the blob routes with
  `RequireProtocolHeader`, they refuse a control request without the header, so a cookie-authenticated browser is always
  CORS-preflighted. `BsyncHttpMultipartUploadProtocol` sends it on every control request; part uploads to the object
  store are unchanged.
- **Breaking: the transfer manager fails a 410 for good.** `BsyncBlobTransferManager` records a `410 Gone` (as an HTTP
  status or a `BsyncTransportException`) as a failed job with `not-found`, as it did a 404, instead of retrying it. A
  custom `IBsyncBlobTransport` should report only a permanent loss as 410.
- **Fixed: encrypted attachments failed or retried forever.** A v2-encrypted (chunked) direct upload failed, and leaked
  its pin and lock, because the v2 reader threw on a synchronous `Dispose`, which `StreamContent` calls; it now disposes
  in the background. A v1-encrypted (`BsyncEncryptedBlobCache`) download larger than the cache's memory limit threw a
  plain `IOException`, which the transfer manager took for a connectivity problem and retried, downloading again, forever.
- **Breaking: oversized encrypted content is a capacity failure.** `BsyncEncryptedBlobCache` throws
  `BsyncBlobCapacityException` (an `IOException`) for plaintext larger than its limit, on download, import or migration,
  and the transfer manager fails such a job with `capacity-required`. The managed v1 import refuses oversized content
  before it reserves capacity or evicts anything.
- **Fixed: a managed cache downloaded content larger than its hard budget.** `BsyncManagedBlobCache` reports its hard
  budget as its largest blob, so a larger download is refused as a capacity failure before any byte is fetched instead
  of failing after the whole download. Over a cache with storage overhead (v1 encryption) the largest blob is the
  largest whose stored partial and stored object fit the hard budget together (`2 * StoredBytes(size)`, the peak of its
  completion), about half a small budget; an earlier preview subtracted only the overhead, so such downloads passed the
  check and failed at completion.
- **Fixed: a damaged MAUI download spool blocked the inbox.** `BsyncBackgroundDownloadInbox.DrainAsync` threw at the first
  download that failed verification and never got past it. It now records the failure on that download's receipt (the
  new `BsyncBackgroundDownloadReceipt.Failure`), imports the others, then throws; later drains skip the failed one. An
  unreadable receipt (for example after the inbox's budget was lowered) no longer blocks `PrepareAsync`, `ListAsync` or
  `ForgetAsync`: `ListAsync` leaves it out, `PrepareAsync` still counts its spool file against the budget, `DrainAsync`
  reports its id once per revision and `ForgetAsync(id)` removes it.
- **Fixed: the MAUI download inbox could lose an iOS download while it drained.** `DrainAsync` hashed and imported each
  download under the inbox's metadata lock, which the iOS download callback (`AcceptAsync`) waits for with a deadline of
  seconds before the OS deletes the temporary file, so a long import lost downloads that finished meanwhile. A drain now
  hashes and imports outside that lock; a drain lock of its own keeps other drains and `ForgetAsync` (which now waits for
  a running drain) out. A download larger than the account's cache can hold made the import throw
  `BsyncBlobCapacityException` out of the drain, so every later receipt waited behind it for good: it is now recorded on
  its receipt as `too-large` (`BsyncBackgroundDownloadReceipt.Failure`), reported once, and imported by a later drain
  once the cache can hold it. Breaking: such a drain throws `InvalidDataException` at its end, like a verification
  failure, instead of `BsyncBlobCapacityException`; a cache full of protected content for now keeps that download,
  drains the others and throws `BsyncBlobCapacityException` at the end.
- **Fixed: attachment maintenance reconciled the whole cache on every call.** `BsyncAttachments.RunMaintenanceAsync` ran
  a full `ReconcileAsync` (several reads and an unconditional metadata write per entry, under the cache's metadata lock)
  each time, whatever its budget, though it is meant to run after each sync. The full reconciliation now runs once, when
  `BsyncAttachments.CreateAsync` opens the cache; each maintenance call reconciles one page of at most 64 entries within a
  quarter of its budget, continuing where the previous call stopped, and writes only entries that changed. Objects that
  no entry records are adopted by `CreateAsync` and `ReconcileAsync`, no longer by maintenance.
- **Fixed: a BlazeDb follower tab copied the whole replica for every write and every change.** In multi-tab mode
  (`BsyncBlazeDbOptions.MultiTab`) a follower ran each write on a private copy of its replica (an export imported into a
  new in-memory database), and every change the writer announced made the next read rebuild the replica from storage, so
  each cost the size of the database. A follower now runs its write in a speculative BlazeDb transaction on the replica
  itself, rolled back once the touched rows are taken (one change set for the store's open and the write, so the writer
  applies them in one transaction), and BlazeDb's reload replays only the log records the writer appended, rebuilding only
  after a checkpoint. Results are unchanged: the writer still applies a follower's rows only if they are still as read.
  The writer compares a follower's rows by their values, not their stored bytes, so tabs of two application versions
  can share the database; a field the writer cannot keep (a newer tab's) fails the write at once with `blocked` and a
  reason instead of being dropped. A speculative write that fails, or whose rollback fails, marks the follower's replica
  stale, so the next read reloads it instead of showing rows that were never written (a failed nested rollback left every
  later write of the tab refused).
- **Fixed: a BlazeDb follower's write could land twice, or after it was reported failed.** In multi-tab mode a follower
  that got no answer from the writer tab within five seconds ran its write again while a busy or frozen writer could
  still apply the queued request: a persisted save then failed as stale or counted its `LocalRevision` twice, and a
  write reported failed could land later. Each forwarded request now carries a deadline on the clock the tabs share; the
  writer refuses a request it takes up after it, before changing anything, and otherwise tells the follower it accepted
  it, and the follower waits for an accepted request's answer for as long as the writer holds the lock. The writer
  records the ids of the requests it applies in the same transaction (a `tab_requests` meta row), so a follower that
  takes the lock over from a writer that never answered reads whether its write landed.
- **Fixed: IndexedDB purged tombstones and counted issues in .NET.** `PurgeTombstonesAsync` and `CountIssuesAsync` used the
  defaults, which load the whole collection; the purge also listed and removed tombstones in separate steps, so it could
  remove a record another tab re-created in between. Both now run in the database: the purge checks and deletes in
  readwrite transactions of 500 records each.
- **Fixed: a damaged SQLite metadata table lost pending edits on rebuild.** `BsyncSqliteStoreRecovery.RebuildAsync`
  keeps the rows it salvages when reading the clock high-water mark fails, so pending edits survive a damaged `bs_meta`.
  It reads the schema version from `bs_meta`, falling back to `PRAGMA user_version` only when the metadata is damaged
  (the SQLite store mirrors `user_version` again when it opens a file). It rebuilds above the damaged file's own
  generation and keeps a change sent before an earlier reset marked as such; when the metadata is unreadable, every sent
  change counts as sent in the new generation, as before.
- **Fixed: `BsyncSqliteStoreRecovery.RebuildAsync` could not run again after a failure.** It moved the damaged file aside
  first, so a rebuild that failed or was cancelled left an empty database at the path. It now builds the new database
  at a temporary path and moves the file aside only once the new one is committed (putting it back if the new one cannot
  take its place); a rebuild that fails or is cancelled before leaves the file as it was, so run it again. It also skips
  rows that would fail every read in the new database: a column of the wrong type, `group_members` or
  `rejection_arguments` that do not parse, or columns read together that are not there together.
- **Fixed: a SQLite or Bsqlite store kept writing after another process upgraded the file.** A store opened before
  another process or tab upgraded its database to a newer schema went on writing records without the new columns.
  Every write transaction now checks the schema version and refuses a newer one (SQLite with
  `BsyncSqliteStoreSchemaException`, Bsqlite as `outdated`), so a process of this release or later that holds the file
  open is refused at its next write; older binaries are refused only when they next open it.
- **Fixed: index keys of decimals, large enums and unpaired surrogates.** Index keys encoded a `decimal` as a `double`
  (two values could share a key), threw `OverflowException` for an enum value above `long.MaxValue`, and kept unpaired
  surrogates, which BlazeDb could not store, blocking sync for good. Decimals keep every digit, enums over `ulong` are
  encoded as `ulong` and unpaired surrogates become U+FFFD. The encoding is versioned in the index signature (`#2`), so
  every store rebuilds its stored index keys once after the upgrade.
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
  database the app opens itself. A PWA on it caches `_content/Bit.BlazeDb/bit-blazedb-*.js` and
  `_content/Bit.Bsync.Storage.BlazeDb/bit-bsync-*.js` too (the README's list of modules to cache missed them).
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
- Fix: the IndexedDB store purged tombstones with the interface's default, which read and decrypted the whole collection
  into .NET and then removed the listed ids with checks that did not include the deletion or the version, so a tombstone
  another tab re-created in between could be removed. It now checks and removes in one IndexedDB transaction, and counts
  conflicts and rejections there too instead of loading them on every status refresh. Two conformance cases hold every
  store to the purge and count rules.
- Fix: index keys of decimals were doubles (values differing after about the 16th significant digit shared a key, so
  `Equal` and `Between` were inexact),
  an enum over `ulong` above `long.MaxValue` threw `OverflowException` on every write of the document, and a string
  with an unpaired surrogate was refused by BlazeDb at commit (the replica stuck for good) and replaced by U+FFFD in
  SQLite only. Decimals are now keyed exactly, such enums like `ulong`, and unpaired surrogates as U+FFFD everywhere. The
  index signature names the key encoding (`#2`), so stores rebuild their stored keys once when they open.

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
