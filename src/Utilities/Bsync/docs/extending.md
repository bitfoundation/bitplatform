# Extending Bsync

Bsync's built-in packages cover the common hosts, but every place where it touches the outside world is a public
contract you can implement: the local database a client keeps its replicas in, the wire it replicates over, the database
the server keeps its feed in, the object store behind attachments, how attachment bytes travel, how conflicts are settled, how native background work
is scheduled and where local keys come from. This page lists each extension point, when to implement it, the smallest
shape of an implementation, the tests that prove it and the mistakes that are easy to make.

| Extension point | Implement | Register with | Proven by |
|---|---|---|---|
| [Client replica storage](#client-replica-storage) | `BsyncReplicaStorage` + `IBsyncReplicaStore<T>` | `bsync.UseStorage(...)` | `BsyncLocalStoreConformance`, `BsyncLocalStoreIndexConformance` |
| [Client storage, low level](#client-storage-low-level) | `IBsyncClientStorage` | `bsync.UseStorage(...)` | as above |
| [Client transport](#client-transport) | `IBsyncClientTransport` + `IBsyncTransport<T>` | `bsync.UseTransport(...)` | the authority conformance over your wire |
| [Server authority storage](#server-authority-storage) | `IBsyncServerStorage` + `IBsyncAuthority<T>` | server `bsync.UseStorage(...)` | `BsyncAuthorityConformance` |
| [Server blob store](#server-blob-store) | `BsyncStagedBlobStore` (or `IBsyncBlobStore`) | `MapBitBsyncBlobs(...)` | your object store's tests, the blob routes |
| [Conflict handlers](#conflict-handlers) | `IBsyncConflictHandler<T>` | `configure: o => o with { ConflictHandler = ... }` | unit tests of `Resolve` |
| [Background schedulers](#background-schedulers) | `IBsyncBackgroundWorkScheduler` | the background runtime | device runs |
| [Local key providers](#local-key-providers) | `IBsyncLocalKeyProvider` | `BsyncAccountComposition` and the encrypted stores | unit tests, locked-device runs |
| [Client blob caches](#client-blob-caches) | `IBsyncBlobCache` (+ optional `IBsyncRetiredContentCollector`, `IBsyncBlobStorageOverhead`, `IBsyncBlobCacheRotation`) | `BsyncAttachments`, `BsyncManagedBlobCache` | the cache behaviour the built-in caches are tested with |
| [Client blob transport](#client-blob-transport) | `IBsyncBlobTransport` | `BsyncAttachments.CreateAsync`, `BsyncFileAttachments.OpenAsync`, `BsyncBrowserAttachments.OpenAsync`, `BsyncBlobTransferManager` | upload, resumed download, credential wait, not-found and repair through the manager |

Every type is in the `Bit.Bsync` namespace. The conformance suites are in the `Bit.Bsync.Testing` package; they depend on
no test framework, so wrap each case in your framework's test, as `Tests/Bit.Bsync.Tests/Conformance` does for MSTest.

## Client replica storage

**What it is.** Where a client keeps each account's replica of each collection: its records (current document, base,
pending operation, conflict, rejection), its cursor, its clock high-water mark, its index entries and its identity. Bsync
ships four: IndexedDB (`UseIndexedDb`, `Bit.Bsync.Storage.IndexedDb`), SQLite (`UseSqlite`), the application's Bit.Bsqlite database
(`UseBsqlite`) and Bit.BlazeDb (`UseBlazeDb`). All four are built on the base class described here.

**When to implement it.** When the replicas must live in a local database Bsync does not ship a store for (LiteDB,
RocksDB, Realm, a platform key-value store, the application's own embedded database), or in an existing one laid out
differently.

**The shape.** Two pieces. The store implements `IBsyncReplicaStore<TDocument>`: the whole `IBsyncLocalStore<TDocument>`
contract plus `GetReplicaIdentityAsync`. The storage derives from `BsyncReplicaStorage` and opens one store per account and
collection; the base class turns it into what a `BsyncSession<TDocument>` needs (it reads the identity and uses its
incarnation as the replica's node id, wires deletion, reports the host), so you never touch `BsyncSessionOptions`. The
session derives each engine instance's HLC node from that node id (`BsyncHybridLogicalClock.ForInstance`: a random suffix),
so tabs or processes writing to the same replica never issue the same timestamp. Keep the incarnation within 55 characters:
a longer one leaves no room for the suffix, and the instances then share the bare node and may issue the same timestamp.

```csharp
public sealed class MyStorage(string directory) : BsyncReplicaStorage
{
    protected override string Host => "native";                 // BsyncCapabilities.Host

    protected override async Task<IBsyncReplicaStore<TDocument>> OpenStoreAsync<TDocument>(
        IServiceProvider services, string account, BsyncCollection<TDocument> collection, CancellationToken cancellationToken) =>
        await MyStore<TDocument>.OpenAsync(Path.Combine(directory, account), collection.Name,
            collection.DocumentType, collection.Indexes, cancellationToken);

    // Optional: account deletion (session.DeleteReplicaAsync, BsyncCoordinator.DeleteAccountAsync).
    protected override bool CanDeleteReplica => true;

    protected override Task DeleteReplicaAsync<TDocument>(
        IServiceProvider services, string account, BsyncCollection<TDocument> collection, CancellationToken cancellationToken) =>
        MyStore<TDocument>.DeleteAsync(Path.Combine(directory, account), collection.Name, cancellationToken);
}

builder.Services.AddBitBsyncServices(bsync => bsync
    .UseHttp(server)
    .UseStorage(new MyStorage(dataDirectory))
    .AddCollection<Note>("notes", NotesJson.Default));
```

Three more hooks are optional. `DeleteReplicasAsync` deletes several collections of an account at once without reading
them, for a storage that keeps them in one encrypted database: it lets an account be deleted without its key. Return the
names it deleted, and delete the database only when it holds no other collection: an earlier version of the app may have
registered one, so record their names where they can be read without the key. `DeleteReplicaAsync` does not run for those
names, unless the application changed the session's `DeleteReplica`, and must then find nothing to delete without needing the
key. `CreateReplicaAsync` builds the replica from the store and its identity; override it to report
`PersistentStorage`, `EstimateStorage` or `RequestPersistence` (status E3), as the browser stores do. `ConfigureSession`
adds what a host needs beyond the replica: when several instances (tabs, processes) can open the same replica, a
replication lease (`AcquireLease`) so one of them replicates, a peer channel (`OpenPeerChannel`) so the others hear of
its changes, and platform wake-ups (`AttachLifecycle`); the IndexedDB storage sets all three. The default assumes one
instance owns each replica and always replicates.

The cheapest way to write the store is to start from the in-memory reference store (`BsyncInMemoryLocalStore<T>`) and the
interface's default implementations: `QueryIndexAsync`, `CountIndexAsync`, `PrepareIndexAsync`, `CountLiveAsync`,
`PurgeTombstonesAsync`, `CountIssuesAsync` and the paged `GetStaleAsync` all have correct defaults that read the
collection; override them when your database can answer them directly. Override `PurgeTombstonesAsync` too when several
instances (tabs, processes) share the replica: the default lists tombstones and removes them in separate steps, so it can
remove a record another instance re-created in between; check and remove in one transaction instead.

**What to run.** Every case of `BsyncLocalStoreConformance` and, opened with `BsyncLocalStoreIndexConformance.Indexes`,
every case of `BsyncLocalStoreIndexConformance`, against an empty store, in every runtime and backend the store runs in
(each browser engine, each file system):

```csharp
foreach (var conformanceCase in BsyncLocalStoreConformance.Cases)
    await conformanceCase.RunAsync(() => OpenEmptyStoreAsync());
foreach (var conformanceCase in BsyncLocalStoreIndexConformance.Cases)
    await conformanceCase.RunAsync(() => OpenEmptyStoreAsync(BsyncLocalStoreIndexConformance.Indexes));
```

Then prove durability yourself: the suites cannot kill a process. The built-in stores run a writer in a child process
(`Tests/Bit.Bsync.Tests.CrashHost`), kill it at an arbitrary point, reopen the replica and check that every write the
writer reported as committed is there and every page was all-or-nothing (`ProcessKillTests`, `BsqliteProcessKillTests`,
`BlazeDbProcessKillTests`). A store that runs next to other data should also run the suites on a collection that shares
the database with another one and check the neighbour is untouched (`BsqliteAccountConformanceTests`,
`BlazeDbNeighbourConformanceTests`).

**Pitfalls.**

- **Acknowledge only what is durable.** `UpdateAsync` returning means the change survives a crash; Bsync's guarantee
  "an acknowledged local write is never lost" rests on it. A store with a write-behind cache (BlazeDb, a WAL flushed in
  the background) must wait for its flush, and if the flush fails, take the change back before it throws: a
  `BsyncLocalStoreUnavailableException` means "nothing was committed".
- **One transaction per `UpdateAsync`.** Every record of the call and the cursor change together or not at all, and a
  transform that throws commits nothing. Transforms may run more than once (an optimistic store retries) and must not be
  handed the store's own objects.
- **Independent copies.** Never hand out a document or record the store keeps; deserialize from your stored form, or clone.
- **Keep every part of a record.** Persist all of it, including a kept conflict's `Earlier` (`BsyncConflict.Earlier`,
  the undecided local changes of earlier conflicts, oldest first): a store that drops it loses changes the user never
  decided on. Persist `SentGeneration` and `ConfirmedRevision` too (both nullable 64-bit numbers): without the first, a
  conflict after a lost answer is not told the change may already be applied and a create sent before a reset is resent
  (it could bring back a deleted document); without the second, `BsyncGoal.Accepted` is never reached. A record stored
  before you added them reads them as `null`. Add a field for each new member when you upgrade Bsync; the local store
  suite checks the round trip.
- **No reflection.** Serialize documents with `BsyncCollection<T>.DocumentType` (a source-generated `JsonTypeInfo<T>`),
  so the store is trim and AOT safe.
- **Identity.** Each account's replica has its own identity; it is created with the replica and deleted with it. A replica
  created again after `DeleteReplicaAsync` must get a new incarnation, or its clock could reuse timestamps its predecessor
  issued. Change the incarnation when the storage may be a copy (a restored backup).
- **Ordinal everything.** Ids, index keys and paging compare by UTF-16 code unit (`string.CompareOrdinal`), not by culture
  and not by UTF-8 bytes; the index suite has a case for it.
- **Accounts stay apart.** A replica must never read another account's rows, and deleting one account's replica must not
  touch another's.
- **Say why it failed.** Throw `BsyncLocalStoreUnavailableException` with `quota`, `blocked`, `outdated`, `closed`, `key`
  (another key encrypted it) or `error` so the session can report `AttentionRequired` with a reason, and refuse a layout written by a newer version
  (`outdated`) without changing it.
- **Several instances.** If two tabs or processes can open the same replica, either serialize their writes (SQLite's
  `BEGIN IMMEDIATE`), or give one of them the replica and refuse the others (BlazeDb), and set a lease when only one of
  them may replicate.

## Client storage, low level

`IBsyncClientStorage` is the contract `BsyncReplicaStorage` implements: one method that completes a collection's
`BsyncSessionOptions<T>` (`OpenReplica`, `DeleteReplica`, `Host`, `AcquireLease`, `OpenPeerChannel`, `AttachLifecycle`,
...). Implement it directly only when the base class's shape does not fit, for example to reuse a store that has no
replica identity and pick the node id yourself. `UseInMemory()` is such a storage. Everything under
[client replica storage](#client-replica-storage) applies.

## Client transport

**What it is.** How a client reaches the server. `UseHttp` replicates over Bsync's HTTP protocol (the routes
`MapBitBsync` maps). `IBsyncTransport<T>` is the per-collection contract: `PullAsync`, `PushAsync` and the optional hint
stream `StreamAsync`.

**When to implement it.** When the server is in the same process (a desktop app with an embedded authority, integration
tests), or the wire is your own (SignalR, gRPC, a message bus, a relay through another service).

**The shape.** Register an `IBsyncClientTransport` with `UseTransport` instead of `UseHttp`; it creates the transport of
each collection and account. `BsyncInProcessTransport<T>` calls an authority directly:

```csharp
public sealed class InProcessTransport(IServiceProvider server) : IBsyncClientTransport
{
    public IBsyncTransport<TDocument> Create<TDocument>(IServiceProvider services, BsyncCollection<TDocument> collection, string account, string schemaId)
        where TDocument : class, IBsyncEntity =>
        new BsyncInProcessTransport<TDocument>(server.GetRequiredService<IBsyncAuthority<TDocument>>(), new BsyncCallContext(new(), account));
}

builder.Services.AddBitBsyncServices(bsync => bsync
    .UseTransport(new InProcessTransport(serverServices))
    .UseSqlite(dataDirectory)
    .AddCollection<Note>("notes", NotesJson.Default));
```

The builder wraps each transport in a `BsyncSubscriptionTransport<T>`, so sync-rule subscriptions work over it. To change
the transport of one collection only, keep `UseHttp` and replace it in that collection's options:
`AddCollection<Note>("notes", json, configure: o => o with { CreateTransport = account => ... })`.

**What to run.** Run `BsyncAuthorityConformance` through your wire: `BsyncHttpAuthorityDriver` shows how a driver wraps
an in-memory authority behind a transport, and every case then exercises your serialization and error mapping.

**Pitfalls.** A push that throws after it may have reached the server has an unknown outcome: the engine resends it with
the same operation ids, so never retry it yourself with new ones. Map the server's errors to `BsyncTransportException`
with Bsync's error codes (`unauthorized` makes the session renew credentials). Documents in results belong to the caller:
do not keep, reuse or change them. Send the schema id (`schemaId`) if your server checks it, as the HTTP transport sends
`Bsync-Schema`. The hint stream may throw `NotSupportedException`; hints only shorten the wait.

## Server authority storage

**What it is.** The database behind a server's feed: `IBsyncServerStorage` creates an `IBsyncAuthority<T>` per collection,
and the authority answers pulls and pushes (versions, receipts, conflicts, tombstones, read membership). Bsync ships
PostgreSQL, SQL Server, EF Core (any relational provider) and in-memory.

**When to implement it.** Rarely: for a database none of those reach (a document database, a key-value store), or to keep
the feed in a layout of your own. Prefer the EF Core authority for any relational database first.

**The shape.**

```csharp
public sealed class MyServerStorage(string connectionString) : IBsyncServerStorage
{
    public async Task<IBsyncAuthority<TDocument>> CreateAuthorityAsync<TDocument>(IServiceProvider services,
        BsyncServerCollection<TDocument> collection, CancellationToken cancellationToken)
        where TDocument : class, IBsyncEntity =>
        await MyAuthority<TDocument>.OpenAsync(connectionString, collection, cancellationToken);
}

builder.Services.AddBitBsyncServerServices(bsync => bsync
    .UseStorage(new MyServerStorage(connectionString))
    .AddCollection<Note>("notes", NotesJson.Default));
```

The authority must honour everything `BsyncServerCollection<T>` carries: `CanRead`, `CanWrite`, `Validator`, `Readers`,
`Rules`, `WriteHandler` and the scope of each `BsyncCallContext`.

**Hints between servers.** The EF Core authority finds the commits of other server processes by polling. Register an
`IBsyncCommitRelay` over your own message bus and it announces them at once; `UsePostgreSqlCommitHints`
(`Bit.Bsync.Server.PostgreSql`) registers one on `LISTEN`/`NOTIFY`. A relay carries hints only: it may lose, repeat or delay
one, `Publish` returns at once and never throws for a failed delivery, and a process does not get its own back. Commits of a
transaction the application owns reach it through `NotifyCommitted`, with the changed ids or without; pass a commit another
process reported to you with `IsRemote = true`, so it is not sent on. A hint names a collection and a scope, not whose
documents changed: on the other processes it wakes every stream of the scope, also for users who cannot read the changed
document, and whoever can listen on your bus sees those names and when commits happen.

**Per collection, and around the authority.** A collection may keep its feeds somewhere else than the builder's storage,
and its authority may be wrapped once for every caller (HTTP endpoints, administration, retention, the container):

```csharp
builder.Services.AddBitBsyncServerServices(bsync => bsync
    .UsePostgreSql(dataSource)
    .AddCollection<Note>("notes", NotesJson.Default)
    .AddCollection<AuditEntry>("audit", AuditJson.Default, configure: audit => audit with
    {
        Storage = BitBsyncServerSqlServer.CreateStorage(sp => new SqlConnection(auditDb) { AccessTokenCallback = GetTokenAsync }),
        DecorateAuthority = (services, inner) => new LoggingAuthority<AuditEntry>(inner),
    }));
```

A wrapper forwards the interfaces it wants to keep: the endpoints map hints only for an `IBsyncCommitNotifier`, the
administration endpoints need `IBsyncAdministration`, retention `IBsyncRetentionTarget`. `BsyncInMemoryServerStorage`,
`BitBsyncServerPostgreSql.CreateStorage` and `BitBsyncServerSqlServer.CreateStorage` give the built-in storages for one
collection. The optional routes can be left out with `BsyncEndpointOptions.Hints`, `PullBatches`, `PushBatches` and
`PullStream`; clients fall back to what is mapped (protocol §8).

**What to run.** `BsyncAuthorityConformance.CasesFor(driver.Capabilities)` with an `IBsyncAuthorityConformanceDriver` that
creates an empty authority per case (`BsyncInMemoryAuthorityDriver` is the reference), then the same cases through
`BsyncHttpAuthorityDriver` so serialization is covered too. Declare only the capabilities your authority has (purge, new
epoch, ...); the suite skips the rest. A driver that declares `WriteHandler` (included in `All`) passes
`BsyncAuthorityConformanceOptions.WriteHandler` to its authority as the collection's write handler. Add drills the suite cannot run: concurrent writers in several processes, a crash
mid-commit, a restore from a real backup (see `Tests/Bit.Bsync.Tests.PostgreSql`).

**Pitfalls.** Version assignment and receipts must be atomic with the write, also under concurrent pushes to one feed. A
repeated operation id must return the first outcome, never apply twice. Compare a resend with its receipt by a fingerprint
of the request's canonical JSON (protocol §4.2) rather than your serializer's exact text, so it still matches after your
serializer's output changes: store `BsyncOperationFingerprint.Compute(operation, documentType)` with each receipt and
compare a resend's with it. Behind the reference endpoints it hashes the document's JSON as the replica sent it
(`BsyncPushOperation<T>.ReceivedDocument`); an endpoint of your own that reads push requests calls
`BsyncOperationFingerprint.WithReceivedDocuments(body, request)` with the parsed body first, otherwise the fingerprint
falls back to your serializer's output. Versions are 64-bit and must never go back, also
after a restore (start a new epoch). A state your authority writes itself (a publisher, a write handler's change) needs a
timestamp later than the one it replaces, or a conditional save takes it for the state the user read (protocol §2.3);
a publisher keeps a supplied timestamp only within the clock skew it allows replicas, or one value moves its clock
(and every later publisher timestamp) as far ahead. A write handler may publish into the push's own feed in the push's
transaction: issue those versions from the push's own counter (the reference authorities share it), or both issue the
same ones; refuse to publish a document of the same push (the conformance case `ADR-014` checks both). Ignore reader
ids that are not valid ids (`BsyncIds.IsValid`) everywhere readers are compared or stored. Never trust the client's
scope: take it from the call context.

## Server blob store

**What it is.** Where the server keeps attachment content (`IBsyncBlobStore`): resumable uploads, content addressed by
SHA-256, verified once complete. `BsyncFileSystemBlobStore` keeps it on disk.

**When to implement it.** To keep attachments in an object store (S3, Azure Blob, Google Cloud Storage, anything
FluentStorage reaches).

**The shape.** Derive from `BsyncStagedBlobStore`, which keeps uploads in progress in a local staging folder and writes the
finished, verified object once, under the upload's lock; you implement five object operations:

```csharp
public sealed class MyObjectStore(BsyncFileSystemBlobStore staging, IMyBucket bucket) : BsyncStagedBlobStore(staging)
{
    protected override Task WriteAsync(string sha256, Stream content, CancellationToken cancellationToken) => bucket.PutAsync(ObjectKey(sha256), content, cancellationToken);
    public override Task<bool> ExistsAsync(string sha256, CancellationToken cancellationToken = default) => bucket.ExistsAsync(ObjectKey(sha256), cancellationToken);
    public override Task<Stream?> OpenReadAsync(string sha256, CancellationToken cancellationToken = default) => bucket.OpenReadAsync(ObjectKey(sha256), cancellationToken);
    public override IAsyncEnumerable<(string Sha256, DateTimeOffset Stored)> ListAsync(CancellationToken cancellationToken = default) => bucket.ListAsync(cancellationToken);
    public override Task DeleteAsync(string sha256, CancellationToken cancellationToken = default) => bucket.DeleteAsync(ObjectKey(sha256), cancellationToken);
}
```

`Samples/Attachments` does this over any FluentStorage `IStore` in about 35 lines; the [guide](guide.md#attachments-on-fluentstorage-s3-azure-blob-local)
shows how to map it. Implement `IBsyncBlobStore` directly only for a store that can append in place and check checksums
itself (the S3 multipart recipe does).

**What to run.** The blob routes against your store, as `FluentStorageBlobStoreTests` does: a chunked upload, a resumed
download, a finish repeated after a failure, a hash mismatch, the collector.

**Pitfalls.** An append at a non-zero offset must not create a missing upload (it holds 0 bytes: answer `null`), or a
caller starts uploads past `MaxPartialUploadsPerScope`; the routes count it as a new upload all the same.
Return a seekable stream from `OpenReadAsync` when you can: only then can a proxied download resume. Name
objects with `ObjectKey` only (lowercase hexadecimal SHA-256), never with anything a client sent. A write that fails must
leave the upload staged so the next finish writes it once. `TouchAsync` (a scope attaching content it already holds) reads the
object and writes it again by default: override `RefreshAsync`, or `TouchAsync` itself, when the store can refresh an
object's time without the bytes. The routes call it at most once per `BsyncBlobEndpointOptions.TouchInterval` for one
object, so a caller cannot turn cheap requests into repeated copies. Override `DeleteStaleAsync` when the store can check an object's time and delete it in one
step (a conditional delete): the default deletes after the collector's last listing without checking again.

## Conflict handlers

**What it is.** The policy that settles a conflict when the server's version moved under a local edit
(`IBsyncConflictHandler<T>.Resolve`): keep it for the user (the default), take the server's (`AcceptMaster`), keep the
local one (`KeepFork`), or return a merged document (`Resolve`). Bsync ships last-write-wins, client-wins, server-wins,
three-way merge and a delegate handler.

**When to implement it.** When your documents merge by rules of their own (a counter, a set, a field the server owns).

```csharp
bsync.AddCollection<Note>("notes", json, configure: o => o with
{
    ConflictHandler = new BsyncDelegateConflictHandler<Note>(c =>
        BsyncConflictResolution<Note>.Resolve(c.Fork with { Tags = [.. c.RealMaster.Tags.Union(c.Fork.Tags)] })),
});
```

**What to run.** Unit tests of `Resolve` over the three states (`RealMaster`, `AssumedMaster`, `Fork`); no conformance suite
applies. **Pitfalls.** `Resolve` must be deterministic and fast, and must not call the store or the network; the three
documents are copies it may change. `Defer` keeps the conflict for later, `KeepFork` pushes the local version again.

## Background schedulers

**What it is.** How a platform runs sync while the app is in the background (`IBsyncBackgroundWorkScheduler` in
`Bit.Bsync.Offline`): Android WorkManager (`BsyncWorkManagerScheduler`) and iOS/Mac Catalyst BGTaskScheduler
(`BsyncProcessingTaskScheduler`) in `Bit.Bsync.Maui`.

**When to implement it.** For a platform those do not cover (a Windows background task, a Linux service timer, a desktop
tray app). It reports what the platform can do (`Capabilities`) and schedules a `BsyncBackgroundWorkRequest`, answering
with an outcome; the [guide](guide.md#background-dispatch) describes the runtime it plugs into. **What to run.** Runs on the
device: scheduling, the app killed, offline, backoff, account deletion cancelling the work, as the
[qualification](guide.md#qualifying-on-devices) records for Android. **Pitfalls.** Never assume the work runs; a request is a
hint, the next foreground start reconciles. Keep the work unique per account so two runs never overlap.

## Local key providers

**What it is.** Where an account's local keys come from (`IBsyncLocalKeyProvider.AcquireAsync`): encrypted replicas and
blob caches ask for a key by reference and get it `Available`, `Locked` (the device is locked) or `Unavailable`.
`BsyncSecureStorageLocalKeys` (MAUI) keeps keys in the platform's secure storage.

**When to implement it.** To take keys from a KMS, a hardware token, a password the user types, or your server after
sign-in. See [account composition and local keys](guide.md#account-composition-and-local-keys). **What to run.** Unit tests of
the three states, and a run on a locked device where that applies. **Pitfalls.** Return `Locked` rather than throwing when
the key exists but cannot be read now, so background work waits instead of failing; never return a different key for the
same reference (the data would be unreadable); dispose the returned access to clear the key.

## Client blob caches

**What it is.** Where a device keeps attachment content (`IBsyncBlobCache` in `Bit.Bsync.Attachments`): content addressed
by SHA-256, with resumable partial downloads. Bsync ships a file cache, the browser's IndexedDB cache, and encrypted and
chunked-encrypted caches that wrap another one; `BsyncManagedBlobCache` adds quotas, pins and eviction on top.

**When to implement it.** For a place none of those reach (a platform media store, a shared app-group folder). Wrap an
existing cache rather than writing one when you only need to transform content (the encrypted caches are wrappers).

**Optional capabilities.** `BsyncManagedBlobCache` needs `IBsyncBlobCacheInventory` (the physical bytes, partials and
staging included) and asks the inner cache for the rest through interfaces, never its concrete type:

| Interface | What the managed cache does with it | Built-in implementations |
|---|---|---|
| `IBsyncPlainBlobCache` | keeps a running total instead of measuring every entry per reservation | file, IndexedDB |
| `IBsyncImportStagingCollector` | removes import staging a crash left behind, in `ReconcileAsync` and at the start of each maintenance pass (`BsyncAttachments.RunMaintenanceAsync`) | file, IndexedDB |
| `IBsyncRetiredContentCollector` | `CollectRetiredAsync()` before each reservation, in `ReconcileAsync` and at the start of each maintenance pass, for replaced content kept until its last reader closed it | file |
| `IBsyncBlobStorageOverhead` | `StoredBytes(logical)` is added to the reservations for appends (the old part is rewritten), completions and rotations; the entry is measured again after each append; the largest blob a download may fetch is the largest whose stored partial and stored object fit the hard budget together (`2 * StoredBytes(size)`), the peak of its completion | encrypted (`logical + 28`) |
| `IBsyncBlobCacheRotation` | `RotateEncryptionAsync(hash)` pins the object, reserves both generations (`2 * StoredBytes(logical)`, or `2 * logical` without the overhead interface) and calls `RotateAsync` | encrypted, chunked-encrypted |
| `IBsyncBlobCacheReplacement` | verified repair of corrupt content by the transfer manager | file, IndexedDB |

A cache without `IBsyncBlobCacheRotation` makes `RotateEncryptionAsync` throw `NotSupportedException`.
**What to run.** The behaviour the built-in caches are tested for (`Tests/Bit.Bsync.Tests` blob tests): partial appends
that survive a restart, completion that verifies the hash, import, list and delete. **Pitfalls.** `CompletePartialAsync`
must verify the SHA-256 before the content becomes visible; a partial must survive a crash; never return a stream over
content that is still being written.

## Client blob transport

**What it is.** How attachment bytes travel between a device and the authority (`IBsyncBlobTransport` in
`Bit.Bsync.Attachments`). `BsyncHttpBlobTransfer` implements it over the blob routes `MapBitBsyncBlobs` maps. The transport
only moves bytes: `BsyncBlobTransferManager` keeps the durable jobs, resumes a download from the cache's partial, verifies
the hash before promoting content, repairs missing or corrupt content, retries and waits for credentials, whichever
transport it drives.

**When to implement it.** When attachments travel another way: a different protocol (gRPC, SignalR, a message bus), a
relay, or an in-process authority in tests.

**The shape.** Three members: an `Endpoint` that identifies the authority (an absolute URI in any scheme, without user
info, query or fragment; jobs and repair journals are partitioned by it), `UploadAsync(sha256, source)` that continues
what the authority holds and returns once it has the verified object, and `OpenDownloadAsync(sha256, offset, size)` that
returns the bytes from `offset` to the end:

```csharp
public sealed class MyBlobTransport(IMyBlobClient client) : IBsyncBlobTransport
{
    public Uri Endpoint { get; } = new("myblobs://tenant-1/");

    public async Task<long> UploadAsync(string sha256, IBsyncBlobSource source, CancellationToken cancellationToken = default)
    {
        var held = await client.ReceivedAsync(sha256, cancellationToken);          // what the authority already has
        await using var rest = await source.OpenAsync(held, cancellationToken);
        await client.AppendAsync(sha256, held, rest, cancellationToken);
        await client.FinishAsync(sha256, cancellationToken);                       // the authority checks the hash
        return source.Length - held;
    }

    public Task<Stream> OpenDownloadAsync(string sha256, long offset, long size, CancellationToken cancellationToken = default) =>
        client.ReadAsync(sha256, offset, cancellationToken);
}

var files = await BsyncFileAttachments.OpenAsync(folder, metadata, new MyBlobTransport(client));
// or BsyncBrowserAttachments.OpenAsync(js, account, transport), BsyncAttachments.CreateAsync(bytes, metadata, locks, transport),
// new BsyncBlobTransferManager(metadata, cache, transport)
```

`BsyncAttachments.Transport` returns the transport; `BsyncAttachments.Transfer` is the HTTP transfer and throws
`InvalidOperationException` for any other transport, and `BsyncAttachmentOptions.Transfer` applies to HTTP only.

**What to run.** Drive `BsyncBlobTransferManager` (or `BsyncAttachments`) over your transport, as
`BlobTransferManagerTests.CustomTransport*`, `BlobRepairTests.CustomTransportRepairsCorruptContent` and
`AttachmentsFacadeTests.CustomTransportCarriesFilesBetweenDevices` do with an in-memory one: an upload, a download that
breaks part way and resumes from the partial, a credential wait, a missing object and a repair of corrupt content.

**Pitfalls.** Throw `BsyncTransportException` with a `StatusCode`: 401 or 403 (or the error code `unauthorized` /
`forbidden` without a status) waits for credentials until `ResumeCredentialWaitsAsync`, 404 or 410 fails the job as `not-found`,
413 (or `payload-too-large`) as `too-large`, anything else is retried with backoff, as are `IOException` and
`HttpRequestException`. Throw `BsyncBlobCorruptedException` when the authority discarded an upload whose bytes did not
match the hash. Never return more or fewer bytes than `size - offset`: the manager discards an overlong download and
retries a short one. Progress events and the HTTP transfer's options are the HTTP transfer's own; the manager records
`bsync.blob.bytes`, `bsync.blob.verified_bytes` and `bsync.blob.transfers` for every transport.
