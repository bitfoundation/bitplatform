// Separate schema from replicated documents and blobs. Never upgrade a newer database implicitly.
function open(name: any) {
  return new Promise<any>((resolve, reject) => {
    let abandoned = false;
    const request = indexedDB.open(name);
    request.onupgradeneeded = () => request.result.createObjectStore('records', { keyPath: 'key' });
    request.onerror = () => reject(request.error);
    request.onblocked = () => { abandoned = true; reject(new Error('Orchestration upgrade blocked by another tab.')); };
    request.onsuccess = () => {
      if (abandoned) request.result.close();
      else if (request.result.version > 3) { request.result.close(); reject(new DOMException('Unsupported orchestration version.', 'VersionError')); }
      else resolve(request.result);
    };
  });
}

// P14: one connection per database and tab, opened on first use and kept; it closes itself when another tab upgrades or
// deletes the database (versionchange) and is reopened by the next call. Stores count their users with initialize/release.
const connections = new Map();
const users = new Map();

function connect(name: any) {
  let pending = connections.get(name);
  if (!pending) {
    pending = open(name).then(db => {
      const forget = () => { if (connections.get(name) === pending) connections.delete(name); };
      db.onversionchange = () => { db.close(); forget(); };
      db.onclose = forget; // the browser closed it (storage cleared, for example)
      return db;
    });
    pending.catch(() => { if (connections.get(name) === pending) connections.delete(name); });
    connections.set(name, pending);
  }
  return pending;
}

function startTransaction(db: any, mode: any) {
  return db.transaction('records', mode, mode === 'readwrite' ? { durability: 'strict' } : {});
}

function request(req: any) {
  return new Promise<any>((resolve, reject) => {
    req.onsuccess = () => resolve(req.result);
    req.onerror = () => reject(req.error);
  });
}

async function transaction(name: any, mode: any, action: any) {
  let db = await connect(name);
  let tx;
  try {
    tx = startTransaction(db, mode);
  } catch (error: any) {
    if (error?.name !== 'InvalidStateError') throw error;
    // The cached connection was closed under us: reopen once.
    if (connections.get(name)) connections.delete(name);
    db = await connect(name);
    tx = startTransaction(db, mode);
  }
  const done = new Promise<any>((resolve, reject) => {
    tx.oncomplete = resolve;
    tx.onabort = () => reject(tx.error || new Error('Orchestration transaction aborted.'));
    tx.onerror = () => {}; // abort owns rejection
  });
  try {
    const value = await action(tx.objectStore('records'), tx);
    await done;
    return JSON.stringify(value);
  } catch (error) {
    try { tx.abort(); } catch { /* already completed/aborted */ }
    await done.catch(() => {});
    throw error;
  }
}

export async function initialize(name: any) {
  await connect(name);
  users.set(name, (users.get(name) ?? 0) + 1);
  return 'true';
}

// The last store of this tab using the database closes the cached connection.
export async function release(name: any) {
  const remaining = (users.get(name) ?? 1) - 1;
  if (remaining > 0) { users.set(name, remaining); return 'true'; }
  users.delete(name);
  const pending = connections.get(name);
  connections.delete(name);
  if (pending) { try { (await pending).close(); } catch { /* never opened */ } }
  return 'true';
}
export async function requireFeatureVersion(name: any, required = 2) {
  if (required !== 2 && required !== 3) throw new DOMException("Unsupported feature version.", "VersionError");
  const version = (await connect(name)).version;
  if (version >= required) return 'true';
  // The cached connection closes itself on the versionchange this upgrade raises.
  return new Promise<any>((resolve, reject) => {
    let abandoned = false;
    const upgrade = indexedDB.open(name, required);
    upgrade.onblocked = () => { abandoned = true; reject(new Error('Close older tabs before enabling protected formats.')); };
    upgrade.onupgradeneeded = () => { if (abandoned) upgrade.transaction!.abort(); };
    upgrade.onerror = () => reject(upgrade.error);
    upgrade.onsuccess = () => { upgrade.result.close(); if (!abandoned) resolve('true'); };
  });
}
export function read(name: any, key: any) { return transaction(name, 'readonly', async (store: any) => (await request(store.get(key))) || null); }
export function clear(name: any) { return transaction(name, 'readwrite', async (store: any) => { await request(store.clear()); return true; }); }

export function page(name: any, prefix: any, afterKey: any, limit: any) {
  return transaction(name, 'readonly', (store: any) => new Promise<any>((resolve, reject) => {
    const lower = afterKey !== null && afterKey >= prefix ? afterKey : prefix;
    const upper = prefix + '\x7f';
    if (lower >= upper) { resolve([]); return; }
    const range = IDBKeyRange.bound(lower, upper, afterKey !== null && afterKey >= prefix, true);
    const result: any = [];
    const cursor = store.openCursor(range);
    cursor.onerror = () => reject(cursor.error);
    cursor.onsuccess = () => {
      const current = cursor.result;
      if (!current || result.length === limit) { resolve(result); return; }
      result.push(current.value);
      current.continue();
    };
  }));
}

export function write(name: any, mutationsJson: any, fenceKey: any, fenceToken: any) {
  const mutations = JSON.parse(mutationsJson);
  return transaction(name, 'readwrite', async (store: any, tx: any) => {
    const lease = fenceKey ? await request(store.get(fenceKey)) : null;
    const valid = () => !fenceKey || (lease && lease.payload === fenceToken && lease.expiresAtUnixMilliseconds > Date.now());
    if (!valid()) return false;
    for (const mutation of mutations) {
      const current = await request(store.get(mutation.key));
      if ((current?.revision ?? null) !== mutation.expectedRevision) return false;
    }
    if (!valid()) return false;
    for (const mutation of mutations) {
      if (mutation.payload === null) store.delete(mutation.key);
      else store.put({ key: mutation.key, revision: crypto.randomUUID(), payload: mutation.payload,
        expiresAtUnixMilliseconds: mutation.expiresAtUnixMilliseconds });
    }
    // No await or external I/O between this last fence check and queued writes/commit.
    if (!valid()) { tx.abort(); throw new Error('Execution fence expired before commit.'); }
    return true;
  });
}
