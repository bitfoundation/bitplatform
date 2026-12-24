// Bsync IndexedDB store: a deliberately small bridge. All protocol logic stays in .NET.
//
// Layout (schema version 6), one database per account namespace:
//   records: keyPath ["collection", "id"]; values carry serialized documents as strings and every 64-bit
//            number as a decimal string (JavaScript numbers lose precision above 2^53).
//            Sparse index keys (present only when the record qualifies):
//              pendingKey [collection, updatedAt, id]   dirty and not rejected (push queue order)
//              dirtyKey   [collection, id]              dirty (count)
//              staleKey   [collection, id]              clean and not missing (resnapshot sweep)
//              visibleKey [collection, id]              not missing (queries)
//              liveKey    [collection, id]              not missing and not deleted (queries)
//              conflictKey [collection, id]             an unresolved conflict is kept (schema 2)
//              ixKeys      [[collection, name, key, id], ...] declared secondary indexes (schema 4, ADR-018; one
//                          multiEntry index serves them all). Keys are computed in .NET (record.indexKeys) and kept
//                          only for live, visible records, and only while meta [collection, "indexes"] names the
//                          writer's index set; a writer with another set stores "!" there and queries fall back.
//            baseSame, payloadSame, observedSame (schema 5, P10): the field equals `current` and is not stored again.
//            conflictEarlier, sentGeneration, confirmedRevision (schema 6): plain record fields (no index).
//   meta:    keyPath ["collection", "key"]
//            ["", "deleted:<collection>"] changes each time the collection's replica is deleted (deleteCollection);
//            a handle refuses to write a collection whose mark changed since it opened (another tab deleted it).
//
// Writes are optimistic: .NET reads records with their write stamps, computes new states, and commits in
// one readwrite transaction that aborts if any stamp changed. No transaction spans a .NET await.

const SCHEMA_VERSION = 6;
const databases = new Map();
let nextHandle = 1;

function fail(code: any, message: any) {
  const error = new Error(`Bsync:${code}:${message}`);
  error.name = "BsyncStoreError";
  return error;
}

function classify(error: any) {
  if (error && typeof error.message === "string" && error.message.startsWith("Bsync:")) {
    return error;
  }
  const name = error && error.name;
  if (name === "QuotaExceededError") return fail("quota", "Storage quota exceeded.");
  if (name === "VersionError") return fail("outdated", "The database was upgraded by a newer version of the application.");
  if (name === "InvalidStateError" || name === "SecurityError" || name === "UnknownError") {
    return fail("unavailable", `IndexedDB is unavailable (${name}).`);
  }
  return fail("error", `${name || "Error"}: ${(error && error.message) || error}`);
}

function request(req: any) {
  return new Promise<any>((resolve, reject) => {
    req.onsuccess = () => resolve(req.result);
    req.onerror = () => reject(classify(req.error));
  });
}

function openDatabase(name: any, blockedTimeoutMs: any) {
  return new Promise<any>((resolve, reject) => {
    if (typeof indexedDB === "undefined" || indexedDB === null) {
      reject(fail("unavailable", "IndexedDB is not available in this browser context."));
      return;
    }
    let req;
    try {
      req = indexedDB.open(name, SCHEMA_VERSION);
    } catch (error) {
      reject(classify(error));
      return;
    }
    let blockedTimer: any = null;
    let abandoned = false;
    req.onupgradeneeded = (event) => {
      const db = req.result;
      if (event.oldVersion < 1) {
        const records = db.createObjectStore("records", { keyPath: ["collection", "id"] });
        records.createIndex("pending", "pendingKey");
        records.createIndex("dirty", "dirtyKey");
        records.createIndex("stale", "staleKey");
        records.createIndex("visible", "visibleKey");
        records.createIndex("live", "liveKey");
        db.createObjectStore("meta", { keyPath: ["collection", "key"] });
      }
      if (event.oldVersion < 2) {
        // 1 -> 2: unresolved conflicts. Additive; existing records are untouched.
        req.transaction!.objectStore("records").createIndex("conflicts", "conflictKey");
      }
      // 2 -> 3: dependency groups are plain record fields (no index). The version still changes so that tabs running
      // an older application, which would drop the group fields when writing, are closed ("outdated").
      if (event.oldVersion < 4) {
        // 3 -> 4: secondary indexes. Existing records get their keys when a store declaring indexes opens.
        req.transaction!.objectStore("records").createIndex("ix", "ixKeys", { multiEntry: true });
      }
      // 4 -> 5: base, pending payload and observed copies equal to the current document are flagged instead of stored
      // (P10). No data changes; the version closes tabs of an older application, which would read a flagged base as
      // missing ("outdated").
      // 5 -> 6: undecided earlier conflict changes (conflictEarlier), the generation a pending operation was sent in
      // (sentGeneration) and the last confirmed revision (confirmedRevision) are plain record fields (no index). No data
      // changes; the version closes tabs of an older application, which would drop the fields when writing (I17,
      // "outdated").
    };
    req.onblocked = () => {
      if (blockedTimer) return;
      blockedTimer = setTimeout(() => {
        abandoned = true;
        reject(fail("blocked", "Another tab keeps an older version of the database open."));
      }, blockedTimeoutMs);
    };
    req.onsuccess = () => {
      if (blockedTimer) clearTimeout(blockedTimer);
      if (abandoned) {
        // The caller already gave up (A14): an unreferenced open connection would block every later upgrade.
        req.result.close();
        return;
      }
      resolve(req.result);
    };
    req.onerror = () => {
      if (blockedTimer) clearTimeout(blockedTimer);
      reject(classify(req.error));
    };
  });
}

