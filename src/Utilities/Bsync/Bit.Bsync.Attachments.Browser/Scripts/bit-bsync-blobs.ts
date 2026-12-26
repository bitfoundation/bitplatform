// Bsync browser blob store (task F1): content-addressed attachment bytes in IndexedDB, one database per store
// name ("bsync-blobs-<name>", object store "blobs"):
//   ["object", sha256]                verified content; it appears only after its hash was checked
//   ["partial", sha256, index]        chunks of an upload or download in progress (resumable after a reload)
// New complete objects use immutable Blob handles and bounded slices. Private WebKit configurations that refuse Blob
// persistence retain the ArrayBuffer compatibility path only up to 16 MiB, never an unbounded whole-file fallback.
// Quota failures surface as errors ("Bsync:quota:..."), never as silent success.

const databases = new Map();
const blobPersistence = new WeakMap();
// Immutable reader references live only in this realm; tab/process termination releases them automatically.
const snapshots = new Map();
const verifications = new Map();
const compatibilityLimit = 16 * 1024 * 1024;
// A store whose files move into an encrypted one is opened at the retired version from then on. Every version of this
// script, those that know nothing of encryption included, opens a store at the current one, which the browser then refuses.
const currentVersion = 3;
const retiredVersion = 4;
const retired = new Set<any>();

// One Blob handle per stored object in this realm. In WebKit the data of a Blob read from IndexedDB (and of an object
// stored from the Blob of its partial pieces) is freed once another Blob sharing it is garbage-collected, so a reader then
// reads it truncated (a slice of a 1 MiB chunk came back as one byte). Each object is therefore read through a single
// handle: the Blob it was stored from, or the first one read, reused by every reader and kept until the object is
// replaced or removed; whether it still exists is checked without reading it again. The handles hold no bytes in memory.
const handles = new Map<string, any>();
const handleKey = (name: any, sha: any) => `${name}\u0000${sha}`;

async function readObject(db: any, name: any, sha: any) {
  const key = handleKey(name, sha);
  const store = db.transaction("blobs", "readonly").objectStore("blobs");
  if (handles.has(key)) {
    if (await request(store.count(["object", sha]))) return handles.get(key);
    handles.delete(key);
    return undefined;
  }
  const content = await request(store.get(["object", sha]));
  if (content instanceof Blob) handles.set(key, content);
  return content;
}

function forgetObject(name: any, sha: any) { handles.delete(handleKey(name, sha)); }

function forgetStore(name: any) {
  const prefix = `${name}\u0000`;
  for (const key of [...handles.keys()]) if (key.startsWith(prefix)) handles.delete(key);
}

export function openSnapshot(name: any, sha: any) {
  return run(name, async (db: any) => {
    const content = await readObject(db, name, sha);
    if (!content) return null;
    const id = crypto.randomUUID();
    snapshots.set(id, content);
    return [id, String(sizeOf(content))];
  });
}

export async function readSnapshot(id: any, offset: any, count: any) {
  const content = snapshots.get(id);
  if (!content) throw fail("missing", "The reader has been released.");
  return new Uint8Array(content instanceof Blob ? await content.slice(offset, offset + count).arrayBuffer() : content.slice(offset, offset + count));
}

export function releaseSnapshot(id: any) { snapshots.delete(id); verifications.delete(id); }

function fail(code: any, message: any) {
  const error = new Error(`Bsync:${code}:${message}`);
  error.name = "BsyncStoreError";
  return error;
}

function classify(error: any) {
  if (error && typeof error.message === "string" && error.message.startsWith("Bsync:")) return error;
  const name = error && error.name;
  if (name === "QuotaExceededError") return fail("quota", "Storage quota exceeded.");
  if (name === "InvalidStateError" || name === "SecurityError" || name === "UnknownError") return fail("unavailable", `IndexedDB is unavailable (${name}).`);
  return fail("error", `${name || "Error"}: ${(error && error.message) || error}`);
}

function request(req: any) {
  return new Promise<any>((resolve, reject) => {
    req.onsuccess = () => resolve(req.result);
    req.onerror = () => reject(classify(req.error));
  });
}

