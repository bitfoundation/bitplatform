// Bsync's browser coordination, independent of where replicas are stored: wake-ups on network and visibility changes,
// a BroadcastChannel between tabs and the Web Locks replication lease. All protocol logic stays in .NET.

function fail(code: any, message: any) {
  const error = new Error(`Bsync:${code}:${message}`);
  error.name = "BsyncStoreError";
  return error;
}

// ---- Lifecycle: ask .NET to sync when the network returns or the tab becomes visible again (timers may have
// been throttled or frozen while it was hidden). navigator.onLine is never treated as proof the server is up.
const watches = new Map();
let nextWatch = 1;

export function watchLifecycle(dotnetRef: any) {
  const wake = () => dotnetRef.invokeMethodAsync("Wake").catch(() => { });
  const report = () => dotnetRef.invokeMethodAsync("Visibility", document.visibilityState === "visible").catch(() => { });
  const onVisibility = () => { report(); if (document.visibilityState === "visible") wake(); };
  report();
  window.addEventListener("online", wake);
  document.addEventListener("visibilitychange", onVisibility);
  const id = nextWatch++;
  watches.set(id, () => {
    window.removeEventListener("online", wake);
    document.removeEventListener("visibilitychange", onVisibility);
  });
  return id;
}

export function unwatchLifecycle(id: any) {
  const stop = watches.get(id);
  if (stop) {
    watches.delete(id);
    stop();
  }
}

// ---- Cross-tab signals (E1): one BroadcastChannel per replica and collection. A channel object never receives its
// own messages, so a tab hears only the others.
const peerChannels = new Map();
let nextPeer = 1;

export function openPeerChannel(name: any, dotnetRef: any) {
  if (typeof BroadcastChannel === "undefined") return 0;
  const channel = new BroadcastChannel(`bsync-peers-${name}`);
  channel.onmessage = event => {
    const data = event.data;
    if (!data || !Number.isInteger(data.signal) || !Array.isArray(data.ids)) return;
    dotnetRef.invokeMethodAsync("Receive", data.signal, data.ids.filter((id: any) => typeof id === "string")).catch(() => { });
  };
  const id = nextPeer++;
  peerChannels.set(id, channel);
  return id;
}

export function postPeerMessage(id: any, signal: any, ids: any) {
  try { peerChannels.get(id)?.postMessage({ signal, ids }); } catch { /* a hint; the next tick or interval covers it */ }
}

export function closePeerChannel(id: any) {
  const channel = peerChannels.get(id);
  if (channel) {
    peerChannels.delete(id);
    channel.close();
  }
}

// ---- Tab ownership (Web Locks). The lock is released when the holder releases it, or when its tab closes
// or crashes, so a stale owner cannot keep it.
const leases = new Map();
let nextLease = 1;

export async function tryAcquireLease(name: any) {
  if (!navigator.locks) throw fail("unavailable", "Web Locks are not available in this browser.");
  let release;
  const released = new Promise<any>((resolve) => { release = resolve; });
  const acquired = await new Promise<any>((resolve, reject) => {
    navigator.locks.request(name, { ifAvailable: true }, (lock) => {
      if (!lock) {
        resolve(false);
        return undefined;
      }
      resolve(true);
      return released;
    }).catch((error) => {
      // A refused request (for example a SecurityError in an opaque origin) must settle (A7); after a grant this no-ops.
      reject(fail("unavailable", `Web Locks refused the request (${(error && error.name) || error}).`));
    });
  });
  if (!acquired) return 0;
  const id = nextLease++;
  leases.set(id, release);
  return id;
}

export function releaseLease(id: any) {
  const release = leases.get(id);
  if (release) {
    leases.delete(id);
    release();
  }
}

// ---- Storage: the origin's quota and its protection from eviction (navigator.storage), whatever keeps the replicas
// in it. The estimate is [usage, quota], -1 where the browser gives none.
export async function estimate() {
  if (!navigator.storage?.estimate) return [-1, -1];
  const value = await navigator.storage.estimate();
  const safe = (number: any) => Number.isSafeInteger(number) && number >= 0 ? number : -1;
  return [safe(value.usage), safe(value.quota)];
}

export async function persisted() {
  return !!(navigator.storage?.persisted && await navigator.storage.persisted());
}

export async function requestPersistence() {
  return !!(navigator.storage?.persist && await navigator.storage.persist());
}