async function connection(handle: any) {
  const entry = databases.get(handle);
  if (!entry) throw fail("closed", "The store has been disposed.");
  if (entry.closedReason === "outdated") throw fail("outdated", "The database was closed because another tab upgraded it; reload the page.");
  if (entry.closedReason) {
    // The browser closed the connection (iOS backgrounding, site data cleared, a storage failure): reopen it
    // transparently (A14). A database deleted meanwhile reopens empty with a new replica id, which .NET detects.
    entry.reopening = entry.reopening || reopen(entry).finally(() => { entry.reopening = null; });
    await entry.reopening;
  }
  return entry.db;
}

async function reopen(entry: any) {
  const db = await openDatabase(entry.name, entry.blockedTimeoutMs);
  try {
    entry.strict = await checkEncryption(db, entry.key);
    entry.checkValue = await readMeta(db, "encryptionCheck");
    await ensureIdentity(db);
  } catch (error) {
    db.close();
    throw classify(error);
  }
  attach(entry, db);
}

function attach(entry: any, db: any) {
  entry.db = db;
  entry.closedReason = null;
  // Another tab wants a newer schema: step aside instead of blocking it, and fail later calls explicitly.
  db.onversionchange = () => {
    db.close();
    if (entry.db === db) entry.closedReason = "outdated";
  };
  db.onclose = () => {
    if (entry.db === db) entry.closedReason = entry.closedReason || "unavailable";
  };
}

// Deletion marks: deleteCollection writes a new ["", "deleted:<collection>"] each time it deletes a collection's replica.
// A handle keeps the marks it opened with (also across a transparent reopen), and its writes to a collection whose mark
// changed since are refused: a tab still running a replica that another tab deleted (sign-out on a shared device) cannot
// write its records, checkpoint or clock back into the database.
const DELETED = "deleted:";

async function readMarks(db: any) {
  const tx = db.transaction("meta", "readonly");
  const found = await request(tx.objectStore("meta").getAll(IDBKeyRange.bound(["", DELETED], ["", DELETED + "\uffff"])));
  return new Map(found.map((mark: any) => [mark.key.substring(DELETED.length), mark.value]));
}

async function checkNotDeleted(handle: any, meta: any, collection: any) {
  const entry = databases.get(handle);
  const mark = await request(meta.get(["", DELETED + collection]));
  if ((mark ? mark.value : null) !== ((entry && entry.marks.get(collection)) ?? null)) {
    throw fail("closed", "This collection's replica was deleted (by this or another tab) since the store opened; open it again.");
  }
}

// Replica identity is created once per database.
async function ensureIdentity(db: any) {
  const tx = db.transaction("meta", "readwrite");
  const done = transactionDone(tx);
  const meta = tx.objectStore("meta");
  const existing = await request(meta.get(["", "replicaId"]));
  if (!existing) {
    meta.put({ collection: "", key: "replicaId", value: crypto.randomUUID().replaceAll("-", "") });
    meta.put({ collection: "", key: "incarnation", value: crypto.randomUUID().replaceAll("-", "") });
  }
  await done;
}

export async function open(name: any, blockedTimeoutMs: any, keyBase64: any) {
  const db = await openDatabase(name, blockedTimeoutMs);
  let key;
  let strict;
  let checkValue;
  let marks;
  try {
    key = await importKey(keyBase64);
    strict = await checkEncryption(db, key);
    checkValue = await readMeta(db, "encryptionCheck");
    await ensureIdentity(db);
    marks = await readMarks(db);
  } catch (error) {
    db.close();
    throw classify(error);
  }
  const handle = nextHandle++;
  const entry = { db: null, name, blockedTimeoutMs, closedReason: null, key, strict, checkValue, marks, reopening: null };
  attach(entry, db);
  databases.set(handle, entry);
  return handle;
}

export function close(handle: any) {
  const entry = databases.get(handle);
  if (entry) {
    entry.db.close();
    databases.delete(handle);
  }
}

// A failed request bubbles an error event to the transaction before tx.error is set; the abort that follows carries the
// cause (for example QuotaExceededError on commit), so only onabort rejects (A14).
function transactionDone(tx: any) {
  return new Promise<any>((resolve, reject) => {
    tx.oncomplete = () => resolve(undefined);
    tx.onabort = () => reject(classify(tx.error || new DOMException("Transaction aborted", "AbortError")));
  });
}

function decorate(collection: any, record: any, indexed: any) {
  const id = record.id;
  const rejected = record.rejectionCode !== null && record.rejectionCode !== undefined;
  const stored = { ...record, collection };
  delete stored.pendingKey;
  delete stored.dirtyKey;
  delete stored.staleKey;
  delete stored.visibleKey;
  delete stored.liveKey;
  delete stored.conflictKey;
  delete stored.ixKeys;
  delete stored.indexKeys;
  if (indexed && record.indexKeys && !record.missing && !record.deleted) {
    stored.ixKeys = Object.entries(record.indexKeys).map(([name, key]) => [collection, name, key, id]);
  }
  if (record.isDirty && !rejected) stored.pendingKey = [collection, record.updatedAt, id];
  if (record.isDirty) stored.dirtyKey = [collection, id];
  if (!record.isDirty && !record.missing) stored.staleKey = [collection, id];
  if (!record.missing) stored.visibleKey = [collection, id];
  if (!record.missing && !record.deleted) stored.liveKey = [collection, id];
  if (record.conflictLocal !== null && record.conflictLocal !== undefined) stored.conflictKey = [collection, id];
  return stored;
}

function strip(stored: any) {
  if (!stored) return null;
  const { collection, pendingKey, dirtyKey, staleKey, visibleKey, liveKey, conflictKey, ixKeys, ...record } = stored;
  return record;
}

