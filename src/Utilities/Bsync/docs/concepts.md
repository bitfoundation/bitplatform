# Concepts

How Bsync replicates documents, what it guarantees, and the words the rest of the documentation uses. For a first app
see [getting started](getting-started.md); for operations and recipes see the [guide](guide.md); for the decisions
behind it see [architecture](engineering/architecture.md).

## What it guarantees today

Precisely, for the reference authority and the stores that pass the conformance suite (in-memory, SQLite,
IndexedDB; details and evidence in [architecture.md#invariants](engineering/architecture.md#invariants)):

- **Atomic local writes.** A write and its pending upload commit together and never wait for the network.
- **No lost local edits.** An acknowledgement, pull or conflict resolution never overwrites or marks clean
  a local edit made while the network call was in flight.
- **Retry-safe pushes.** Each write becomes an operation with a persisted id and immutable payload. If a
  response is lost, the same operation is resent and the server replays its original outcome.
- **Per-document optimistic concurrency.** The server accepts a write only if it was based on the current
  version; otherwise it returns a conflict for the client's handler.
- **Nothing overwritten by default.** A conflicting local change is kept as an unresolved conflict next to
  the server state until the app or user decides (or a policy you choose decides).
- **Atomic, monotone pull.** A page and its checkpoint commit together; older versions never replace newer
  ones.
- **Bounded, honest runs.** Batch and retry budgets are enforced, and `BsyncResult.IsComplete` says whether
  work remains.

- **All-or-nothing groups.** Changes written together with `WriteGroupAsync`/`SaveAllAsync` are applied by the
  server all together or not at all.

It does **not** provide cross-collection transactions, causal consistency, or offline execution for purely
server-rendered UI.

## How it works

A `BsyncEngine<TDocument>` replicates one collection between a local store and a server transport.
Entities implement `IBsyncEntity`:

```csharp
public interface IBsyncEntity
{
    string Id { get; set; }              // stable, globally unique key (e.g. GUIDv7 assigned on create)
    BsyncHlcTimestamp UpdatedAt { get; set; } // origin timestamp: when/where the current state was authored
    bool Deleted { get; set; }           // soft-delete flag so deletions replicate
}
```

Replication metadata lives in the store's `BsyncRecord<T>` envelope, not on the entity:

| Metadata | Meaning |
|---|---|
| `LocalRevision` | Incremented by every local write; decides whether an acknowledgement still applies. |
| `Pending` | The persisted operation (id, revision, base version, immutable payload) being sent. |
| `Base`, `BaseVersion` | Last confirmed server state and its server version (the concurrency token). |
| `Rejection` | Set when the server permanently rejected a revision; the record is parked until edited again. |
| `Conflict` | A local change kept after it conflicted with a newer server change: server state, local change, common ancestor, and the undecided local changes of earlier conflicts of the document (`Earlier`): an edit of the server view that conflicts again keeps both. |
| Checkpoint | Opaque server-issued feed position (per store). |

### Local writes

`WriteAsync` stores a copy of the document stamped with a fresh HLC timestamp and returns a
`BsyncLocalWriteReceipt`. `DeleteAsync` stores a tombstone. Both are atomic compare-and-transform operations
on the store and never wait for replication.

### Pull

`PullAsync` asks for changes after the stored checkpoint and applies each page together with its new
checkpoint in one atomic store update. Records with unconfirmed local changes keep their local state; the
newer server state is remembered and the divergence is resolved on push.

### Push

`PushAsync` drains the pending queue in batches. For each record it first persists an operation with a
new id, then sends it with the base version it was made against. Each operation gets its own outcome:

- **Accepted**: the record adopts the server version, unless it was edited again meanwhile, in which case
  the later edit stays pending on the new base.
- **Conflict**: the configured `IBsyncConflictHandler<T>` decides; by default the conflict is kept for a decision.
- **Rejected**: the record is parked with `BsyncRecord.Rejection` and does not block other records.
- **Retry later** or no outcome: the operation stays pending and is resent with the same id.

`SyncAsync` runs pull then push. Replication on one engine is single-flight.

### Conflict handlers

| Handler | Behaviour |
| --- | --- |
| `BsyncDeferConflictHandler<T>` | **Default.** Shows the server state and keeps the local change as an unresolved conflict. Nothing is lost. |
| `BsyncThreeWayMergeConflictHandler<T>` | Merges changes to different fields (JSON-level, AOT-safe) and pushes the result; same-field conflicts go to a fallback (`Defer` by default). |
| `BsyncClientWinsConflictHandler<T>` | Local change is re-pushed over the concurrent server change (the remote edit is lost). |
| `BsyncServerWinsConflictHandler<T>` | Server state wins; the conflicting local change is discarded. |
| `BsyncLastWriteWinsConflictHandler<T>` | The later *authoring* timestamp wins, independent of upload order. Depends on roughly synchronized clocks. |
| `BsyncDelegateConflictHandler<T>` | Wraps a function for custom merges. |

A handler receives copies of `RealMaster` (server current), `AssumedMaster` (the base of the local edit)
and `Fork` (latest local state) and returns `AcceptMaster()`, `KeepFork()`, `Resolve(merged)` or `Defer()`.
Handlers must be deterministic and side-effect free; they never run for a replayed outcome.

Kept conflicts survive restarts and are decided explicitly:

```csharp
foreach (var record in await engine.GetConflictsAsync())
{
    var (server, mine, ancestor) = (record.Conflict!.Server, record.Conflict.Local, record.Conflict.Base);
    var merge = ancestor is null ? null : BsyncThreeWayMerge.Merge(ancestor, mine, server, AppJsonContext.Default.Note);
    if (merge is { IsClean: true }) await engine.ResolveConflictAsync(record.Current.Id, merge.Merged);
    else await engine.DiscardConflictAsync(record.Current.Id);   // or show both versions to the user
}
```

Merge rules: members changed on one side win; different changes of the same member conflict (the server
value is kept and the JSON Pointer reported); objects merge per member, arrays and scalars are atomic, an
absent member differs from `null`, and delete versus edit is a conflict. Counters and sets are not merged
semantically.

## Groups: changes that belong together

```csharp
await engine.WriteGroupAsync([order, line1, line2]);          // or IBsyncCollection.SaveAllAsync
```

The group is committed locally at once, uploaded in one request, and applied all together or not at all. If one
change conflicts, the policy decides. A resolved change resends the group; a conflict kept for the user parks the
others until it is resolved. Only authorities that advertise `groups` receive grouped changes (both included
authorities do). See protocol §4.1.

## Observing changes

```csharp
using var subscription = engine.Observe(change =>
    Console.WriteLine($"{change.Kind}: {string.Join(", ", change.Ids)}"));
```

One callback per committed transaction, after the commit. Dispatch to your UI thread yourself.

## Hybrid Logical Clock

`BsyncHlcTimestamp(WallTime, Counter, Node)` is validated on construction (wall time ≤ 15 digits, counter ≤
999,999, ASCII node alphabet), so numeric order and the ordinal order of `Encode()` always agree.
`BsyncHybridLogicalClock` is thread-safe and strictly monotonic; counter overflow carries into wall time.
The engine seeds its clock from the store's high-water mark before its first write, so timestamps are not
reused after a restart. The server validates that timestamps are not too far in the future and never
re-stamps them.

## Server restores, access changes and retention

If the server is restored from a backup, it must start a new epoch and never reuse a version number.
Replicas then reset automatically: they keep pending edits and kept conflicts, pull a fresh snapshot, and
mark local records the restored server no longer has as `MissingAfterReset` (hidden, not deleted).

With read membership (in-memory, SQL Server and PostgreSQL authorities, ADR-015), each caller pulls only the documents it may
read, and a document that leaves its view arrives as a removal: clean copies leave the device, local drafts are kept
hidden. Nothing else resets:

```csharp
Readers = note => note.SharedWith,                              // computed at every write; a change is a new version
PrincipalKey = caller => caller.Principal.FindFirst("sub")?.Value,
```

Without membership, when what a user may see changes (revoked or granted access, a different filter), the authority's
`ScopeFingerprint` changes and the old checkpoint is refused with reason `scope-changed`; the replica
resnapshots and removes documents it may no longer see from the device (never from the server). Documents
with local changes or kept conflicts are never removed.

Tombstones and operation receipts can be purged on the server (`PurgeTombstones`, `PurgeReceipts`). A
replica offline for longer than the retention horizon resets (`expired`), and an edit based on a purged
document is rejected with `base-expired` rather than resurrecting it; writing it again recreates it. A new
document sent just before such an offline period, whose answer was lost, is parked with `outcome-unknown` instead of
being sent again (it may have been created and deleted meanwhile): retry it to create it again, or revert it.
`BsyncResult.ResetPerformed`, `MissingAfterReset` and `PurgedAfterReset` report what happened. See
`docs/protocol.md` §4 and §6.1.

To purge on a schedule, register the retention service; it purges what is older than the offline horizon in
every authority it is given, and refuses (at startup) a receipt horizon shorter than that horizon:

```csharp
builder.Services.AddSyncRetention(options =>
{
    options.MaxOfflineHorizon = TimeSpan.FromDays(45); // the default
    options.Targets.Add(authority);                    // or register authorities as IBsyncRetentionTarget
});
```

Replicas drop their own clean tombstones below the server's retention horizon (feature `retention`), so local
tombstones do not accumulate either.

## Wire protocol

The messages, JSON encoding (64-bit versions as digit strings, canonical HLC strings, opaque checkpoints)
and the rules for authorities and replicas are specified in [protocol.md](protocol.md),
with fixtures in `src/Utilities/Bsync/Tests/Bit.Bsync.Tests/Fixtures/protocol`. Add the protocol types for your document to a
`JsonSerializerContext` (`BsyncPullRequest`, `BsyncPullResult<T>`, `BsyncPushRequest<T>`, `BsyncPushResult<T>`). Give
documents a `[JsonExtensionData]` member so fields unknown to older clients are not erased.
