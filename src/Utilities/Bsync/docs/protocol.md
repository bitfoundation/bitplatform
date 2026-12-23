# Bsync replication protocol, version 1

- **Status:** Draft. Message semantics, JSON encoding and the HTTP binding (section 8) are implemented
  (`Bit.Bsync.Server.AspNetCore`, `BsyncHttpSyncTransport` in `Bsync`) by the in-memory reference authority and the
  PostgreSQL authority (`Bit.Bsync.Server.PostgreSql`), and checked by fixtures and by running the authority
  conformance suite in process, through the JSON encoding, over HTTP and on PostgreSQL. Release status:
  [README](../README.md#what-this-release-does-not-claim).
- **Fixtures:** [`fixtures/valid`](../Tests/Bit.Bsync.Tests/Fixtures/protocol/valid) must decode and re-encode to equivalent JSON;
  [`fixtures/invalid`](../Tests/Bit.Bsync.Tests/Fixtures/protocol/invalid) must be refused. `WireFormatTests` enforces both.
- **Conformance:** `BsyncLocalStoreConformance` and `BsyncAuthorityConformance` in the `Bit.Bsync.Testing` package
  ([`Bit.Bsync.Testing`](../Bit.Bsync.Testing)) are the executable form of sections 4–6.

The key words MUST, MUST NOT, SHOULD, SHOULD NOT and MAY are to be interpreted as described in RFC 2119
and RFC 8174 when, and only when, they appear in all capitals.

## 1. Roles and scope

- A **replica** holds a local copy of one collection for one scope and originates writes.
- The **authority** (server) owns the current state of every document, assigns versions, decides every
  write, and serves the change feed.
- A **collection** is a set of documents of one type, identified by id. Each message in this document is
  exchanged for exactly one collection and one scope; how they are named is part of the binding
  (section 8). The scope is derived by the binding from the authenticated caller, never from a message body
  (section 8, ADR-010); checkpoints are bound to it, and a changed scope is refused with reason `scope-changed`
  (section 6.1).

## 2. Data model

### 2.1 Documents

A document is a JSON object defined by the application. It MUST contain:

| Member | Type | Meaning |
|---|---|---|
| `id` | string | Document id (section 2.2). Immutable. |
| `updatedAt` | string | Origin timestamp (section 2.3) of the current state. |
| `deleted` | boolean | `true` for a tombstone. |

The member names above assume a camelCase naming policy; an application MAY use other names if every
peer uses the same serialization contract. Other members are application data.

A replica that writes a document it received MUST NOT drop members it does not understand; it SHOULD
preserve them (for example with `[JsonExtensionData]`) so that an older client cannot erase fields added
by a newer one (I17). Applications SHOULD encode decimal values and 64-bit integers as strings when
non-.NET peers participate.

### 2.2 Identifiers

Document ids and operation ids are strings of 1–256 UTF-16 code units, with no control characters and
no unpaired surrogates. They are compared ordinally (by UTF-16 code unit). Non-ASCII ids are valid.
Operation ids MUST be globally unique; replicas SHOULD use 128-bit random or time-ordered UUIDs.
Document ids are not secret: with read membership, writing to an id that exists but that the caller may not read
is answered `forbidden`, while an absent id is accepted, so a caller can tell the two apart. Applications that need
to hide which documents exist SHOULD use unguessable document ids (for example UUIDv7), not names or counters.

### 2.3 Origin timestamps

An origin timestamp is a Hybrid Logical Clock value encoded as
`{wallTime:D15}:{counter:D6}:{node}`, where `wallTime` is Unix milliseconds (0–999,999,999,999,999),
`counter` is 0–999,999 and `node` is empty or 1–64 characters from `[A-Za-z0-9._~-]`. Encoders MUST emit
exactly this form; decoders MUST reject anything else. Ordinal comparison of encodings equals timestamp
order.

The authoring replica stamps `updatedAt`. The authority MUST NOT change it. It is metadata for policies
such as last-write-wins, not a version or a cursor.

A state the authority writes itself (a server-originated change, a tombstone it publishes) carries a timestamp the
authority stamps, and it MUST be later than the timestamp of the state it replaces: a replica that identifies the
revision an edit was made on by its timestamp (a conditional save) must never take a new state for the one it read. An
authority that keeps a timestamp its application supplied keeps it only when it is later; otherwise, for example when
the application read the stored state, edited it and wrote it back with the timestamp it read, it stamps a later one.
The reference publishers (`IBsyncPublisher`) do so, and ignore the timestamp when they decide whether the content
changed at all. They do not keep a supplied timestamp further ahead of their clock than the skew they allow replicas
(§4, `clock-skew`): it counts as none, so one such value cannot move their clock, and every later state they stamp,
as far ahead.

### 2.4 Versions

Each committed state of a document has a **version**: a positive 64-bit integer. Versions of one document
strictly increase. Versions are encoded as JSON strings of ASCII digits without sign or leading zeros
(`"9007199254740993"`). Decoders MUST reject numbers, signs, leading zeros and values above 2^63−1.

### 2.5 Checkpoints

A checkpoint is an opaque JSON string issued by the authority, or `null` for the start of the feed.
Replicas MUST store and return it verbatim and MUST NOT parse or construct it.

## 3. Messages

### 3.1 Pull request

```json
{ "checkpoint": null, "limit": 100 }
```

| Member | Required | Meaning |
|---|---|---|
| `checkpoint` | yes | The replica's stored checkpoint, or `null`. |
| `limit` | yes | Maximum number of changes to return, ≥ 1. The authority MAY return fewer. |
| `features` | no | Response features the replica understands, for example `["removals"]`. Authorities ignore unknown values. |
| `replica` | no | A stable identifier of the replica: the same across sessions and across the engine instances that share its store (the reference engine sends its replica id, without the per-instance suffix its timestamps' node may carry). Servers MAY record which checkpoint each replica reached (an audit); they MUST NOT change the response because of it. |

### 3.2 Pull response

```json
{
  "changes": [ { "document": { ... }, "version": "42" } ],
  "checkpoint": "…",
  "hasMore": false
}
```

- `changes` contains at most `limit` entries and at most one entry per document id: the document's state
  at the page's position, with its version. Tombstones are included.
- `checkpoint` is the position after the page.
- `hasMore` is `true` when further changes are immediately available. If `hasMore` is `true`, the
  checkpoint MUST differ from the request's checkpoint.
- `features` (optional) lists optional protocol features the authority supports: `"groups"` (section 4.1),
  `"limits"`, `"server-time"`, `"retention"` and `"removals"` (below). Receivers ignore unknown features; an absent member means none.
- `limits` (optional, with feature `"limits"`) is `{ "maxOperationsPerPush": n, "maxPageSize": m }`, both integers
  ≥ 1. A replica SHOULD send at most `maxOperationsPerPush` operations per push and request at most `maxPageSize`
  changes per pull once it has seen them. Before the first pull it uses its own configuration.
- `serverTime` (optional, with feature `"server-time"`) is the server's time in Unix milliseconds, encoded like other
  64-bit values (section 2.4). A replica whose clock is ahead SHOULD correct the physical input of its HLC by the
  difference, without letting timestamps go backwards (ADR-017).
- `retentionHorizon` (optional, with feature `"retention"`) is the version at or below which the authority has purged
  tombstones (section 4), encoded like other 64-bit values; `0` or absent when nothing was purged. A replica MAY drop
  its own tombstones at or below it that have no local changes and no unresolved conflict.
- `removals` (optional, with feature `"removals"`, only when the request listed `"removals"`) lists ids of documents that
  left the caller's view within the page's range (ADR-015). An id appears at most once per page and never in both
  `changes` and `removals`; together they count against `limit`. A replica MUST remove clean copies (never deleting
  anything on the server) and MUST keep copies with local changes or unresolved conflicts, hidden. A hidden copy keeps no
  server state the caller can no longer read: reverting its local change hides it again instead of showing an earlier
  server state. A hidden copy is shown again when a later page brings the document back into view, also at the version
  the replica already knew (it came back unchanged, for example when a subscription is rejoined). An authority that would
  need a removal for a request without `"removals"` MUST answer `reset-required` with reason `scope-changed` instead.
  A snapshot read in several pages needs no removal for a document whose access was revoked before the snapshot began
  (the replica never got it); one revoked after an earlier page sent it does. So does one revoked after any checkpoint
  the authority issued, including one issued for an empty feed: the replica may since hold documents it wrote itself.
  A pull from the start (`checkpoint: null`) claims that the replica holds nothing, so a replica that pushed before its
  first pull holds documents of its own that its first snapshot does not account for: one revoked before that snapshot
  began gets no removal. A replica SHOULD therefore pull before its first push (the reference engine does: its push pulls
  first while its checkpoint is still the start and it has pending work). Removals come from read membership only
  (a revoked reader, a document that left a subscription). Other read rules of the authority (such as `CanRead` in the
  reference authorities) only filter: the authority cannot know whether a caller they refuse ever held the document,
  so it MUST NOT list such a document as a removal or answer `scope-changed` for it, since either would reveal a
  document the caller may never have seen. Such rules SHOULD NOT depend on content that changes; readability that
  follows the content belongs in the membership.

### 3.3 Push request

```json
{
  "operations": [
    { "operationId": "…", "documentId": "n1", "baseVersion": null, "document": { ... } }
  ]
}
```

| Member | Required | Meaning |
|---|---|---|
| `operationId` | yes | Id of this logical write (section 5). |
| `documentId` | yes | Equal to `document.id`. |
| `baseVersion` | yes, may be `null` | The version the write was based on; `null` if the replica believes the document is new. |
| `document` | yes | The complete new state (or tombstone). |
| `group` | no | Dependency group id (section 4.1). |
| `groupSize` | with `group` | The number of operations of that group in this request (a JSON number). |

A request MUST contain at most one operation per document id. Operations without a `group` are
**independent**: there is no batch atomicity, and the authority MAY accept some and not others.

A request MAY carry `features` (array of strings) naming what the replica understands in the response. With
`"removals"`, a write that removed the caller's own read access is answered `accepted` with `version` and without
`document`, and the replica drops its copy (A4); without it, such a write is answered `rejected` with `forbidden`.

### 3.4 Push response

```json
{ "outcomes": [ { "operationId": "…", "kind": "accepted", "version": "43", "document": { ... } } ] }
```

| Member | Present when | Meaning |
|---|---|---|
| `operationId` | always | The operation this outcome answers. |
| `kind` | always | `accepted`, `conflict`, `rejected` or `retry-later`. Decoders MUST reject other values and numbers. |
| `version` | `accepted`, `conflict` | The version after acceptance, or the current version on conflict. |
| `document` | `accepted`, `conflict` | The authoritative state after acceptance, or the current state on conflict. Absent from an `accepted` outcome only when the request sent `"removals"` and the write removed the caller's read access. |
| `errorCode` | `rejected`, `retry-later` | Machine-readable reason (section 7), at most 256 UTF-16 code units. An authority answers `server-error` for application code that gives a longer one. |
| `message` | optional | Human-readable detail. Not localized. |
| `arguments` | optional | An object of string values that complete `errorCode` for a UI, for example `{ "max": "200" }`. Keys are chosen by the authority and stable like codes. A replayed outcome carries the same arguments. Replicas that do not know the member ignore it. |
| `duplicate` | optional, default `false` | `true` when the authority is replaying a stored outcome. |

## 4. Authority rules (push)

For each operation, in request order, the authority MUST:

1. Reject with `invalid` an operation whose ids are invalid, whose `documentId` differs from
   `document.id`, whose `baseVersion` is not `null` and < 1, or whose document already has an operation in
   the same request.
2. If a receipt exists for `operationId`: if the stored request fingerprint (document id, base version, `group`,
   `groupSize` and canonical document, section 4.2) is equal, return the stored outcome with `duplicate: true` and change nothing;
   otherwise reject with `operation-id-reused` and change nothing.
3. Reject with `clock-skew` if `document.updatedAt` is more than the configured skew ahead of authority
   time.
4. Apply authorization and application validation; reject with their error code if refused. With read
   membership, a caller that may not read an existing document is rejected with `forbidden` before anything
   else about the document or the operation is checked, so the answer carries no other information (A5). The
   reference authorities check, in order: retention horizon, membership, the stored document
   (`invalid-document`), write authorization, a change of readers, validation.
5. **Conditional write.** If the document exists and `baseVersion` differs from its current version
   (including `null` against an existing document), return `conflict` with the current state and version.
   Otherwise commit the document with a new version.
6. Store a receipt with the outcome of steps 3–5 in the same transaction as any write (I04). Rejections
   in steps 1–2 are not stored.

Steps 5 and 6 MUST be atomic with respect to concurrent operations on the same document (I05).

If the document does not exist, step 5 accepts the write whatever its `baseVersion`, with one exception: if
the authority has purged tombstones up to a **retention horizon** and `baseVersion` is at or below it, the
document may have been deleted and purged, so the write is rejected with `base-expired` instead of
resurrecting it. A replica that receives `base-expired` forgets its base; writing the document again
(`baseVersion: null`) recreates it explicitly. After a restore, a replica may hold a pending edit based on
state the restore lost; accepting it preserves that edit. This is safe only because of the version rule in
section 6.1: a base version can never accidentally equal the version of a different state.

Receipts SHOULD be retained at least as long as a replica may resend the operation. An authority MAY expire
receipts of accepted operations. A replay after its receipt expired is then decided by step 5: the accepted
write changed the version, so the replay's base no longer matches and the answer is `conflict`. The
operation is never applied twice. While the document still holds that write, the conflict carries the operation's own
`updatedAt` and content, and the replica takes it as the acceptance (section 5); once another write followed, the
replica cannot tell whether its write was applied, and its conflict policy is told so (section 5).

The request fingerprint covers the operation as the replica sent it: document id, base version, `group`, `groupSize`
and the document's JSON as received, in a canonical form that does not depend on the authority's own document type or
serializer. A replica resends exactly the bytes of the first attempt (section 5), so an authority whose types or
serialization changed between two attempts still recognizes the resend and replays its receipt instead of answering
`operation-id-reused`.

### 4.1 Dependency groups

Operations that carry the same `group` form a **dependency group**. They are applied all together or not at
all. An authority that supports groups advertises `"groups"` in pull responses (section 3.2), and a replica
MUST NOT send `group` to an authority that does not. An older authority would ignore the member and apply
the operations independently.

The authority MUST:

1. Reject every operation of the group with `invalid` if the group id is not a valid identifier, if the number
   of operations carrying the group in the request differs from any member's `groupSize`, or if a member is
   malformed. Such rejections store no receipt.
2. Decide every member as in section 4 (replaying stored receipts), without committing anything yet.
3. If every member would be accepted (or replays an acceptance), commit all of them, with their receipts,
   atomically.
4. Otherwise commit none of them. A member that was decided `conflict` or `rejected` keeps that outcome, and its
   receipt is stored. Every other member gets `retry-later` with `errorCode` `group-aborted` and **no** receipt:
   it was not decided, and a resend with the same operation id is decided afresh.

The operation fingerprint (section 4.2) includes `group` and `groupSize`.

Replica rules:

- All members of a group are sent in one request, even if that exceeds the replica's batch size.
- A member answered `group-aborted` stays pending unchanged.
- A response that lacks the outcome of any member applies nothing of the group: every member stays pending, as if
  no response came, and the group is resent later with its original operations (ids, base versions, payloads and
  `groupSize`), so the authority's receipts answer it. Acknowledging the members that got an outcome would resend
  the others as a smaller group under new ids, which no receipt recognizes.
- When a member conflicts:
  - If the conflict policy produces a new change, the group is resent with it.
  - If the conflict is kept for the user, settled with the server state, or rejected, the other members are
    parked locally with `group-failed`. The decision and the parking are committed in one local transaction, so a
    restart never finds the other members pending without the failed one.
  - Resolving or retrying that member releases them.
- A document written in a new group while its change in an earlier group is unconfirmed keeps the earlier
  dependency: the replica merges the two groups into one. Imported local work (moving it to a new store) is imported
  per group, whole or not at all.
- If the group's membership changes before it is sent, the replica replaces the members' pending operations
  with new ones. This is safe: an operation that may already have been applied carries a base version that no
  longer matches, so its replacement conflicts rather than applying twice.

### 4.2 Request fingerprints

A receipt identifies the request it answered by a fingerprint over the operation **as the authority received it**, not
over the authority's own re-serialization of it: a resend carries the replica's same JSON, so it still matches its receipt
after the server's document type, serializer or schema projections (C5) changed between the two attempts. The reference
authorities compute it this way:

- The document part is the **canonical JSON** of the `document` value the request carried (before any schema
  projection). An operation that did not come over HTTP (an in-process call) uses the document serialized with the
  authority's JSON metadata instead (the in-memory server configured without JSON metadata hashes the text of its
  `Fingerprint` option there). Canonical JSON is the value with no insignificant whitespace; object members ordered
  by name, comparing the unescaped names as UTF-16 code units, members with the same name keeping their order; strings
  escaping only `"`, `\` and the characters below U+0020 (as `\b`, `\t`, `\n`, `\f`, `\r`, otherwise `\u00xx` in lower
  case) and writing every other character as UTF-8; numbers, `true`, `false` and `null` exactly as written. Member order,
  whitespace and escaping are where serializers differ for the same content, so the form ignores them; a number keeps
  its text, since a resend repeats it (`1.0` and `1` are different requests). A string or member name that is not valid
  UTF-16 once unescaped (an escaped lone surrogate such as `\ud800`) keeps its text as written, escapes included, and
  such a name is ordered by that text. The request is read as the authority's serializer reads it (its depth limit,
  comments and trailing commas), so a request the serializer accepts is not refused for its canonical form, and the
  canonical form is computed only once the request passed the checks of its size and operation count. The depth limit
  is capped at 1000 levels (2 more in a batch), the depth `Utf8JsonWriter` writes by default and so the deepest document
  the server can store and serve: a deeper request is `400 invalid-request` however high the serializer's `MaxDepth`.
  The canonical form is written without recursion, so no depth overflows the stack. The reference
  authorities cannot store content that keeps such a lone surrogate as raw JSON (their serializers cannot write it back)
  and reject its operation with `invalid`; the rest of the request goes on.
- The fingerprint is SHA-256 over the UTF-8 of `{n}:{documentId}|{baseVersion}|{group}|{groupSize}|` followed by the
  canonical JSON, where `n` is the length of `documentId` in UTF-16 code units, `baseVersion` and `group` are empty when
  absent and `groupSize` is `0` when absent. It is stored as `2:` followed by the first 62 lower-case hex digits of the
  digest (64 characters). The `2:` marks the format: receipts stored before it hold 64 upper-case hex digits of the same
  digest taken over the authority's own serialization, and the database authorities still compare such a receipt that way
  until it expires.

A resend whose own JSON changed (a replica that changed its document type while the operation was pending) no longer
matches and is answered `operation-id-reused` (section 5).

## 5. Replica rules (push)

- A replica MUST persist an operation (id, base version, exact payload) before sending it, and MUST resend
  exactly the same operation until it receives a final outcome (`accepted`, `conflict`, `rejected`). Nothing
  rewrites a persisted payload, not even a schema upgrade of stored documents: an upgrade applies to operations
  prepared after it.
- A transport failure, cancellation, timeout, `retry-later` outcome or missing outcome means the result is
  unknown; the operation MUST be kept and resent later with the same id.
- A replica MUST refuse (and apply nothing from) a response that contains an outcome for an operation it
  did not send, two outcomes for one operation, an unknown `kind`, or an `accepted`/`conflict` outcome
  without a document and version for the right document id.
- On `accepted`, the replica adopts the returned version as its base. Its local state becomes clean only
  if no later local edit exists; a later edit stays pending on the new base (I02).
- On `conflict`, the replica resolves with its policy using the returned state and version as the new base. A
  conflict whose state carries the operation's own `updatedAt` (the authority never changes origin timestamps; a
  reference authority's write handler is told to keep it in its canonical document) is the
  operation's own write, applied by an earlier attempt whose receipt is gone or did not match: the replica treats it as
  `accepted` with that version and state, so a merge never applies the write to itself (a counter would count its
  increment twice). The timestamp proves it when the node that issued it belongs to one clock instance (the reference
  replica stamps with its node id plus a random suffix per engine instance), even when the authority stored adjusted
  content (a write handler's canonical document, a newer document type that added members). Writers sharing one node
  may issue the same timestamp for different content: for such a node the operation's content must match too, and a
  replica that cannot compare contents runs its policy instead.
- A conflict for an operation that was sent before (a resend after a lost answer) that is not the operation's own
  write leaves open whether an earlier attempt was applied and later writes followed. The replica's policy is told
  so, and MUST NOT apply a change that is not idempotent (such as adding a counter's local increment) again; the
  reference merge keeps such a conflict for a decision instead. "Sent before" covers every operation of the same
  unconfirmed change: the reference replica persists the mark with the operation, before the first attempt, and keeps
  it when the operation is replaced (section 4.1) or released after parking, until the change settles. An operation
  that never left (its group was not sent complete) or whose first attempt was rejected (also locally, as too large
  even on its own) was not applied: it leaves no mark.
- A create (`baseVersion: null`) that was sent before MUST NOT be resent once the authority's history may have moved
  past the point where it was sent: the authority cannot tell such a resend from a new document. If its receipt expired
  and another replica deleted the document and the tombstone was purged since, it would bring the deleted document back
  (an update or deletion is protected by `base-expired`, section 4; a create has no base). The replica learns it from a
  pull answered after the lost attempt: a reset other than `epoch` (for example `expired`, the retention horizon passed
  its checkpoint), or a deletion of that document the replica pulled while the create waited, at a version at or below
  the retention horizon (section 3.2), so its tombstone may be purged. A live state pulled meanwhile is no reason: the
  document exists, and the authority answers the resend with a conflict. It then parks the change locally with
  `outcome-unknown` for a decision: retrying it creates the document again deliberately, reverting discards it. The
  reference replica pulls before it resends such a create (a full sync pulls first anyway). After an `epoch` reset (a
  restore), the restored history's receipts and documents decide the resend of a create first sent in the generation
  the restore ended as usual, and a create the restore lost is uploaded again (section 6.1); a create sent before an
  earlier reset of another kind, or already parked, stays parked. A parked create stays parked after a later local edit
  or deletion (the edit is stored locally and the record stays listed as rejected) until it is retried or reverted: an
  edit is no decision to create the document again. A purge between the pull and the push of one run is not detected;
  retention measured in days makes that window negligible.
- On `rejected`, the replica parks the record and MUST NOT resend it until a new local edit exists (I19).
  Two codes are exceptions. `base-expired` parks the record even when a later local edit exists, because that
  edit was made on the purged state too; recreating the document stays an explicit choice. (The replica-side
  `outcome-unknown` is not released by a new edit either, as described above.) `operation-id-reused`
  means the resent operation was serialized differently from the first attempt (the replica's document type changed
  between them, or, for an in-process authority, the server's; section 4.2): the replica resends the same operation (payload, base version, group) under a new id,
  so a first attempt that was applied makes it a conflict with the operation's own write, taken as `accepted`,
  rather than a second write. A later local edit is then sent on the confirmed state. The record is not parked and
  the other members of its group are not failed.
- Unsent local edits of one document coalesce into one operation. Once persisted, an operation is
  immutable.

## 6. Feed rules (pull)

- Every checkpoint MUST denote a committed, gap-free prefix of the feed: no change that commits later may
  appear at or before an already-issued checkpoint (I06).
- A replica MUST apply a page's changes and store its checkpoint atomically (I03), MUST refuse a page with
  duplicate document ids or more than `limit` changes, and MUST refuse a page with `hasMore: true` that
  does not advance the checkpoint.
- A replica MUST NOT replace a state with an equal or lower version (I09).
- A replica with unconfirmed local changes to a document keeps its local state and base, and remembers the
  newer server state, which it adopts if its own change later settles on an older version.
- A checkpoint issued by a different authority history (epoch) MUST be refused with a reset requirement.

### 6.1 Epochs, restores and reset

Authority rules:

- The authority MUST start a new epoch whenever part of its history may have been lost (restore from a
  backup, failover to a lagging replica, manual repair). Checkpoints from an older epoch MUST be refused with
  `reset-required`.
- The authority MUST NOT issue a version it may already have issued for a different state, in any epoch.
  After a restore it MUST continue above the highest version the lost history may have issued (for example
  by advancing the sequence by a safety margin or embedding the epoch in the version). Operation receipts
  restored from the backup MUST be kept. The new epoch does not make a reused version harmless: a replica's
  pending change keeps its base version across the reset, so the authority would take a change made on the lost
  state as based on whatever state now has that version, and accept it without a conflict.

A checkpoint MUST also be refused with `reset-required` when what the caller may see changed since it was
issued (permissions, filter; reason `scope-changed`), or when it is older than the retention horizon (reason
`expired`). A checkpoint is older than the horizon only when tombstones the replica may still need were purged: the
pages of a snapshot from the start stay valid however old their documents are, since what was purged before the snapshot
began cannot be a delete of anything it brought (the reference authorities record that horizon in the checkpoint). This
holds for every issued checkpoint, including one issued for an empty feed: the replica may since hold documents it wrote
itself, so a purge past it is `expired` too. Only a pull from the start (no checkpoint) needs no tombstones. The
reason tells the replica what to do with records the new snapshot does not contain:

| Reason | Meaning | Records absent from the new snapshot |
|---|---|---|
| `epoch` (also when absent or unknown) | The history changed (restore, failover). | Hidden and kept (**missing after reset**). |
| `scope-changed` | The caller's visible set changed. | Removed from the device (never deleted on the server). |
| `expired` | Retention removed history the replica needs. | Removed from the device. |

Replica rules, when a pull is refused with `reset-required` and the stored checkpoint is not the start:

1. Atomically increment the replica **generation**, set the checkpoint to the start and enter resnapshot
   mode. Records, pending operations and rejections are not modified.
2. Pull from the start. Versions are compared only within one generation: a change for a record last
   confirmed in an older generation replaces a clean record even if its version is lower. Records with
   unconfirmed local changes keep their state; the server state is remembered as observed.
3. When the snapshot completes, every clean record not confirmed in the new generation is marked **missing
   after reset** (hidden from queries, kept for inspection, not propagated as a deletion) or, for
   `scope-changed` and `expired`, removed. A record with unconfirmed local changes or an unresolved conflict is
   never removed; it is marked missing instead. A later pull or local write of the same id clears the mark.
   Then leave resnapshot mode.
4. Pending operations are resent unchanged (same id and payload). The authority replays a receipt it still
   has, accepts the write if the document no longer exists, and otherwise answers with a conflict unless
   the base version names its current state.
5. A local change that the replica discards (reverts) returns the record to the server state of the new generation:
   the state the snapshot brought, even when its version is lower than that of the base the change was made on (the
   restore lost that base), or, when the completed snapshot did not contain the document, nothing (the record is
   marked missing). It never returns to a base from the old history, also when the record was marked missing and then
   edited again, and when the reset completed while the revert was being made.

Each step commits atomically; after a crash the replica resumes in resnapshot mode from its last committed
checkpoint and repeats the sweep, which is idempotent. A reset required while the checkpoint is already the
start is an error and is not retried.

## 7. Error codes

| Code | Where | Meaning | Replica action |
|---|---|---|---|
| `invalid` | outcome | Malformed operation. | Park; fix the application. |
| `operation-id-reused` | outcome | Same id, different request. | Resend the same operation under a new id (section 5). |
| `clock-skew` | outcome | Origin timestamp too far in the future. | Park until a new edit with a correct clock. |
| `forbidden` | outcome | Not authorized for this write. | Park. |
| (accepted, no `document`) | outcome | With `features: ["removals"]` in the push request: the write committed but removed the caller's read access (A4). | Drop the clean copy; hide a later local edit. |
| `server-error` | outcome | The server's application code failed on this operation; retrying it fails the same way. | Park; retry after the server is fixed. |
| `invalid-document` | outcome | The server cannot read its stored version of the document. | Park. |
| `unavailable` | outcome (`retry-later`) | Temporarily unable to decide. | Resend later. |
| `base-expired` | outcome | The base version is at or below the retention horizon and the document no longer exists. | Park; forget the base, so a new edit recreates the document (section 4). |
| `group-aborted` | outcome (`retry-later`) | Another member of the same dependency group was not accepted. | Keep pending; resend with the group (section 4.1). |
| `group-failed` | replica only | Another member of the group was kept as a conflict or rejected. | Park until that member is resolved or retried. |
| `outcome-unknown` | replica only | A create sent before without an answer, and the authority's history moved past it since (section 5). | Park; retrying creates the document again, reverting discards it. |
| `groups-unsupported` | replica only | The authority does not advertise `groups`. | Park; never send the group piecemeal. |
| `account-switched` | replica only | The reference client did not send a request of an account that is no longer the signed-in one (I24); never a server answer. | Stop replicating that account; keep its replica, pending work and subscriptions for its next sign-in. Never treat it as `forbidden`. |
| `reset-required` | request error | Checkpoint unusable; `reason` is `epoch`, `scope-changed` or `expired`. | Reset (section 6.1). |
| `upgrade-required` | request error | Unsupported protocol or schema version. | Stop syncing; upgrade. |
| `payload-too-large` | request error | Request over limits. | Use smaller batches. |
| `payload-too-large` | outcome | The document is larger than the authority accepts (P2). | Park; make the document smaller. |
| `rate-limited` | request error | Too many requests. | Wait (`Retry-After`). |
| `unauthorized` | request error | Missing or expired credentials. | Renew credentials. |

## 8. HTTP binding

- `POST {base}/collections/{collection}/pull` with a pull request body; `POST {base}/collections/{collection}/push`
  with a push request body; `application/json; charset=utf-8`.
- Headers `Bsync-Protocol: 1` and `Bsync-Schema: {application schema id}` on every request.
- `Content-Type: application/json` is required (`415` otherwise).
- Request errors use RFC 9457 `application/problem+json` with a `code` member from section 7. Status codes:
  `400` `invalid-request` and `upgrade-required`, `401` `unauthorized`, `403` `forbidden`, `409`
  `reset-required`, `413` `payload-too-large`, `429` `rate-limited`, `503` `unavailable` (with
  `Retry-After` when known). Clients act on `code`; the status is informative. A `reset-required` problem
  carries a `reason` member (section 6.1); clients treat an absent or unknown reason as `epoch`.
- A missing `Bsync-Protocol` header is `invalid-request`; an unsupported protocol or schema is
  `upgrade-required`. Both are refused before the body is read.
- The body size limit is enforced while reading, independently of `Content-Length`.
- Responses carry `Cache-Control: no-store`.
- **Hints (optional).** `GET {base}/collections/{collection}/hints` with the same headers returns
  `text/event-stream`. The server sends `event: resync` once when the stream opens and again after commits in
  the caller's scope, plus comment lines as keep-alives (the reference server every `BsyncEndpointOptions.HintKeepAlive`,
  15 seconds by default). Events carry no document ids or data; a client that
  receives one pulls. Hints are best effort: clients MUST NOT rely on them for correctness and MUST keep
  reconciling on their own schedule (I13). A server without hints answers `404`. A server MAY end a stream at any time
  (the reference server does after `MaxHintStreamLifetime`, one hour by default, so the reconnect is authorized again,
  when the caller's credentials expire, and when the caller no longer resolves to the stream's scope); clients
  reconnect with backoff, and the new stream's initial `resync` covers anything committed in between. A server MAY
  refuse a stream with `429` `rate-limited` and `Retry-After` when the caller already holds too many (the reference
  server allows `MaxStreamsPerCaller`, 32, per scope and user, hint and page streams together; a caller that names no
  user counts by its remote address, and one without that either by its connection).
  A server MAY wake a stream only on commits that could change what its caller reads (the reference server does with
  read membership); it then MUST also wake it on commits it cannot attribute.
  This and the other streams below are Server-Sent Events as the HTML specification defines them: a blank line ends an
  event, lines starting with `:` are comments, a field value loses one leading space, and the `data:` lines of one event
  are joined with a line feed (`\n`). Servers MAY split an event's data over several `data:` lines; clients MUST join
  them. The reference server writes each event's data on one line.
- Service workers MUST NOT proxy sync requests. In particular, a proxied hint stream keeps the old worker busy,
  and some browsers then never let a new version take over.
- Limits (maximum operations per push, maximum page size) are advertised in every pull response (`limits`,
  section 3.2) and enforced with `payload-too-large`. The maximum body size is enforced but not advertised.
- Scope and principal are taken from the authenticated request, never from the body (ADR-010). Servers refuse
  unauthenticated callers with `401` `unauthorized` unless they explicitly serve public data.
- **Pull batches (optional, feature `pull-batch`).** A server that maps several collections as one group
  advertises `pull-batch` (and `hints-multiplex`) in their pull responses and accepts
  `POST {base}/pull` with `{ "collections": { "{collection}": {pull request}, ... } }`. It answers `200` with
  `{ "results": { "{collection}": { "status": 200, "result": {pull response} } | { "status": n, "problem": {problem} } } }`:
  each collection is pulled exactly as its own endpoint would, with the same status codes and problem members, and one
  collection's failure does not affect the others. Authentication, headers and body limits apply to the batch request
  as a whole. Clients send a collection at most once per batch and use batches only after the feature was advertised;
  a server without it answers `404`, and clients then pull per collection. A batch that names a collection twice, or
  has more parts than the server maps collections, is refused as a whole with `400` `invalid-request`. Servers MAY pull
  a bounded number of parts at a time and stream the parts in request order.
- **Schema projection (optional).** A server MAY serve clients of an older `Bsync-Schema` by converting documents: it
  brings documents of push requests up to its current shape (keeping stored members the client does not send) and
  documents of pull responses and push outcomes down to the client's shape. Such clients see only their shape; batches
  are not offered to them (`404`), so they send per collection.
- **Push batches (optional, feature `push-batch`).** The same for pushes: `POST {base}/push` with
  `{ "collections": { "{collection}": {push request}, ... } }` answered with `{ "results": { "{collection}": { "status": 200,
  "result": {push response} } | { "status": n, "problem": {problem} } } }`. Each collection's operations are decided
  exactly as by its own endpoint, with receipts and replays as usual; there is no atomicity across collections, and a
  lost batch response is recovered by resending the same operations. The same naming and size rules apply.
- **Sync rules (optional, feature `rules`).** A collection may replicate by server-defined rules instead of whole
  scopes. A pull request then names a `subscription` (`{ "rule": name, "parameter": value | null }`), the replica's other
  subscriptions in `also`, and optionally `"leaving": true`. The server authorizes every subscription from the
  authenticated caller (a parameterized rule asks the application; a caller-bound rule takes its parameter from the
  caller, and a sent parameter must equal it) and answers an unauthorized one with `403` `forbidden`; unauthorized
  entries of `also` are ignored. A subscription named twice counts once; a server MAY bound how many distinct
  subscriptions `also` names and answer more with `400` `invalid-request` rather than ignore some, since a subscription
  left out could not keep a document it holds (the reference server accepts 256, since it authorizes each one at every
  pull; the reference client holds at most 256 subscriptions per collection, so even a pull that leaves one, which names
  all the others in `also`, stays within it). The checkpoint is a position in that subscription's view and is bound to it.
  A document that leaves the subscription is a removal unless a subscription in `also` still holds it. A leaving pull sends the
  subscription's last checkpoint (the start if it never pulled) and continues from the checkpoints it returns; it reads
  the subscription from the beginning and returns no changes and, as removals, the documents that are or were in the
  subscription and that no subscription in `also` holds, so a document that left it while the replica was away goes
  too. A leaving pull whose checkpoint is older than the retention horizon is refused with `reset-required` (`expired`),
  and one the server refuses with `forbidden` after the subscription brought documents makes the replica reset
  (`scope-changed`): the snapshot then evicts them. It requires `removals`. A pull without a subscription returns an empty page. Writes and direct reads require that the
  caller may hold at least one subscription of the stored document, and a write must leave the document in at least one
  such subscription (`forbidden` otherwise). Clients keep one checkpoint per subscription; the reference client stores
  them inside its single checkpoint.
- **Hint subscriptions (optional, feature `hint-subscriptions`).** A server that advertises it in the pull responses of
  a collection with `rules` lets a hint stream name the subscriptions its replica holds, so a commit wakes the stream
  only when it touched one of their buckets. `GET {base}/collections/{collection}/hints?subscriptions=[...]` names them as
  a JSON array of subscription objects (`{ "rule": name, "parameter": value | null }`, the shape of `subscription`),
  percent-encoded; the multiplexed `GET {base}/hints?collections=a,b&subscriptions={...}` takes a JSON object whose
  members are collection names and whose values are such arrays; on the live page stream each collection's pull request
  names them in `subscription` (unless `leaving`) and `also`. The server authorizes every subscription as a pull
  authorizes `also` and ignores those the caller may not hold; an empty list wakes the stream only on commits the server
  cannot attribute. A value that is not such JSON is `400` `invalid-request`. A `GET` hint request names at most 64
  subscriptions in all (on the multiplexed route, summed over its collections); servers answer more with `400`
  `invalid-request`. Clients keep the percent-encoded value within 6 KiB, so the request line stays inside the 8 KiB
  that servers and proxies commonly accept, and a client whose subscriptions exceed either limit names none. On the page
  stream, whose pull requests travel in the body, the server bounds what it authorizes at every wake itself: the
  reference server counts each collection's distinct subscriptions, in request order, against 64 in all, and listens for
  a collection whose subscriptions do not fit as for one that names none. A stream that names none (a client without the
  feature, a collection named with `null` on the page stream, a client above the limits) wakes on every commit of the
  caller's scope, as before: its caller learns when anyone in the scope wrote, though never what. A server MAY instead
  treat a stream of a collection with `rules` that names none as one that names an empty list (the reference server's
  `RequireHintSubscriptions`, off by default because clients without the feature then hear almost no hints and sync on
  their interval). The reference server resolves the subscriptions again at a wake and ends the stream, sending
  nothing, when the caller may no longer hold one of them (or may now hold one it was refused); the client reconnects,
  and its next pull of a lost subscription is `forbidden`. It re-checks a stream at most once a second: a wake sooner
  than that waits, coalescing the commits meanwhile, and is checked before anything is sent. Clients send the parameter
  only after the feature was advertised (servers without it would ignore it), and reopen the stream when the
  subscriptions they name change, and only then: a reopened stream announces every collection once, so every replica
  on it resyncs.
- **Live page stream (optional, feature `pull-stream`).** A grouped server also accepts `POST {base}/stream` with
  `{ "collections": { "{collection}": {pull request} | null, ... } }` (same headers, naming and size rules as a batch)
  and answers `200` `text/event-stream` on one connection for all named collections. For a collection with a request,
  `event: page` carries `data: { "collection": name, "since": checkpoint, "result": {pull response} }`: the server pulls
  that request when the stream opens and again after every commit in the caller's scope (with `hint-subscriptions`, every
  commit to the buckets of the request's subscriptions), each time continuing from the
  previous page's checkpoint (several pages in a row while `hasMore`, a bounded number before it serves the other
  collections). `since` is the checkpoint the page was pulled from, so a page answers exactly the pull request that
  names it. A collection named with `null` gets `event: hint` with its name as data, and so MAY a collection whose
  request is larger than the server keeps for a stream (the reference server keeps up to 64 KiB of JSON per collection). A part whose pull fails gets
  `event: problem` with `{ "collection", "status", "problem" }` and hints from then on; the client meets the same answer
  when it pulls. Keep-alives and stream lifetime are as for hints. Each pull is the collection's own (validation,
  audit, limits, codes). Clients answer a pull from a delivered page only when the page's request equals theirs;
  otherwise they pull as usual, and pages they did not use are dropped. Pages are an optimisation of hints: clients
  keep reconciling on their own (I13), and a server without the feature answers `404`, after which clients use hint
  streams. Clients of a projected schema are not offered it.
- **Blobs (optional).** Content named by documents (attachments) is transferred beside the protocol, under its own
  prefix (`{blobs}`, by default `{base}/blobs`), with the same authentication and scope. `{sha256}` is 64 lowercase
  hexadecimal characters; anything else is `400`. Responses are JSON `{ "received": n, "complete": bool }`, plus an
  optional `uploadUrl`, with `Cache-Control: no-store` and `X-Content-Type-Options: nosniff`; refusals with a code use
  `application/problem+json`. Clients send `Bsync-Protocol: 1` on every blob request to the server except a plain
  `GET {blobs}/{sha256}`, which may be redirected to an object store. A server MAY require the header (then a request
  without it is `400`); another value is `400` `upgrade-required`. Clients of 0.5.0 and earlier send no header.
  - `POST {blobs}/{sha256}/uploads?size=n` starts or resumes an upload: `complete: true` when the caller's scope
    already holds the content, else how many bytes the server holds. When the server's store offers it and nothing is
    held yet, `uploadUrl` is a short-lived absolute URL to which the client MAY send the whole content in one `PUT`
    (without the sync credentials) instead of chunks; clients that ignore it upload in chunks. `413`
    `blob-too-large` above the server's limit. `429` `blob-uploads-exceeded` (with `Retry-After`) when the caller's
    scope already holds as many unfinished uploads, or as many bytes in them, as the server allows; clients retry later.
  - `PUT {blobs}/{sha256}/uploads/{offset}` appends the body if the server holds exactly `offset` bytes, else `409`
    with the real `received`. Bytes that arrive before a connection drops are kept. `413` `blob-too-large` or
    `blob-quota-exceeded` when the upload would grow beyond the server's limit or the scope's quota (asked with the
    size the upload reaches with the chunk, before storing any of it); `429` `blob-uploads-exceeded` as for a start.
  - `POST {blobs}/{sha256}/uploads/finish` verifies the hash of what was received (in chunks or at `uploadUrl`) and
    records that the caller's scope holds the content: `complete: true`. A mismatch discards the upload: `422`
    `blob-hash-mismatch`; so does a `413` (`blob-too-large`, `blob-quota-exceeded`). Repeating a finish is
    harmless, including after a fault between verification and recording.
    When the server holds nothing for the upload any more, it answers `complete: false, received: 0` and the client
    uploads again. The object is stored once per hash, whichever scopes upload it.
  - `GET {blobs}/{sha256}` returns the content with range support and `Content-Disposition: attachment`, or a temporary
    redirect to a presigned URL that serves it (also with ranges). A caller who may not read it gets `404`, whether or
    not the content exists.

## 9. Versioning

This is protocol version 1. A change that alters the meaning of an existing member or adds a required
member requires a new version. Adding optional response members is compatible; receivers MUST ignore
unknown envelope members.