// ---- Encryption at rest (ADR-016): AES-GCM over every serialized document of a record, with a random 96-bit nonce per
// value and the collection, id and field as additional data, so a value cannot be moved to another record or field.
// Opening a database with a key seals any plain values first; afterwards plain values are refused (A8).
// The key comes from the application at open and is kept in memory only (non-extractable). Ids, flags, timestamps,
// versions and declared index keys stay readable: the store needs them for its indexes.
const SEALED = ["current", "base", "pendingPayload", "observed", "conflictServer", "conflictLocal", "conflictBase", "conflictEarlier"];
const PREFIX = "enc1:";

function base64(bytes: any) {
  let text = "";
  for (const b of bytes) text += String.fromCharCode(b);
  return btoa(text);
}

function unbase64(text: any) {
  return Uint8Array.from(atob(text), (c) => c.charCodeAt(0));
}

async function seal(key: any, value: any, aad: any) {
  const iv = crypto.getRandomValues(new Uint8Array(12));
  const data = new TextEncoder().encode(value);
  const sealed = new Uint8Array(await crypto.subtle.encrypt({ name: "AES-GCM", iv, additionalData: new TextEncoder().encode(aad) }, key, data));
  return PREFIX + base64(iv) + ":" + base64(sealed);
}

async function unseal(key: any, value: any, aad: any, strict: any) {
  if (typeof value !== "string" || !value.startsWith(PREFIX)) {
    // Once every value was sealed (A8), plain text can only come from outside the application: refuse it, so a forged
    // value cannot bypass the binding to its record and field.
    if (strict && typeof value === "string") throw fail("key", "A value is stored unencrypted in an encrypted database; it was changed outside the application.");
    return value;
  }
  if (!key) throw fail("key", "The database is encrypted and no key was given.");
  const [iv, sealed] = value.substring(PREFIX.length).split(":");
  try {
    const plain = await crypto.subtle.decrypt({ name: "AES-GCM", iv: unbase64(iv), additionalData: new TextEncoder().encode(aad) }, key, unbase64(sealed));
    return new TextDecoder().decode(plain);
  } catch {
    throw fail("key", "A value cannot be decrypted with this key (wrong key, or the data was changed).");
  }
}

function keyOf(handle: any) {
  const entry = databases.get(handle);
  return entry ? entry.key : null;
}

function strictOf(handle: any) {
  const entry = databases.get(handle);
  return !!(entry && entry.strict);
}

async function sealRecord(handle: any, collection: any, record: any) {
  const key = keyOf(handle);
  if (!key || !record) return record;
  const sealed = { ...record };
  for (const field of SEALED) {
    if (typeof sealed[field] === "string") sealed[field] = await seal(key, sealed[field], `${collection}\u001f${record.id}\u001f${field}`);
  }
  return sealed;
}

async function unsealRecord(handle: any, collection: any, record: any) {
  if (!record) return record;
  const key = keyOf(handle);
  const strict = strictOf(handle);
  const plain = { ...record };
  for (const field of SEALED) {
    if (typeof plain[field] === "string") plain[field] = await unseal(key, plain[field], `${collection}\u001f${record.id}\u001f${field}`, strict);
  }
  return plain;
}

function unsealAll(handle: any, collection: any, records: any) {
  return Promise.all(records.map((r: any) => unsealRecord(handle, collection, r)));
}

// Encryption state of a database: a check value sealed with the key proves later opens use the same key, and refuses
// opening an encrypted database without one (or a plain one with existing data under a key, which would mix states).
async function importKey(keyBase64: any) {
  if (!keyBase64) return null;
  const raw = unbase64(keyBase64);
  if (raw.length !== 32) throw fail("key", "An encryption key is 32 bytes.");
  return crypto.subtle.importKey("raw", raw, { name: "AES-GCM" }, false, ["encrypt", "decrypt"]);
}

// The check value is sealed text: "bsync" while plain values may still exist (before 0.6.0, or while a plain database is
// being encrypted), "bsync:strict" once every value is sealed (A8). Being sealed, the marker cannot be forged or turned
// back off without the key. Returns whether the database is strict.
const CHECK = "bsync";
const STRICT_CHECK = "bsync:strict";

async function readMeta(db: any, key: any) {
  const tx = db.transaction("meta", "readonly");
  const record = await request(tx.objectStore("meta").get(["", key]));
  return record ? record.value : null;
}

async function checkEncryption(db: any, key: any) {
  if (await readMeta(db, "rotationTarget")) {
    throw fail("key", "A key rotation is incomplete; finish it with BsyncIndexedDbEncryption.RotateKeyAsync(currentKey, newKey).");
  }
  const tx = db.transaction("meta", "readonly");
  const check = await request(tx.objectStore("meta").get(["", "encryptionCheck"]));
  if (!key) {
    if (check) throw fail("key", "The database is encrypted and no key was given.");
    return false;
  }
  const state = check ? await unseal(key, check.value, "encryption-check", true) : null;
  if (state === STRICT_CHECK) return true;
  if (state !== null && state !== CHECK) throw fail("key", "The encryption check value is not recognized.");
  // Refuse key-less opens from now on, seal every plain value page by page, then mark the database strict.
  if (state === null) await writeCheck(db, key, CHECK);
  await sealPlainRecords(db, key);
  await writeCheck(db, key, STRICT_CHECK);
  return true;
}

async function writeCheck(db: any, key: any, text: any) {
  const value = await seal(key, text, "encryption-check");
  const write = db.transaction("meta", "readwrite", { durability: "strict" });
  const done = transactionDone(write);
  write.objectStore("meta").put({ collection: "", key: "encryptionCheck", value });
  await done;
}

function hasPlain(record: any) {
  return SEALED.some((field) => typeof record[field] === "string" && !record[field].startsWith(PREFIX));
}