function done(tx: any) {
  return new Promise<any>((resolve, reject) => {
    tx.oncomplete = () => resolve(undefined);
    tx.onerror = () => reject(classify(tx.error));
    tx.onabort = () => reject(classify(tx.error || new DOMException("Transaction aborted", "AbortError")));
  });
}

async function open(name: any) {
  if (databases.has(name)) return databases.get(name);
  if (typeof indexedDB === "undefined" || indexedDB === null) throw fail("unavailable", "IndexedDB is not available in this browser context.");
  const db = await new Promise<any>((resolve, reject) => {
    let abandoned = false;
    const req = indexedDB.open(`bsync-blobs-${name}`, retired.has(name) ? retiredVersion : currentVersion);
    req.onupgradeneeded = event => {
      if (abandoned) { req.transaction!.abort(); return; }
      if (event.oldVersion === 0) req.result.createObjectStore("blobs");
      if (event.oldVersion < 2) {
        const capacity = req.result.createObjectStore("capacity");
        capacity.put({ version: 1, ready: event.oldVersion === 0, total: 0, after: null }, ["state"]);
      }
    };
    req.onblocked = () => { abandoned = true; reject(fail("unavailable", "Close older blob-store tabs before upgrading.")); };
    req.onsuccess = () => { if (abandoned) req.result.close(); else resolve(req.result); };
    req.onerror = () => reject(classify(req.error));
  });
  db.onversionchange = () => { db.close(); databases.delete(name); };
  databases.set(name, db);
  // Legacy upgrades resume bounded reconciliation pages before new writes are admitted.
  while (!await reconcilePage(db, 64, false)) { /* each page is a separate durable transaction */ }
  return db;
}

async function supportsBlobs(db: any) {
  if (!blobPersistence.has(db)) blobPersistence.set(db, (async () => {
    // A separate transaction cannot strand a real partial when a private browser rejects Blob cloning.
    const tx = db.transaction("capacity", "readwrite");
    const completion = done(tx);
    try {
      const store = tx.objectStore("capacity");
      store.put(new Blob([new Uint8Array(1)]), ["blob-probe"]);
      store.delete(["blob-probe"]);
      await completion; return true;
    } catch {
      try { tx.abort(); } catch { }
      await completion.catch(() => {}); return false;
    }
  })());
  return await blobPersistence.get(db);
}

const sizeOf = (value: any) => (value instanceof Blob ? value.size : value.byteLength);

const partialRange = (sha: any) => IDBKeyRange.bound(["partial", sha], ["partial", sha, []]);

async function run(name: any, action: any) {
  try {
    return await action(await open(name));
  } catch (error) {
    throw classify(error);
  }
}

export function size(name: any, sha: any) {
  return run(name, async (db: any) => {
    const size = await request(db.transaction("capacity", "readonly").objectStore("capacity").get(["object", sha]));
    return size ?? -1;
  });
}

export function partialLength(name: any, sha: any) {
  return run(name, async (db: any) => {
    const tx = db.transaction(["blobs", "capacity"], "readonly");
    const payloads = tx.objectStore("blobs"), capacity = tx.objectStore("capacity");
    const state = await request(capacity.get(["state"]));
    validateState(state);
    if (!state.ready) throw fail("accounting-uncertain", "Capacity reconciliation is pending.");
    const keys = await request(payloads.getAllKeys(partialRange(sha)));
    const sizes = await Promise.all(keys.map((key: any) => request(capacity.get(key))));
    if (sizes.some((size: any) => !Number.isSafeInteger(size) || size < 0)) throw fail("accounting-uncertain", "Partial accounting is missing; reconcile before resuming.");
    return sizes.reduce((sum: any, size: any) => sum + size, 0);
  });
}

export function appendPartial(name: any, sha: any, bytes: any) {
  return run(name, (db: any) => mutate(db, async (payloads: any, capacity: any, put: any) => {
    const last = await request(capacity.openKeyCursor(partialRange(sha), "prev"));
    const index = last ? last.key[2] + 1 : 0;
    if (!Number.isSafeInteger(index)) throw fail("accounting-uncertain", "Partial index exhausted.");
    for (let offset = 0, part = index; offset < bytes.length; offset += 1024 * 1024, part++)
      await put(["partial", sha, part], bytes.slice(offset, offset + 1024 * 1024).buffer);
  }));
}