// Seals values written before encryption was enabled (A8). Sealing happens between transactions (WebCrypto must not be
// awaited inside one); a record that another tab changed meanwhile is left alone, since its writer sealed it already.
async function sealPlainRecords(db: any, key: any) {
  let after = null;
  for (;;) {
    const read = db.transaction("records", "readonly");
    const page = await request(read.objectStore("records").getAll(after ? IDBKeyRange.lowerBound(after, true) : null, 200));
    if (page.length === 0) return;
    const last = page[page.length - 1];
    after = [last.collection, last.id];
    const updates = [];
    for (const record of page.filter(hasPlain)) {
      const sealed = { ...record };
      for (const field of SEALED) {
        if (typeof sealed[field] === "string" && !sealed[field].startsWith(PREFIX)) {
          sealed[field] = await seal(key, sealed[field], `${record.collection}\u001f${record.id}\u001f${field}`);
        }
      }
      updates.push([record, sealed]);
    }
    if (updates.length === 0) continue;
    const write = db.transaction("records", "readwrite", { durability: "strict" });
    const done = transactionDone(write);
    const records = write.objectStore("records");
    const current = await Promise.all(updates.map(([record]) => request(records.get([record.collection, record.id]))));
    updates.forEach(([record, sealed], i) => {
      const now = current[i];
      if (now && now.stamp === record.stamp && SEALED.every((field) => now[field] === record[field])) records.put(sealed);
    });
    await done;
  }
}

// ---- Key rotation (A15): every sealed value is re-sealed under the new key, page by page. An encrypted marker names the
// target key first, so a crash leaves a database that refuses normal opens until the same rotation runs again; values
// that already open with the new key are skipped. Commits of handles opened before the rotation are refused (see commit).
export async function rotateKey(name: any, blockedTimeoutMs: any, currentKeyBase64: any, newKeyBase64: any, stopAfterRecords: any) {
  const db = await openDatabase(name, blockedTimeoutMs);
  try {
    const current = await importKey(currentKeyBase64);
    const next = await importKey(newKeyBase64);
    if (!current || !next) throw fail("key", "Both the current and the new key are required.");
    const target = await readMeta(db, "rotationTarget");
    if (target) {
      await unseal(next, target, "rotation-target", true); // another rotation's target refuses this key
    } else {
      const check = await readMeta(db, "encryptionCheck");
      if (!check) throw fail("key", "The database is not encrypted; open it with a key to encrypt it.");
      await unseal(current, check, "encryption-check", true);
      await sealPlainRecords(db, current); // a database still holding plain values is completed first
      await putMeta(db, "rotationTarget", await seal(next, STRICT_CHECK, "rotation-target"));
    }
    let resealed = 0;
    let after = null;
    for (;;) {
      const read = db.transaction("records", "readonly");
      const page = await request(read.objectStore("records").getAll(after ? IDBKeyRange.lowerBound(after, true) : null, 200));
      if (page.length === 0) break;
      const last = page[page.length - 1];
      after = [last.collection, last.id];
      const updates = [];
      for (const record of page) {
        const rotated = { ...record };
        let changed = false;
        for (const field of SEALED) {
          const value = rotated[field];
          if (typeof value !== "string") continue;
          const aad = `${record.collection}\u001f${record.id}\u001f${field}`;
          let plain;
          try {
            plain = await unseal(current, value, aad, true);
          } catch {
            await unseal(next, value, aad, true); // already rotated, or neither key: then this throws
            continue;
          }
          rotated[field] = await seal(next, plain, aad);
          changed = true;
        }
        if (changed) updates.push([record, rotated]);
      }
      if (updates.length > 0) {
        if (stopAfterRecords >= 0 && resealed + updates.length > stopAfterRecords) {
          updates.length = Math.max(0, stopAfterRecords - resealed);
        }
        const write = db.transaction("records", "readwrite", { durability: "strict" });
        const done = transactionDone(write);
        const records = write.objectStore("records");
        const now = await Promise.all(updates.map(([record]) => request(records.get([record.collection, record.id]))));
        updates.forEach(([record, rotated], i) => {
          const stored = now[i];
          if (stored && stored.stamp === record.stamp && SEALED.every((field) => stored[field] === record[field])) records.put(rotated);
        });
        await done;
        resealed += updates.length;
        if (stopAfterRecords >= 0 && resealed >= stopAfterRecords) throw fail("interrupted", "Rotation stopped for a test.");
      }
    }
    // Swap the check and drop the target together: from now on only the new key opens the database. Sealed before the
    // transaction opens, since awaiting WebCrypto inside it would end it.
    const nextCheck = await seal(next, STRICT_CHECK, "encryption-check");
    const finish = db.transaction("meta", "readwrite", { durability: "strict" });
    const finished = transactionDone(finish);
    const meta = finish.objectStore("meta");
    meta.put({ collection: "", key: "encryptionCheck", value: nextCheck });
    meta.delete(["", "rotationTarget"]);
    await finished;
    return resealed;
  } catch (error) {
    throw classify(error);
  } finally {
    db.close();
  }
}

async function putMeta(db: any, key: any, value: any) {
  const write = db.transaction("meta", "readwrite", { durability: "strict" });
  const done = transactionDone(write);
  write.objectStore("meta").put({ collection: "", key, value });
  await done;
}

export async function readMany(handle: any, collection: any, ids: any) {
  return JSON.stringify(await readRecords(handle, collection, ids));
}

async function readRecords(handle: any, collection: any, ids: any) {
  const db = await connection(handle);
  const tx = db.transaction(["records", "meta"], "readonly");
  const records = tx.objectStore("records");
  const meta = tx.objectStore("meta");
  const results = await Promise.all(ids.map((id: any) => request(records.get([collection, id]))));
  const highWater = await request(meta.get([collection, "clockHighWater"]));
  return {
    records: await unsealAll(handle, collection, results.map(strip)),
    highWater: highWater ? highWater.value : null,
  };
}

// Whether the stored index keys of a collection were built for `signature` (the writer's or reader's declared set).
// While a rebuild for the same set runs ("!rebuild:<set>:<token>"), writers with that set keep keys too.
async function indexesUsable(meta: any, collection: any, signature: any, writing: any) {
  const stored = await request(meta.get([collection, "indexes"]));
  const value = (stored && stored.value) || "";
  const set = signature || "";
  return value === set || (writing && value.startsWith(`!rebuild:${set}:`));
}

// writesJson: [{ record, expectedStamp }] for every id in the batch (record null = unchanged).
// Returns JSON (P10): {"outcome":"ok","stamps":[new stamp or null per entry],"dirty":<dirty records after the commit>},
// or {"outcome":"conflict","records":[current record or null per entry]} when a stamp did not match, so the caller can
// transform again without another call.
export async function commit(handle: any, collection: any, entriesJson: any, metaJson: any, signature: any) {
  const db = await connection(handle);
  const entries = JSON.parse(entriesJson);
  // Encrypted before the transaction opens: awaiting WebCrypto inside it would end the transaction.
  for (const entry of entries) {
    if (entry.record) entry.record = await sealRecord(handle, collection, entry.record);
  }
  const metaUpdate = metaJson ? JSON.parse(metaJson) : null;
  const stamps = entries.map((entry: any) => (entry.record ? crypto.randomUUID() : null));
  let dirty = 0;
  // "strict" asks the browser to flush before reporting completion; engines without the option ignore it.
  const tx = db.transaction(["records", "meta"], "readwrite", { durability: "strict" });
  const done = transactionDone(tx);
  const records = tx.objectStore("records");
  const meta = tx.objectStore("meta");
  let outcome = "ok";
  try {
    // A rotation (or encryption) started since this handle opened: its values would be sealed with a retired key (A15).
    const entry = databases.get(handle);
    const [check, rotating] = await Promise.all([request(meta.get(["", "encryptionCheck"])), request(meta.get(["", "rotationTarget"])), checkNotDeleted(handle, meta, collection)]);
    if (rotating || ((check ? check.value : null) !== (entry ? entry.checkValue : null))) {
      throw fail("key", "The encryption key of this database changed; reopen it with the current key.");
    }
    const current = await Promise.all(entries.map((e: any) => request(records.get([collection, e.id]))));
    for (let i = 0; i < entries.length; i++) {
      const stamp = current[i] ? current[i].stamp : null;
      if (stamp !== entries[i].expectedStamp) {
        outcome = "conflict";
        break;
      }
    }

    if (outcome === "ok" && metaUpdate && metaUpdate.cursor) {
      const generation = await request(meta.get([collection, "generation"]));
      if (generation && BigInt(generation.value) > BigInt(metaUpdate.cursor.generation)) {
        outcome = "stale-generation";
      }
    }

    if (outcome !== "ok") {
      tx.abort();
      await done.catch(() => {});
      if (outcome === "stale-generation") {
        throw fail("stale-generation", "Another replica session already moved this store to a newer generation.");
      }
      const current = await readRecords(handle, collection, entries.map((entry: any) => entry.id));
      return JSON.stringify({ outcome, records: current.records });
    }

    // A writer that declares other indexes than the stored keys were built for cannot keep them: mark them unusable.
    const indexed = await indexesUsable(meta, collection, signature, true);
    if (!indexed) {
      meta.put({ collection, key: "indexes", value: "!" });
    }

    entries.forEach((entry: any, i: any) => {
      if (entry.record) {
        records.put(decorate(collection, { ...entry.record, stamp: stamps[i] }, indexed));
      }
    });

    if (metaUpdate) {
      if (metaUpdate.highWater) {
        const existing = await request(meta.get([collection, "clockHighWater"]));
        if (!existing || existing.value < metaUpdate.highWater) {
          meta.put({ collection, key: "clockHighWater", value: metaUpdate.highWater });
        }
      }
      if (metaUpdate.cursor) {
        if (metaUpdate.cursor.checkpoint === null) {
          meta.delete([collection, "checkpoint"]);
        } else {
          meta.put({ collection, key: "checkpoint", value: metaUpdate.cursor.checkpoint });
        }
        meta.put({ collection, key: "generation", value: metaUpdate.cursor.generation });
        meta.put({ collection, key: "resnapshot", value: metaUpdate.cursor.resnapshot });
        meta.put({ collection, key: "purgeMissing", value: metaUpdate.cursor.purgeMissing });
      }
    }

    // Counted in the same transaction, so the caller needs no separate call for its pending count (P10).
    dirty = await request(records.index("dirty").count(prefix(collection)));
  } catch (error) {
    try { tx.abort(); } catch { /* already finished */ }
    await done.catch(() => {});
    throw classify(error);
  }
  await done;
  return JSON.stringify({ outcome: "ok", stamps, dirty });
}

async function collect(index: any, range: any, limit: any, accept: any) {
  const found: any = [];
  await new Promise<any>((resolve, reject) => {
    const req = index.openCursor(range);
    req.onerror = () => reject(classify(req.error));
    req.onsuccess = () => {
      const cursor = req.result;
      if (!cursor || found.length >= limit) {
        resolve(undefined);
        return;
      }
      if (accept(cursor.value)) found.push(strip(cursor.value));
      cursor.continue();
    };
  });
  return found;
}

function prefix(collection: any) {
  // Every string sorts below an array, so [collection, []] is past every [collection, "..."] key.
  return IDBKeyRange.bound([collection], [collection, []]);
}