// Snapshot partial bytes a chunk at a time into an immutable Blob. The Blob constructor owns each bounded copy;
// no getAll(payloads), full-file ArrayBuffer or one-shot hash is used by the managed provider.
export function beginPartialVerification(name: any, sha: any) {
  return run(name, async (db: any) => {
    const tx = db.transaction(["blobs", "capacity"], "readonly");
    const completion = done(tx);
    const generation = await request(tx.objectStore("capacity").get(["partial-generation", sha]));
    let content = new Blob([]);
    await new Promise<any>((resolve, reject) => {
      const req = tx.objectStore("blobs").openCursor(partialRange(sha));
      req.onerror = () => reject(req.error);
      req.onsuccess = () => {
        const cursor = req.result;
        if (!cursor) { resolve(undefined); return; }
        content = new Blob([content, cursor.value]);
        cursor.continue();
      };
    });
    await completion;
    const id = crypto.randomUUID();
    snapshots.set(id, content);
    verifications.set(id, { name, sha, generation });
    return [id, String(content.size)];
  });
}

export function commitPartialVerification(name: any, sha: any, id: any, verified: any) {
  return run(name, async (db: any) => {
    const snapshot = verifications.get(id), content = snapshots.get(id);
    if (!snapshot || snapshot.name !== name || snapshot.sha !== sha || !content) throw fail("missing", "Unknown verification snapshot.");
    const commit = (value: any) => mutate(db, async (payloads: any, capacity: any, put: any, remove: any) => {
      if (await request(capacity.get(["partial-generation", sha])) !== snapshot.generation)
        throw fail("conflict", "Partial changed during verification; retry without discarding progress.");
      if (verified) await put(["object", sha], value);
      await remove(partialRange(sha));
    });
    if (!verified || await supportsBlobs(db)) {
      await commit(content);
      // The stored object shares the partial pieces' data in WebKit: reading it through the Blob just stored keeps that
      // data referenced for as long as this realm reads the object (see readObject).
      if (verified) handles.set(handleKey(name, sha), content);
    } else {
      if (content.size > compatibilityLimit) throw fail("unavailable", "This browser session refuses Blob persistence; raw content is limited to 16 MiB. Partial bytes retained.");
      await commit(await content.arrayBuffer());
      forgetObject(name, sha);
    }
    return verified;
  });
}

// Compatibility entry point for old JS consumers, deliberately bounded. .NET uses streaming verification above.
export function completePartial(name: any, sha: any) {
  return (async () => {
    const [id, length] = await beginPartialVerification(name, sha);
    try {
      if (Number(length) > compatibilityLimit) throw fail("unavailable", "Use the streaming managed provider for content above 16 MiB.");
      const digest = new Uint8Array(await crypto.subtle.digest("SHA-256", await snapshots.get(id).arrayBuffer()));
      return await commitPartialVerification(name, sha, id, Array.from(digest, b => b.toString(16).padStart(2, "0")).join("") === sha);
    } finally { releaseSnapshot(id); }
  })();
}

// Moves the chunks of a staged import under its hash, once the hash is known.
export function renamePartial(name: any, from: any, to: any) {
  return run(name, async (db: any) => {
    if (from === to) return;
    await mutate(db, async (payloads: any, capacity: any, put: any, remove: any) => {
      await remove(partialRange(to));
      const keys = await request(payloads.getAllKeys(partialRange(from)));
      for (let i = 0; i < keys.length; i++) await put(["partial", to, i], await request(payloads.get(keys[i])));
      await remove(partialRange(from));
    });
  });
}