// Removes clean records of older generations (not seen by a completed resnapshot); dirty ones are kept.
export async function purge(handle: any, collection: any, ids: any, generation: any) {
  const db = await connection(handle);
  const g = BigInt(generation);
  const tx = db.transaction("records", "readwrite", { durability: "strict" });
  const done = transactionDone(tx);
  const records = tx.objectStore("records");
  let removed = 0;
  const current = await Promise.all(ids.map((id: any) => request(records.get([collection, id]))));
  for (const record of current) {
    if (record && !record.isDirty && (record.conflictLocal === null || record.conflictLocal === undefined) && BigInt(record.generation) < g) {
      records.delete([collection, record.id]);
      removed++;
    }
  }
  await done;
  return removed;
}

// Records one purgeTombstones transaction examines: the purge walks the collection in bounded readwrite transactions, so
// it never holds the records store locked for a whole large collection (other tabs' commits interleave between pages).
const purgePageSize = 500;

// Removes clean tombstones of `generation` whose base version is at or below `throughVersion` (D4). Each record's check
// and delete share one transaction, so a record another tab re-created or changed meanwhile is never removed; pages
// resume after the last key examined. Only plaintext fields are read: nothing is decrypted or sent to .NET.
export async function purgeTombstones(handle: any, collection: any, throughVersion: any, generation: any) {
  const db = await connection(handle);
  const v = BigInt(throughVersion);
  const g = BigInt(generation);
  let removed = 0;
  let after: any = null;
  for (;;) {
    const tx = db.transaction("records", "readwrite", { durability: "strict" });
    const done = transactionDone(tx);
    let examined = 0;
    try {
      // No index holds tombstones only; the cursor walks the collection's records inside the database.
      await new Promise<any>((resolve, reject) => {
        const range = after === null ? prefix(collection) : IDBKeyRange.bound(after, [collection, []], true, false);
        const req = tx.objectStore("records").openCursor(range);
        req.onerror = () => reject(classify(req.error));
        req.onsuccess = () => {
          const cursor = req.result;
          if (!cursor) {
            resolve(undefined);
            return;
          }
          const r = cursor.value;
          if (r.deleted && !r.isDirty && (r.conflictLocal === null || r.conflictLocal === undefined)
            && r.baseVersion !== null && r.baseVersion !== undefined && BigInt(r.baseVersion) <= v && BigInt(r.generation) === g) {
            cursor.delete();
            removed++;
          }
          after = cursor.primaryKey;
          if (++examined >= purgePageSize) {
            resolve(undefined);
            return;
          }
          cursor.continue();
        };
      });
    } catch (error) {
      try { tx.abort(); } catch { /* already finished */ }
      await done.catch(() => {});
      throw classify(error);
    }
    await done;
    if (examined < purgePageSize) return removed;
  }
}

// Kept conflicts, and dirty records the server rejected (of them, `groupFailed` ones), counted in one transaction
// without reading or decrypting documents in .NET (task C5).
export async function countIssues(handle: any, collection: any, groupFailed: any) {
  const db = await connection(handle);
  const records = db.transaction("records", "readonly").objectStore("records");
  const conflicts = request(records.index("conflicts").count(prefix(collection)));
  let rejected = 0;
  let blocked = 0;
  await new Promise<any>((resolve, reject) => {
    const req = records.index("dirty").openCursor(prefix(collection));
    req.onerror = () => reject(classify(req.error));
    req.onsuccess = () => {
      const cursor = req.result;
      if (!cursor) {
        resolve(undefined);
        return;
      }
      const code = cursor.value.rejectionCode;
      if (code !== null && code !== undefined) {
        rejected++;
        if (code === groupFailed) blocked++;
      }
      cursor.continue();
    };
  });
  return JSON.stringify({ conflicts: await conflicts, rejected, blocked });
}

export async function pending(handle: any, collection: any, limit: any, exclude: any) {
  const db = await connection(handle);
  const excluded = new Set(exclude);
  const index = db.transaction("records", "readonly").objectStore("records").index("pending");
  return JSON.stringify(await unsealAll(handle, collection, await collect(index, prefix(collection), limit, (r: any) => !excluded.has(r.id))));
}

export async function stale(handle: any, collection: any, generation: any, limit: any, afterId: any) {
  const db = await connection(handle);
  const g = BigInt(generation);
  const index = db.transaction("records", "readonly").objectStore("records").index("stale");
  // P12: continue after the last id of the previous batch instead of rescanning from the first record.
  const range = afterId === null || afterId === undefined
    ? prefix(collection)
    : IDBKeyRange.bound([collection, afterId], [collection, []], true, false);
  return JSON.stringify(await unsealAll(handle, collection, await collect(index, range, limit, (r: any) => BigInt(r.generation) < g)));
}

// P12: the number of live documents, counted by the index without reading or decrypting them.
export async function countLive(handle: any, collection: any) {
  const db = await connection(handle);
  return await request(db.transaction("records", "readonly").objectStore("records").index("live").count(prefix(collection)));
}

export async function conflicts(handle: any, collection: any, limit: any) {
  const db = await connection(handle);
  const index = db.transaction("records", "readonly").objectStore("records").index("conflicts");
  return JSON.stringify(await unsealAll(handle, collection, await collect(index, prefix(collection), limit, () => true)));
}

// Rejected records are dirty, so the sparse dirty index bounds the scan.
export async function rejected(handle: any, collection: any, limit: any) {
  const db = await connection(handle);
  const index = db.transaction("records", "readonly").objectStore("records").index("dirty");
  return JSON.stringify(await unsealAll(handle, collection, await collect(index, prefix(collection), limit, (r: any) => r.rejectionCode !== null && r.rejectionCode !== undefined)));
}

// One bounded page in id order; string keys compare by UTF-16 code units, which is ordinal order.
// P9: documents are stored as JSON text, so a result is the documents joined into one JSON array and sent as UTF-8
// bytes: one encoding across the boundary and one parse in .NET, instead of strings embedded in a JSON string.
const utf8 = new TextEncoder();
function documents(texts: any) {
  return utf8.encode("[" + texts.join(",") + "]");
}

export async function queryPage(handle: any, collection: any, afterId: any, limit: any, includeDeleted: any) {
  const db = await connection(handle);
  const index = db.transaction("records", "readonly").objectStore("records").index(includeDeleted ? "visible" : "live");
  const range = afterId === null || afterId === undefined
    ? prefix(collection)
    : IDBKeyRange.bound([collection, afterId], [collection, []], true, false);
  const records = await collect(index, range, limit, () => true);
  return documents(await Promise.all(records.map((r: any) => unseal(keyOf(handle), r.current, `${collection}\u001f${r.id}\u001fcurrent`, strictOf(handle)))));
}

function indexRange(collection: any, name: any, lower: any, lowerOpen: any, upper: any, upperOpen: any, afterKey: any, afterId: any, descending: any) {
  // Entries are [collection, name, key, id]. An array sorts after every string, so [.., key, []] follows every id of key.
  let low = lower === null || lower === undefined ? [collection, name] : (lowerOpen ? [collection, name, lower, []] : [collection, name, lower]);
  let high = upper === null || upper === undefined ? [collection, name, []] : (upperOpen ? [collection, name, upper] : [collection, name, upper, []]);
  let lowOpen = false;
  let highOpen = false;
  if (afterKey !== null && afterKey !== undefined) {
    const after = [collection, name, afterKey, afterId];
    if (descending) {
      if (indexedDB.cmp(after, high) <= 0) { high = after; highOpen = true; }
    } else if (indexedDB.cmp(after, low) >= 0) {
      low = after; lowOpen = true;
    }
  }
  const order = indexedDB.cmp(low, high);
  if (order > 0 || (order === 0 && (lowOpen || highOpen))) return null;
  return IDBKeyRange.bound(low, high, lowOpen, highOpen);
}

// One page of an index range, or "null" when the stored keys are not usable for `signature` (the caller evaluates
// the query itself).
export async function queryIndex(handle: any, collection: any, signature: any, name: any, lower: any, lowerOpen: any, upper: any, upperOpen: any, afterKey: any, afterId: any, descending: any, limit: any) {
  const db = await connection(handle);
  const tx = db.transaction(["records", "meta"], "readonly");
  if (!(await indexesUsable(tx.objectStore("meta"), collection, signature, false))) return utf8.encode("null");
  const range = indexRange(collection, name, lower, lowerOpen, upper, upperOpen, afterKey, afterId, descending);
  if (range === null) return documents([]);
  const found: any = [];
  await new Promise<any>((resolve, reject) => {
    const req = tx.objectStore("records").index("ix").openCursor(range, descending ? "prev" : "next");
    req.onerror = () => reject(classify(req.error));
    req.onsuccess = () => {
      const cursor = req.result;
      if (!cursor || found.length >= limit) {
        resolve(undefined);
        return;
      }
      found.push({ id: cursor.value.id, current: cursor.value.current });
      cursor.continue();
    };
  });
  return documents(await Promise.all(found.map((r: any) => unseal(keyOf(handle), r.current, `${collection}\u001f${r.id}\u001fcurrent`, strictOf(handle)))));
}

export async function countIndex(handle: any, collection: any, signature: any, name: any, lower: any, lowerOpen: any, upper: any, upperOpen: any) {
  const db = await connection(handle);
  const tx = db.transaction(["records", "meta"], "readonly");
  if (!(await indexesUsable(tx.objectStore("meta"), collection, signature, false))) return -1;
  const range = indexRange(collection, name, lower, lowerOpen, upper, upperOpen, null, null, false);
  return range === null ? 0 : await request(tx.objectStore("records").index("ix").count(range));
}

// Rebuilding keys (a store declaring another index set opened): first mark the keys unusable, then page through the
// live records (.NET computes keys), then store them where the record did not change meanwhile, then record the set.
// Returns the rebuild token, or "" when the keys are already built for `signature`.
export async function beginReindex(handle: any, collection: any, signature: any) {
  const db = await connection(handle);
  const tx = db.transaction("meta", "readwrite", { durability: "strict" });
  const meta = tx.objectStore("meta");
  await checkNotDeleted(handle, meta, collection);
  const stored = await request(meta.get([collection, "indexes"]));
  if (((stored && stored.value) || "") === signature) {
    await transactionDone(tx);
    return "";
  }
  const token = `!rebuild:${signature}:${crypto.randomUUID()}`;
  meta.put({ collection, key: "indexes", value: token });
  await transactionDone(tx);
  return token;
}

export async function scanLive(handle: any, collection: any, afterId: any, limit: any) {
  const db = await connection(handle);
  const index = db.transaction("records", "readonly").objectStore("records").index("live");
  const range = afterId === null || afterId === undefined
    ? prefix(collection)
    : IDBKeyRange.bound([collection, afterId], [collection, []], true, false);
  const records = await collect(index, range, limit, () => true);
  return JSON.stringify(await Promise.all(records.map(async (r: any) => ({ id: r.id, stamp: r.stamp, current: await unseal(keyOf(handle), r.current, `${collection}\u001f${r.id}\u001fcurrent`, strictOf(handle)) }))));
}