// B6: import staging a closed tab or a crash left behind is otherwise kept, and charged, forever. A pass marks each
// staging name it finds idle (any write clears the mark); a later pass at least minimumAgeMs after the mark removes it.
export function collectAbandonedImports(name: any, minimumAgeMs: any, limit: any) {
  if (!Number.isSafeInteger(minimumAgeMs) || minimumAgeMs < 0) throw new RangeError("Invalid minimum age.");
  if (!Number.isInteger(limit) || limit < 1 || limit > 1000) throw new RangeError("Invalid limit.");
  return run(name, async (db: any) => {
    let removed = 0;
    await mutate(db, async (payloads: any, capacity: any, put: any, remove: any) => {
      const keys = await request(capacity.getAllKeys(IDBKeyRange.bound(["partial", "import-"], ["partial", "import-\uffff"])));
      const names = [...new Set(keys.map((key: any) => key[1]))].slice(0, limit);
      const now = Date.now();
      for (const staging of names) {
        const idle = await request(capacity.get(["staging-idle", staging]));
        if (!Number.isSafeInteger(idle)) { capacity.put(now, ["staging-idle", staging]); continue; }
        if (now - idle < minimumAgeMs) continue;
        for (const key of keys) if (key[1] === staging) removed += await request(capacity.get(key)) ?? 0;
        await remove(partialRange(staging));
      }
    });
    return removed;
  });
}

export function discardPartial(name: any, sha: any) {
  return run(name, async (db: any) => {
    await mutate(db, async (payloads: any, capacity: any, put: any, remove: any) => await remove(partialRange(sha)));
  });
}

export function readRange(name: any, sha: any, offset: any, count: any) {
  return run(name, async (db: any) => {
    const blob = await readObject(db, name, sha);
    if (!blob) throw fail("missing", "The content is not on this device.");
    return new Uint8Array(blob instanceof Blob ? await blob.slice(offset, offset + count).arrayBuffer() : blob.slice(offset, offset + count));
  });
}

export function remove(name: any, sha: any) {
  return run(name, async (db: any) => {
    await mutate(db, async (payloads: any, capacity: any, put: any, remove: any) => await remove(["object", sha]));
    forgetObject(name, sha);
  });
}

export function list(name: any) {
  return run(name, async (db: any) => {
    const keys = await request(db.transaction("blobs", "readonly").objectStore("blobs").getAllKeys(IDBKeyRange.bound(["object"], ["object", []])));
    return keys.map((key: any) => key[1]);
  });
}

export function listPage(name: any, after: any, limit: any) {
  if (!Number.isInteger(limit) || limit < 1 || limit > 1000) throw new RangeError('Invalid page limit.');
  return run(name, async (db: any) => {
    const range = IDBKeyRange.bound(after === null ? ['object'] : ['object', after], ['object', []], after !== null, true);
    const keys = await request(db.transaction('blobs', 'readonly').objectStore('blobs').getAllKeys(range, limit));
    return keys.map((key: any) => key[1]);
  });
}

export function storedBytes(name: any) {
  return run(name, async (db: any) => {
    const state = await request(db.transaction("capacity", "readonly").objectStore("capacity").get(["state"]));
    validateState(state);
    if (!state.ready) throw fail("accounting-uncertain", "Capacity reconciliation is pending.");
    return state.total;
  });
}

function validateState(state: any) {
  if (!state || state.version !== 1 || !Number.isSafeInteger(state.total) || state.total < 0)
    throw fail("accounting-uncertain", "Unsupported or invalid capacity ledger; payloads retained.");
}

// Payload mutations and all charged bytes commit together. Includes staging/partial, complete,
// retired-reader and quarantined ciphertext records; excludes metadata/index/JS snapshot overhead.
async function mutate(db: any, action: any) {
  const tx = db.transaction(["blobs", "capacity"], "readwrite", { durability: "strict" });
  const completion = done(tx);
  const payloads = tx.objectStore("blobs"), capacity = tx.objectStore("capacity");
  try {
    const state = await request(capacity.get(["state"]));
    validateState(state);
    if (!state.ready) throw fail("accounting-uncertain", "Capacity reconciliation is pending.");
    const put = async (key: any, value: any) => {
      const previous = await request(capacity.get(key)) ?? 0;
      state.total += sizeOf(value) - previous;
      capacity.put(sizeOf(value), key); payloads.put(value, key);
      if (key[0] === "partial") {
        capacity.put(crypto.randomUUID(), ["partial-generation", key[1]]);
        capacity.delete(["staging-idle", key[1]]); // A write proves the staging is alive (B6).
      }
    };
    const remove = async (range: any) => {
      await new Promise<any>((resolve, reject) => {
        const req = capacity.openCursor(range);
        req.onerror = () => reject(req.error);
        req.onsuccess = () => {
          const cursor = req.result;
          if (!cursor) { resolve(undefined); return; }
          state.total -= cursor.value;
          if (cursor.key[0] === "partial") {
            capacity.delete(["partial-generation", cursor.key[1]]);
            capacity.delete(["staging-idle", cursor.key[1]]);
          }
          cursor.delete(); cursor.continue();
        };
      });
      payloads.delete(range);
    };
    // Observe transaction failure immediately: some engines never settle pending cursor requests after abort.
    await Promise.all([completion, (async () => {
      await action(payloads, capacity, put, remove);
      validateState(state);
      capacity.put(state, ["state"]);
    })()]);
  } catch (error) {
    try { tx.abort(); } catch { /* already aborted */ }
    await completion.catch(() => {});
    throw error;
  }
}