// entriesJson: [{ id, stamp, indexKeys }]. Records whose stamp changed were rewritten meanwhile (with keys); skipped.
export async function reindex(handle: any, collection: any, entriesJson: any) {
  const db = await connection(handle);
  const entries = JSON.parse(entriesJson);
  const tx = db.transaction("records", "readwrite", { durability: "strict" });
  const done = transactionDone(tx);
  const records = tx.objectStore("records");
  const current = await Promise.all(entries.map((e: any) => request(records.get([collection, e.id]))));
  for (let i = 0; i < entries.length; i++) {
    const stored = current[i];
    if (stored && stored.stamp === entries[i].stamp) {
      records.put(decorate(collection, { ...strip(stored), indexKeys: entries[i].indexKeys }, true));
    }
  }
  await done;
}

export async function endReindex(handle: any, collection: any, signature: any, token: any) {
  const db = await connection(handle);
  const tx = db.transaction("meta", "readwrite", { durability: "strict" });
  const meta = tx.objectStore("meta");
  await checkNotDeleted(handle, meta, collection);
  const stored = await request(meta.get([collection, "indexes"]));
  // A writer with another set ("!") or another rebuild replaced the token meanwhile: the keys stay unusable.
  const finished = stored && stored.value === token;
  if (finished) meta.put({ collection, key: "indexes", value: signature });
  await transactionDone(tx);
  return !!finished;
}

// The index set the stored keys were built for ("" for none, "!" when unusable); diagnostics and tests.
export async function indexState(handle: any, collection: any) {
  const db = await connection(handle);
  const stored = await request(db.transaction("meta", "readonly").objectStore("meta").get([collection, "indexes"]));
  return (stored && stored.value) || "";
}

export async function query(handle: any, collection: any, includeDeleted: any) {
  const db = await connection(handle);
  const index = db.transaction("records", "readonly").objectStore("records").index(includeDeleted ? "visible" : "live");
  const records = await collect(index, prefix(collection), Number.MAX_SAFE_INTEGER, () => true);
  return documents(await Promise.all(records.map((r: any) => unseal(keyOf(handle), r.current, `${collection}\u001f${r.id}\u001fcurrent`, strictOf(handle)))));
}

export async function countDirty(handle: any, collection: any) {
  const db = await connection(handle);
  const index = db.transaction("records", "readonly").objectStore("records").index("dirty");
  return await request(index.count(prefix(collection)));
}

export async function getMeta(handle: any, collection: any) {
  const db = await connection(handle);
  const store = db.transaction("meta", "readonly").objectStore("meta");
  const read = async (scope: any, key: any) => {
    const value = await request(store.get([scope, key]));
    return value ? value.value : null;
  };
  return JSON.stringify({
    checkpoint: await read(collection, "checkpoint"),
    generation: (await read(collection, "generation")) ?? "0",
    resnapshot: (await read(collection, "resnapshot")) ?? false,
    purgeMissing: (await read(collection, "purgeMissing")) ?? false,
    highWater: await read(collection, "clockHighWater"),
    replicaId: await read("", "replicaId"),
    incarnation: await read("", "incarnation"),
  });
}

// Sets the clock high-water mark, also lower (ADR-017 part 2: after re-stamping writes rejected for clock skew).
export async function setHighWater(handle: any, collection: any, value: any) {
  const db = await connection(handle);
  const tx = db.transaction("meta", "readwrite", { durability: "strict" });
  const done = transactionDone(tx);
  try {
    await checkNotDeleted(handle, tx.objectStore("meta"), collection);
  } catch (error) {
    tx.abort();
    await done.catch(() => {});
    throw error;
  }
  tx.objectStore("meta").put({ collection, key: "clockHighWater", value });
  await done;
}

export async function newIncarnation(handle: any) {
  const db = await connection(handle);
  const tx = db.transaction("meta", "readwrite");
  tx.objectStore("meta").put({ collection: "", key: "incarnation", value: crypto.randomUUID().replaceAll("-", "") });
  await transactionDone(tx);
}

export async function deleteDatabase(name: any) {
  await request(indexedDB.deleteDatabase(name));
}

// Deletes one collection's replica from an account's database: its records and meta, nothing of the other collections.
// The database itself goes once no collection has anything left in it and this page holds no connection to it; one that
// stays (also an empty one this page holds) gets a new incarnation, so the clock of a replica created again never
// reissues a timestamp of the deleted one. A new deletion mark stops every handle that opened before, in any tab, from
// writing the collection back (checkNotDeleted); deleting the database closes the other tabs' connections instead.
export async function deleteCollection(name: any, blockedTimeoutMs: any, collection: any) {
  if (typeof indexedDB !== "undefined" && indexedDB !== null && typeof indexedDB.databases === "function") {
    const existing = await indexedDB.databases();
    if (!existing.some((database: any) => database.name === name)) return;
  }
  const db = await openDatabase(name, blockedTimeoutMs);
  const held = [...databases.values()].some((entry: any) => entry.name === name);
  let empty;
  try {
    const tx = db.transaction(["records", "meta"], "readwrite", { durability: "strict" });
    const done = transactionDone(tx);
    const records = tx.objectStore("records");
    const meta = tx.objectStore("meta");
    records.delete(prefix(collection));
    meta.delete(prefix(collection));
    meta.put({ collection: "", key: DELETED + collection, value: crypto.randomUUID().replaceAll("-", "") });
    const recordsLeft = request(records.count());
    // Meta keys of the database itself use the "" collection, which sorts before every other key; ["", []] is past them.
    const metaLeft = request(meta.count(IDBKeyRange.lowerBound(["", []], true)));
    empty = (await recordsLeft) === 0 && (await metaLeft) === 0;
    if (!empty || held) {
      meta.put({ collection: "", key: "incarnation", value: crypto.randomUUID().replaceAll("-", "") });
    }
    await done;
  } finally {
    db.close();
  }
  if (empty && !held) {
    await request(indexedDB.deleteDatabase(name));
  }
}