async function reconcilePage(db: any, limit: any, restart: any) {
  const tx = db.transaction(["blobs", "capacity"], "readwrite", { durability: "strict" });
  const completion = done(tx);
  const capacity = tx.objectStore("capacity");
  try {
    let state = await request(capacity.get(["state"]));
    validateState(state);
    if (restart) {
      state = { version: 1, ready: false, total: 0, after: null };
      capacity.clear();
    }
    if (!state.ready) {
      let count = 0;
      await new Promise<any>((resolve, reject) => {
        const req = tx.objectStore("blobs").openCursor(state.after === null ? null : IDBKeyRange.lowerBound(state.after, true));
        req.onerror = () => reject(req.error);
        req.onsuccess = () => {
          const cursor = req.result;
          if (!cursor) { state.ready = true; resolve(undefined); return; }
          const size = sizeOf(cursor.value);
          state.total += size; state.after = cursor.key;
          capacity.put(size, cursor.key);
          if (++count === limit) resolve(undefined); else cursor.continue();
        };
      });
      validateState(state);
      capacity.put(state, ["state"]);
    }
    await completion;
    return state.ready;
  } catch (error) {
    try { tx.abort(); } catch { }
    await completion.catch(() => {});
    throw error;
  }
}

// Explicit repair after external modification. Writes refuse until all pages finish; readers remain available.
export function reconcileCapacity(name: any, limit: any, restart: any) {
  if (!Number.isInteger(limit) || limit < 1 || limit > 1000) throw new RangeError("Invalid reconciliation page size.");
  return run(name, (db: any) => reconcilePage(db, limit, restart));
}

export async function estimateStorage() {
  if (!navigator.storage?.estimate) return [-1, -1];
  const value = await navigator.storage.estimate();
  const safe = (number: any) => Number.isSafeInteger(number) && number >= 0 ? number : -1;
  return [safe(value.usage), safe(value.quota)];
}
export async function requestPersistence() {
  return !!(navigator.storage?.persist && await navigator.storage.persist());
}

// Keeps every other tab, whatever version of the application it runs, out of the store for good; its content stays for this
// realm to move until releaseRetired. Repeatable: also after a reload, on a store that is retired already.
export function retire(name: any) {
  databases.get(name)?.close();
  databases.delete(name);
  retired.add(name);
  return run(name, () => true);
}

// Empties a retired store and leaves it retired: deleting it would let an older version create it again.
export function clearRetired(name: any) {
  forgetStore(name);
  return run(name, async (db: any) => {
    const tx = db.transaction(["blobs", "capacity"], "readwrite", { durability: "strict" });
    const completion = done(tx);
    tx.objectStore("blobs").clear();
    tx.objectStore("capacity").clear();
    tx.objectStore("capacity").put({ version: 1, ready: true, total: 0, after: null }, ["state"]);
    await completion;
    return true;
  });
}

// This realm is done with a retired store. Were it to keep the version in mind, it would create the store anew at that one,
// closed to the other tabs, once the account's attachments were deleted and opened again.
export function releaseRetired(name: any) {
  databases.get(name)?.close();
  databases.delete(name);
  retired.delete(name);
}

export async function clear(name: any) {
  forgetStore(name);
  retired.delete(name);
  try {
    const db = databases.get(name);
    if (db) {
      db.close();
      databases.delete(name);
    }
    await request(indexedDB.deleteDatabase(`bsync-blobs-${name}`));
  } catch (error) {
    throw classify(error);
  }
}
