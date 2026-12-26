// bit BevTools browser bridge and page hub.
//
// Every BevTools runtime on the page - a Blazor Server circuit, the WebAssembly runtime, both at once in a Web App -
// attaches here as a target through its panel. The hub keeps the page-level facts only the browser knows (JS errors,
// failed resource loads, CSP violations, online/visibility, reconnect state, enhanced navigation, WebSocket/SignalR
// traffic) and reports them to every target; it routes JS -> .NET call statistics to the runtime that received the
// call; and it exposes the targets to external frontends - the companion window and the browser extension - through
// window.__BIT_BEVTOOLS__, with the protocol each target answers in .NET.
// It is loaded as an ES module by the BevTools panel; nothing runs until attach() is called.

interface BevShortcut {
    ctrl: boolean;
    shift: boolean;
    alt: boolean;
    meta: boolean;
    key: string;
}

interface BevJsCallEntry {
    identifier: string;
    args: number;
    sync: boolean;
    at: number;
    durationMs?: number;
    error?: string;
    /** How long before the report the call was made, by the page's clock: a server's clock is not the browser's. */
    ageMs?: number;
    /** Made while a requestAnimationFrame callback ran: what tells a per-frame loop from a burst of events or a timer. */
    frame?: boolean;
    /**
     * How many calls the entry stands for, when a report window held more than it keeps one by one: calls alike in
     * everything else the entry says (see foldKey). durationMs is then the longest of them, totalMs their sum, and at
     * the time of the first.
     */
    count?: number;
    totalMs?: number;
}

interface BevStorageEntry {
    key: string | null;
    size: number;
    preview: string;
    redacted: boolean;
}

interface BevAttachOptions {
    /** The panel's own name for this attach: it detaches by it, whether or not the attach's answer ever reached it. */
    key?: string;
    shortcut?: string;
    trackJsToDotNet?: boolean;
    trackTraffic?: boolean;
    trackResponsiveness?: boolean;
    sensitivePatterns?: string[];
    sessionId?: number;
    /** The id the runtime knows this module by: over a circuit, every call .NET makes into it names that id. */
    moduleObjectId?: number | null;
    platform?: string | null;
    renderMode?: string | null;
    label?: string;
}

/** What a frontend is told about one runtime on the page. */
export interface BevTargetInfo {
    id: string;
    sessionId: number | null;
    platform: string | null;
    renderMode: string | null;
    label: string;
    attachedAt: number;
}

interface BevTarget extends BevTargetInfo {
    key: string | null;
    ref: any;
    moduleObjectId: number | null;
    jsToDotNetBatch: BevJsCallEntry[];
    /** The calls of the report window past MAX_JS_CALLS_PER_REPORT, one entry per kind of call (foldKey). */
    jsToDotNetFolded: Map<string, BevJsCallEntry>;
    /** The calls of the report window past MAX_FOLDED_ENTRIES kinds of call: counted only. */
    jsToDotNetUnlisted: number;
    flushTimer: ReturnType<typeof setTimeout> | null;
    /** Reconnect states that arrived while the circuit was down, delivered in order once it is back. */
    pendingReconnectStates: any[][];
    /** Whether this runtime wants the page's long frames and interactions: the observers run while any attached one does. */
    trackResponsiveness: boolean;
    /** Whether this runtime wants the page's WebSocket traffic: it is counted while any attached one does. */
    trackTraffic: boolean;
}

interface BevMessageStat {
    count: number;
    bytes: number;
    maxBytes: number;
}

/** One WebSocket the page holds, as BevTools observed it. Payloads are never kept: only sizes and message kinds. */
export interface BevSocketStats {
    id: number;
    url: string;
    kind: "blazor-circuit" | "signalr" | "websocket";
    protocol: string | null;
    openedAt: number | null;
    observedFrom: number;
    closedAt: number | null;
    closeCode: number | null;
    closeReason: string | null;
    sent: BevMessageStat;
    received: BevMessageStat;
    own: BevMessageStat;
    messages: { [key: string]: BevMessageStat };
    /** The application's render batches; batches that changed only BevTools' own UI are counted in `bevTools` and `own`. */
    renderBatches: { count: number; bytes: number; maxBytes: number; applyMs: number; maxApplyMs: number; pending: number; bevTools: number };
    largest: { direction: string; kind: string; bytes: number; at: number }[];
}

let shortcut: BevShortcut | null = null;
let sensitivePatterns: string[] = [];
let originalInvokeAsync: any = null;
let originalInvoke: any = null;
let originalObjectInvokeAsync: any = null;
let originalObjectInvoke: any = null;
let originalRequestAnimationFrame: any = null;
// How many requestAnimationFrame callbacks are running (a callback can call into another's code, never nest frames).
let animationFrameDepth = 0;
let originalSend: any = null;
let originalWebSocket: any = null;
let trafficTimer: ReturnType<typeof setInterval> | null = null;
let trafficVersion = 0;
let reportedTrafficVersion = 0;
let nextTargetId = 0;
let enhancedLoadHandler: (() => void) | null = null;
let hubGeneration = 0;
const targets = new Map<string, BevTarget>();
const listeners: (() => void)[] = [];
const subscribers = new Set<(event: { type: string; [key: string]: any }) => void>();

function on(target: EventTarget, type: string, handler: (e: any) => void, options?: boolean | AddEventListenerOptions) {
    target.addEventListener(type, handler, options);
    listeners.push(() => target.removeEventListener(type, handler, options));
}

// The page's circuit sockets, open or not. Kept apart from what the traffic reports count: whether a Server runtime can
// be reached has to be known for as long as one is attached, also after the last runtime that wanted the traffic left.
const circuits = new Map<any, { open: boolean; unlisten: () => void }>();

function watchCircuit(socket: any) {
    if (circuits.has(socket) || classify(String(socket.url || "")) !== "blazor-circuit") return;
    // The closed ones say nothing any more once there is a newer one.
    circuits.forEach((c, s) => { if (!c.open) unwatchCircuit(s); });
    const onClose = () => { circuit.open = false; };
    const circuit = { open: true, unlisten: () => socket.removeEventListener("close", onClose) };
    socket.addEventListener("close", onClose);
    circuits.set(socket, circuit);
}

function unwatchCircuit(socket: any) {
    const circuit = circuits.get(socket);
    circuits.delete(socket);
    try { circuit?.unlisten(); } catch { /* never break the app's socket */ }
}

/**
 * Whether the page's Blazor circuit has no open connection: a circuit socket was seen, and every one seen is closed
 * (a circuit that ended, or one between a dropped connection and its reconnect). A call into a Server runtime then
 * goes nowhere - Blazor's send fails where nothing catches it, an unhandled rejection on the application's page, and
 * the call's own promise never settles. Pages on another transport have no socket to judge by and are never "down".
 */
function circuitDown(): boolean {
    return circuits.size > 0 && !Array.from(circuits.values()).some(c => c.open);
}

const unreachable = (target: BevTarget) => target.platform === "Server" && circuitDown();

function invoke(target: BevTarget, method: string, ...args: any[]) {
    if (unreachable(target)) return;
    try {
        const p = target.ref.invokeMethodAsync(method, ...args);
        if (p && p.catch) p.catch(() => { /* circuit gone */ });
    } catch { /* ignore */ }
}

/** Page-level facts belong to the page, not to one runtime: every runtime on it hears them. */
function broadcast(method: string, ...args: any[]) {
    targets.forEach(t => invoke(t, method, ...args));
}

function notify(event: { type: string; [key: string]: any }) {
    subscribers.forEach(s => { try { s(event); } catch { /* a frontend's own failure */ } });
}

function parseShortcut(text: string | undefined): BevShortcut {
    const parts = (text || "Ctrl+Shift+D").split("+").map(p => p.trim().toLowerCase());
    return {
        ctrl: parts.includes("ctrl") || parts.includes("control"),
        shift: parts.includes("shift"),
        alt: parts.includes("alt"),
        meta: parts.includes("meta") || parts.includes("cmd"),
        key: parts[parts.length - 1],
    };
}

function matchesShortcut(e: KeyboardEvent) {
    if (!shortcut) return false;
    return e.ctrlKey === shortcut.ctrl && e.shiftKey === shortcut.shift && e.altKey === shortcut.alt && e.metaKey === shortcut.meta
        && (e.key || "").toLowerCase() === shortcut.key;
}

function isPaletteShortcut(e: KeyboardEvent) {
    return (e.ctrlKey || e.metaKey) && !e.shiftKey && !e.altKey && (e.key || "").toLowerCase() === "k";
}

function isPanelOpen() {
    return !!(document.querySelector && document.querySelector(".bev-root .bev-panel"));
}

/** The runtime a keystroke belongs to: the one whose panel is open, else the one attached last. */
function focusedTarget(): BevTarget | null {
    let last: BevTarget | null = null;
    let open: BevTarget | null = null;
    targets.forEach(t => {
        last = t;
        const root = document.querySelector ? document.querySelector(`.bev-root[data-bev-target="${t.id}"] .bev-panel`) : null;
        if (root) open = t;
    });
    return open || last;
}

// ----- redaction (kept in step with BevToolsRedactor) -----

const REDACTED = "«redacted»";

// A JSON Web Token is a credential whatever key it is stored under, and "user"/"profile"/"session" are far more
// common key names for one than "token" is.
function looksLikeSecret(value: string) {
    if (containsJwt(value)) return true;
    if (/\bBearer\s+\S+/i.test(value)) return true;
    if (/-----BEGIN [A-Z ]*PRIVATE KEY-----/i.test(value)) return true;
    if (/\b(?:AKIA[0-9A-Z]{16}|gh[pousr]_[A-Za-z0-9]{30,}|xox[abposr]-[A-Za-z0-9-]{10,}|[rs]k_(?:live|test)_[A-Za-z0-9]{16,})\b/.test(value)) return true;
    return /(?:password|passwd|pwd|(?:^|[^a-z0-9])t?otp|api[_-]?key|access[_-]?key|account[_-]?key|access[_-]?token|id[_-]?token|refresh[_-]?token|authorization|client[_-]?secret|connectionstring|token|secret|credential|cookie|private[_ -]?key)"?\s*[:=]/i.test(value);
}

// A header of "ey" and six or more base64url characters, a dot, a payload of six or more, a dot - TryFindJwt in
// BevToolsRedactor, scanned the same way, run by run. The header starts a run, or, when the payload starts with "eyJ" (the {"
// every token's JSON starts with), it is the first "eyJ" inside the run: a token right after an escape ("%3DeyJ…",
// "\neyJ…") runs into the characters before it. An "ey" inside a run without such a payload is part of a word
// ("survey_results.annual_report.pdf", "monkey-business.example-site.com"), not a token. A pattern tried from every "ey"
// of a long run ("eyey…") would take quadratic time.
function containsJwt(value: string) {
    const runEnd = (index: number) => {
        for (let c = value.charCodeAt(index); (c >= 65 && c <= 90) || (c >= 97 && c <= 122) || (c >= 48 && c <= 57) || c === 95 || c === 45; c = value.charCodeAt(++index));
        return index;
    };
    for (let header = 0; header < value.length;) {
        const headerEnd = runEnd(header);
        if (headerEnd - header >= 8 && value[headerEnd] === ".") {
            const payload = headerEnd + 1;
            const payloadEnd = runEnd(payload);
            // The search for "eyJ" stops at the payload's at the latest; one with six characters after its "ey" before
            // the dot starts at headerEnd - 8 at the latest.
            if (payloadEnd - payload >= 6 && value[payloadEnd] === "."
                && (value.startsWith("ey", header) || (value.startsWith("eyJ", payload) && value.indexOf("eyJ", header) <= headerEnd - 8))) {
                return true;
            }
        }
        // The run after the dot can be the header of the next candidate.
        header = headerEnd + 1;
    }
    return false;
}

let prefetchedStylesheet: CSSStyleSheet | null = null;
let pendingStylesheet: Promise<boolean> | null = null;

/**
 * BevToolsLoader.PrefetchAsync: puts the panel's stylesheet into the page before the panel exists, so the panel needs no
 * link of its own - which would request it again, and fail offline. Every rule of it is scoped under .bev-root, so it
 * changes nothing else; it stays for the page's life. It is a constructed stylesheet in document.adoptedStyleSheets, not
 * a link: enhanced navigation makes the document's head the server's, removing every element a script added there, and
 * the panel would be left without its styles. (The stylesheet holds no url() or @import, which a constructed one would
 * resolve against the page.) Resolves to whether the stylesheet is in the page this way; where the browser cannot adopt a
 * stylesheet it is not, and the panel keeps linking it itself.
 */
export function prefetchStylesheet(href: string): Promise<boolean> {
    if (prefetchedStylesheet) return Promise.resolve(true);
    // Calls while one fetches share it, so the page adopts the stylesheet once; a failed one is forgotten, and the next
    // call tries again.
    return pendingStylesheet ??= adoptStylesheet(href).finally(() => pendingStylesheet = null);
}

async function adoptStylesheet(href: string): Promise<boolean> {
    const doc = document as Document & { adoptedStyleSheets?: CSSStyleSheet[] };
    if (!("adoptedStyleSheets" in document) || typeof CSSStyleSheet !== "function" || typeof (CSSStyleSheet.prototype as any).replaceSync !== "function") {
        return false;
    }
    const url = new URL(href, document.baseURI).href;
    const response = await fetch(url);
    if (!response.ok) throw new Error("The BevTools stylesheet could not be fetched: " + url + " (" + response.status + ")");
    const sheet = new CSSStyleSheet();
    sheet.replaceSync(await response.text());
    doc.adoptedStyleSheets = [...(doc.adoptedStyleSheets || []), sheet];
    prefetchedStylesheet = sheet;
    return true;
}

function isSensitiveName(name: string) {
    return sensitivePatterns.some(p => matchesSensitivePattern(name, p));
}

/** BevToolsRedactor.WordPatterns: the patterns that hide inside ordinary words, matched only where a word starts or ends. */
const WORD_PATTERNS = ["otp", "ssn"];

/** The patterns as BevToolsRedactor keeps them: trimmed, without empty ones, and in lower case for matching. */
function normalizePatterns(patterns: unknown[] | null | undefined) {
    return (patterns || []).map(p => String(p).trim().toLowerCase()).filter(p => p.length > 0);
}

/**
 * BevToolsRedactor.MatchesPattern: case-insensitively, anywhere in the name, except one of WORD_PATTERNS, which matches
 * only where the match starts or ends a word ("otp" in "userOtp" and "otp_code", not in "NotPublished"). An empty
 * pattern matches nothing. `pattern` is lower case.
 */
export function matchesSensitivePattern(name: string, pattern: string) {
    name = name || "";
    if (!pattern) return false;
    const wordOnly = WORD_PATTERNS.indexOf(pattern) >= 0;
    for (let at = indexOfIgnoreCase(name, pattern, 0); at >= 0; at = indexOfIgnoreCase(name, pattern, at + 1)) {
        if (!wordOnly || isWordBoundary(name, at) || isWordBoundary(name, at + pattern.length)) return true;
    }
    return false;
}

/**
 * Where lower case `pattern` occurs in `name`, compared character by character as C#'s OrdinalIgnoreCase does, so the
 * index is one into `name` itself: name.toLowerCase() may be longer than name ("İ" becomes two code units), and its
 * indexes would then point at other characters of name.
 */
function indexOfIgnoreCase(name: string, pattern: string, from: number) {
    outer: for (let at = from; at + pattern.length <= name.length; at++) {
        for (let i = 0; i < pattern.length; i++) {
            const c = name[at + i];
            if (c !== pattern[i] && c.toLowerCase() !== pattern[i]) continue outer;
        }
        return at;
    }
    return -1;
}

function isWordBoundary(name: string, at: number) {
    if (at <= 0 || at >= name.length) return true;
    const before = name[at - 1], after = name[at];
    const alnum = /[\p{L}\p{N}]/u;
    if (!alnum.test(before) || !alnum.test(after)) return true;
    const upper = (c: string) => c !== c.toLowerCase() && c === c.toUpperCase();
    const lowerCase = (c: string) => c !== c.toUpperCase() && c === c.toLowerCase();
    // A hump (userOtp), or the end of an upper case run before the next word (OTPCode: between P and C).
    return (upper(after) && !upper(before))
        || (upper(before) && upper(after) && at + 1 < name.length && lowerCase(name[at + 1]));
}

/** Query and fragment values whose key looks sensitive, or whose value looks like a token, never leave the hub. */
export function redactUrl(url: string) {
    if (!url) return url;
    const at = url.indexOf("://");
    if (at >= 0) {
        const authorityEnd = url.indexOf("/", at + 3);
        const authority = authorityEnd < 0 ? url.slice(at + 3) : url.slice(at + 3, authorityEnd);
        const userInfo = authority.lastIndexOf("@");
        if (userInfo >= 0) url = url.slice(0, at + 3) + REDACTED + url.slice(at + 3 + userInfo);
    }
    const redactParams = (params: string) => params.split("&").map(part => {
        const eq = part.indexOf("=");
        const key = eq < 0 ? part : part.slice(0, eq);
        let value = "";
        try { value = eq < 0 ? "" : decodeURIComponent(part.slice(eq + 1).replace(/\+/g, " ")); } catch { value = part.slice(eq + 1); }
        let decodedKey = key;
        try { decodedKey = decodeURIComponent(key); } catch { /* keep */ }
        // "id" is SignalR's connection token; "sig" an Azure SAS signature.
        return isSensitiveName(decodedKey) || /^(?:id|sig)$/i.test(decodedKey) || looksLikeSecret(value) ? key + "=" + REDACTED : part;
    }).join("&");
    const hash = url.indexOf("#");
    const beforeHash = hash < 0 ? url : url.slice(0, hash);
    const q = beforeHash.indexOf("?");
    let result = q < 0 ? beforeHash : beforeHash.slice(0, q + 1) + redactParams(beforeHash.slice(q + 1));
    if (hash >= 0) {
        const fragment = url.slice(hash + 1);
        result += "#" + (fragment.indexOf("=") >= 0 ? redactParams(fragment) : fragment);
    }
    return result;
}

// ----- JS -> .NET call tracking -----

// Instance methods blazor.web.js itself invokes: renderer event dispatch, root components and Virtualize (which the
// BevTools panel uses too). They are framework plumbing - UI events have their own timeline entries - not application
// interop, and counting them would make every click and keystroke look like a JS -> .NET call.
const frameworkInstanceMethods = new Set(["DispatchEventAsync", "AddRootComponent", "RemoveRootComponent", "SetRootComponentParameters", "OnSpacerBeforeVisible", "OnSpacerAfterVisible"]);

// Once a Server circuit's connection is down, every report fails inside Blazor with an unhandled rejection carrying
// this SignalR message. Reporting that rejection fails the same way and raises another one: a tight loop that can
// never reach .NET anyway.
function isConnectionDown(err: any) {
    return !!(err && typeof err.message === "string" && err.message.includes("connection is not in the 'Connected' State"));
}

function isOwnRef(ref: any) {
    let own = false;
    targets.forEach(t => { if (t.ref === ref) own = true; });
    return own;
}

function isBevToolsCall(assemblyOrRef: any, method: any) {
    return isOwnRef(assemblyOrRef) || assemblyOrRef === "Bit.BevTools"
        || (typeof method === "string" && method.startsWith("Bit.BevTools."));
}

/**
 * The runtime that receives a call: a DotNetObject knows its call dispatcher, and so does each target's own reference.
 * A static call goes to the default dispatcher, which a page with two runtimes does not have; there it is the only target.
 */
function targetForDispatcher(dispatcher: any): BevTarget | null {
    let match: BevTarget | null = null;
    let only: BevTarget | null = null;
    let count = 0;
    targets.forEach(t => {
        count++;
        only = t;
        if (dispatcher && t.ref && t.ref._callDispatcher === dispatcher) match = t;
    });
    return match || (count === 1 ? only : null);
}

// Everything the hub reports travels on the runtime's own connection, and a Blazor Server circuit closes that
// connection on a message over HubOptions.MaximumReceiveMessageSize (32 KB by default). Every report is therefore sent
// in runs of at most MAX_REPORT_BYTES (the margin covers the hub protocol's envelope, and the second escaping of the
// arguments when that protocol is JSON), and every item of a report is bounded where it is made - the text in it is
// clipped - so that no single item comes near the limit.
export const MAX_REPORT_BYTES = 16 * 1024;
const MAX_JS_CALLS_PER_REPORT = 200;
const MAX_FOLDED_ENTRIES = 100;
const MAX_IDENTIFIER_LENGTH = 200;
const MAX_ERROR_LENGTH = 300;
const encoder = typeof TextEncoder === "function" ? new TextEncoder() : null;

/** The UTF-8 size of a value as JSON, the way it crosses to .NET. */
function jsonBytes(value: any) {
    const json = JSON.stringify(value) ?? "";
    return encoder ? encoder.encode(json).length : json.length * 3;
}

/**
 * Consecutive runs of items, each at most maxBytes as a JSON array. An item larger than maxBytes on its own is left
 * out: sent, it would close the circuit, and with it every report after it. The clipping where items are made keeps
 * each one far under the limit, so this is a last guard, not a way items are lost.
 */
export function splitBySize<T>(items: T[], maxBytes = MAX_REPORT_BYTES): T[][] {
    const runs: T[][] = [];
    let run: T[] = [];
    let size = 2;
    for (const item of items) {
        const bytes = jsonBytes(item) + 1;
        if (bytes + 2 > maxBytes) continue;
        if (run.length > 0 && size + bytes > maxBytes) {
            runs.push(run);
            run = [];
            size = 2;
        }
        run.push(item);
        size += bytes;
    }
    if (run.length > 0) runs.push(run);
    return runs;
}

/**
 * What the calls one folded entry stands for have in common: everything an entry says but its duration and its error
 * message. Their second (the bridge groups calls by it), whether they were made from an animation frame (what tells a
 * per-frame loop), how they were made, and whether they failed: a folded entry is never part failure, part success.
 */
function foldKey(entry: BevJsCallEntry) {
    return entry.identifier + "\n" + Math.floor(entry.at / 1000) + "\n" + (entry.frame ? 1 : 0) + (entry.sync ? 1 : 0) + (entry.error !== undefined ? 1 : 0) + "\n" + entry.args;
}

function foldJsToDotNet(target: BevTarget, entry: BevJsCallEntry) {
    const key = foldKey(entry);
    const folded = target.jsToDotNetFolded.get(key);
    if (folded) {
        folded.count = (folded.count || 1) + 1;
        folded.totalMs = (folded.totalMs || 0) + (entry.durationMs || 0);
        folded.durationMs = Math.max(folded.durationMs || 0, entry.durationMs || 0);
        return;
    }
    if (target.jsToDotNetFolded.size >= MAX_FOLDED_ENTRIES) {
        // More kinds of call in one window than an entry each can be sent for (calls on hundreds of objects, whose
        // identifiers name the object): counted, never named after something they are not.
        target.jsToDotNetUnlisted++;
        return;
    }
    target.jsToDotNetFolded.set(key, { ...entry, count: 1, totalMs: entry.durationMs || 0 });
}

function queueJsToDotNet(target: BevTarget | null, entry: BevJsCallEntry, generation: number) {
    if (!target || generation !== hubGeneration || !targets.has(target.id)) return;
    entry.identifier = clip(entry.identifier, MAX_IDENTIFIER_LENGTH);
    if (entry.error) entry.error = clip(entry.error, MAX_ERROR_LENGTH);
    if (target.jsToDotNetBatch.length < MAX_JS_CALLS_PER_REPORT) target.jsToDotNetBatch.push(entry);
    else foldJsToDotNet(target, entry);
    if (target.flushTimer) return;
    target.flushTimer = setTimeout(() => {
        target.flushTimer = null;
        if (target.jsToDotNetBatch.length === 0) return;
        const batch = target.jsToDotNetBatch.concat(Array.from(target.jsToDotNetFolded.values()));
        const unlisted = target.jsToDotNetUnlisted;
        target.jsToDotNetBatch = [];
        target.jsToDotNetFolded.clear();
        target.jsToDotNetUnlisted = 0;
        const sent = Date.now();
        for (const entry of batch) entry.ageMs = Math.max(0, sent - entry.at);
        for (const run of splitBySize(batch)) invoke(target, "ReportJsToDotNet", run);
        if (unlisted > 0) invoke(target, "ReportUnlistedJsToDotNet", unlisted);
    }, 500);
}

function finishCall(target: BevTarget | null, entry: BevJsCallEntry, start: number, generation: number, err?: any, failed?: boolean) {
    entry.durationMs = performance.now() - start;
    if (failed) entry.error = String(err && err.message ? err.message : err);
    queueJsToDotNet(target, entry, generation);
}

function trackAsync(target: BevTarget | null, identifier: string, argCount: number, call: () => any) {
    const start = performance.now();
    const generation = hubGeneration;
    const entry: BevJsCallEntry = { identifier, args: argCount, sync: false, at: Date.now() };
    if (animationFrameDepth > 0) entry.frame = true;
    let promise: any;
    try {
        promise = call();
    } catch (err) {
        finishCall(target, entry, start, generation, err, true);
        throw err;
    }
    return promise.then((r: any) => {
        finishCall(target, entry, start, generation);
        return r;
    }, (err: any) => {
        finishCall(target, entry, start, generation, err, true);
        throw err;
    });
}

function trackSync(target: BevTarget | null, identifier: string, argCount: number, call: () => any) {
    const start = performance.now();
    const generation = hubGeneration;
    const entry: BevJsCallEntry = { identifier, args: argCount, sync: true, at: Date.now() };
    if (animationFrameDepth > 0) entry.frame = true;
    try {
        const r = call();
        finishCall(target, entry, start, generation);
        return r;
    } catch (err) {
        finishCall(target, entry, start, generation, err, true);
        throw err;
    }
}

function wrapDotNet() {
    const DotNet = (window as any).DotNet;
    if (!DotNet || originalInvokeAsync) return;
    // Each wrapper holds the function it wraps itself: the page can keep a wrapper (a bound invokeMethodAsync in an event
    // listener) that outlives the last detach, which clears the variables unwrapping restores from.
    const invokeAsync = originalInvokeAsync = DotNet.invokeMethodAsync;
    const invokeSync = originalInvoke = DotNet.invokeMethod;
    DotNet.invokeMethodAsync = function (this: any, assemblyName: any, methodIdentifier: string, ...args: any[]) {
        const call = () => invokeAsync.apply(this, [assemblyName, methodIdentifier, ...args]);
        if (isBevToolsCall(assemblyName, methodIdentifier)) return call();
        const isObjectRef = typeof assemblyName !== "string";
        const id = isObjectRef ? "object#" + (assemblyName && assemblyName.__dotNetObject !== undefined ? assemblyName.__dotNetObject : "?") : assemblyName;
        return trackAsync(targetForDispatcher(isObjectRef && assemblyName ? assemblyName._callDispatcher : null), id + "." + methodIdentifier, args.length, call);
    };
    if (invokeSync) {
        DotNet.invokeMethod = function (this: any, assemblyName: any, methodIdentifier: string, ...args: any[]) {
            const call = () => invokeSync.apply(this, [assemblyName, methodIdentifier, ...args]);
            if (isBevToolsCall(assemblyName, methodIdentifier)) return call();
            return trackSync(targetForDispatcher(null), assemblyName + "." + methodIdentifier, args.length, call);
        };
    }

    // Calls on a DotNetObjectReference (dotNetRef.invokeMethodAsync("OnTick")) go straight to the call dispatcher and
    // never pass through DotNet.invokeMethodAsync, so the instance methods are wrapped as well. The targets' own
    // references are DotNetObjects too; their reports are BevTools traffic, not application calls.
    const proto = DotNet.DotNetObject && DotNet.DotNetObject.prototype;
    if (proto && typeof proto.invokeMethodAsync === "function") {
        const objectInvokeAsync = originalObjectInvokeAsync = proto.invokeMethodAsync;
        proto.invokeMethodAsync = function (this: any, methodIdentifier: string, ...args: any[]) {
            const call = () => objectInvokeAsync.apply(this, [methodIdentifier, ...args]);
            if (isOwnRef(this) || frameworkInstanceMethods.has(methodIdentifier)) return call();
            return trackAsync(targetForDispatcher(this._callDispatcher), "object#" + (this._id ?? "?") + "." + methodIdentifier, args.length, call);
        };
    }
    if (proto && typeof proto.invokeMethod === "function") {
        const objectInvoke = originalObjectInvoke = proto.invokeMethod;
        proto.invokeMethod = function (this: any, methodIdentifier: string, ...args: any[]) {
            const call = () => objectInvoke.apply(this, [methodIdentifier, ...args]);
            if (isOwnRef(this) || frameworkInstanceMethods.has(methodIdentifier)) return call();
            return trackSync(targetForDispatcher(this._callDispatcher), "object#" + (this._id ?? "?") + "." + methodIdentifier, args.length, call);
        };
    }

    // A call is marked as made from an animation frame only when it is: evenly spaced calls at 60 Hz are as often a
    // scroll or pointer handler, or a timer, whose remedy is not the one of a requestAnimationFrame loop. The callback
    // and the id the page gets back are the page's own; only a counter is kept around the call.
    if (typeof window.requestAnimationFrame === "function" && !originalRequestAnimationFrame) {
        originalRequestAnimationFrame = window.requestAnimationFrame;
        const original = originalRequestAnimationFrame;
        window.requestAnimationFrame = function (this: any, callback: FrameRequestCallback) {
            if (typeof callback !== "function") return original.call(this, callback);
            return original.call(this, function (this: any, time: DOMHighResTimeStamp) {
                animationFrameDepth++;
                try {
                    return callback.call(this, time);
                } finally {
                    animationFrameDepth--;
                }
            });
        };
    }
}

function unwrapDotNet() {
    const DotNet = (window as any).DotNet;
    if (!DotNet || !originalInvokeAsync) return;
    DotNet.invokeMethodAsync = originalInvokeAsync;
    if (originalInvoke) DotNet.invokeMethod = originalInvoke;
    const proto = DotNet.DotNetObject && DotNet.DotNetObject.prototype;
    if (proto && originalObjectInvokeAsync) proto.invokeMethodAsync = originalObjectInvokeAsync;
    if (proto && originalObjectInvoke) proto.invokeMethod = originalObjectInvoke;
    if (originalRequestAnimationFrame) window.requestAnimationFrame = originalRequestAnimationFrame;
    originalRequestAnimationFrame = null;
    originalInvokeAsync = null;
    originalInvoke = null;
    originalObjectInvokeAsync = null;
    originalObjectInvoke = null;
}

// ----- WebSocket / SignalR traffic -----

const RECORD_SEPARATOR = "\x1e";
const LARGE_MESSAGE = 64 * 1024;
const MAX_MESSAGE_KINDS = 30;
const MAX_MESSAGE_KIND_LENGTH = 80;
const sockets = new Map<any, BevSocketStats>();
// The listeners each tracked socket was given, removed when it stops being tracked: a socket outliving a detach (the
// circuit itself) would otherwise keep decoding every frame for a session that is gone.
const socketCleanups = new Map<any, () => void>();
let nextSocketId = 0;
// A Blazor event raised in BevTools' own UI (a click on a tab, typing in a filter) reaches a circuit as an ordinary
// DispatchEventAsync message. It is marked while the browser dispatches the event; Blazor sends it before any timer
// runs, so the message sent meanwhile is the one that carries it.
let ownEventPending = false;
let ownEventTimer: ReturnType<typeof setTimeout> | null = null;
const OWN_EVENT_TYPES = ["click", "dblclick", "input", "change", "keydown", "keyup", "keypress", "mousedown", "mouseup", "pointerdown", "pointerup", "focusin", "focusout", "submit", "wheel"];

function markOwnEvent(e: Event) {
    if (!inBevTools(e.target as Node) || inOverlay(e.target as Node)) return;
    ownEventPending = true;
    ownEventTimer ??= setTimeout(() => { ownEventPending = false; ownEventTimer = null; }, 0);
}

// SignalR invocation ids of the reports BevTools makes over a circuit, so their completions count as its own too.
const ownInvocations = new Set<string>();
// The async handles of the calls a circuit made into this module (an attach, a download, a storage read), so the
// browser's reply to each counts as BevTools' own too.
const ownJsCalls = new Set<number>();
const pendingRenderBatches = new Map<string, { at: number; bytes: number; size: number }>();
// Acknowledgements decoded before their batch: SignalR applies a batch and the browser acknowledges it while the frame
// is still being dispatched, before this module's listener for that frame runs. The DOM changes are classified then,
// when they are the batch's, and the batch is settled once its frame is decoded.
const acknowledgedEarly = new Map<string, { at: number; dom: "bevtools" | "app" | "none"; size: number }>();
let frameArrivedAt: number | null = null;

/** A render batch and its acknowledgement, once both are known: BevTools' own when it changed only the panel. */
function settleRenderBatch(s: BevSocketStats, dom: "bevtools" | "app" | "none", batchBytes: number, batchSize: number, ackSize: number, applyMs: number) {
    if (dom === "bevtools") {
        s.renderBatches.bevTools++;
        add(s.own, batchSize);
        add(s.own, ackSize);
        return;
    }

    noteRenderBatch(s, batchBytes, batchSize, applyMs >= 0 ? applyMs : null);
    noteMessage(s, "→", "OnRenderCompleted", ackSize);
}

/** An application render batch: its size, the time the browser took to apply it, and its message. */
function noteRenderBatch(s: BevSocketStats, batchBytes: number, messageSize: number, applyMs: number | null) {
    const rb = s.renderBatches;
    rb.count++;
    rb.bytes += batchBytes;
    if (batchBytes > rb.maxBytes) rb.maxBytes = batchBytes;
    if (applyMs !== null) {
        rb.applyMs += applyMs;
        if (applyMs > rb.maxApplyMs) rb.maxApplyMs = applyMs;
    }
    noteMessage(s, "←", "JS.RenderBatch", messageSize);
}

// Which part of the page the DOM changed in since the last render batch was decoded: BevTools' panel, the app, or
// both. A render batch is applied while its frame is being dispatched, before this module decodes that frame, so a
// batch whose changes stayed inside .bev-root rendered nothing but BevTools' own UI. Anything that touched the app's
// DOM - or any change between frames that is not BevTools' - counts as the app's, which errs towards reporting.
let domObserver: MutationObserver | null = null;
let bevToolsDomChanged = false;
let appDomChanged = false;

function inBevTools(node: Node | null): boolean {
    const element = node && (node.nodeType === 1 ? node as Element : node.parentElement);
    return !!(element && typeof element.closest === "function" && element.closest(".bev-root"));
}

/**
 * A write that left the value as it was: page scripts that react to every render (a MutationObserver re-applying a
 * heading's anchor, a theme script re-setting a class) do this to the app's DOM whenever BevTools' panel renders,
 * and it changes nothing. Found in a real browser, where it made every panel render look like the app's.
 */
function isNoOp(record: MutationRecord) {
    if (record.type === "attributes" && record.attributeName) {
        return (record.target as Element).getAttribute(record.attributeName) === record.oldValue;
    }
    if (record.type === "characterData") {
        return (record.target as CharacterData).data === record.oldValue;
    }
    return false;
}

/** The page overlay: outlines and render flashes, drawn over the app and changed by neither the app nor a batch. */
function inOverlay(node: Node | null): boolean {
    const element = node && (node.nodeType === 1 ? node as Element : node.parentElement);
    return !!(element && typeof element.closest === "function" && element.closest(".bev-overlay"));
}

function noteMutations(records: MutationRecord[]) {
    for (const record of records) {
        // Outlines appear and fade while batches arrive. Counting them as BevTools' DOM would make an app batch that
        // changed nothing - the wasted render flashing exists to show - look like the panel's.
        if (inOverlay(record.target)) continue;
        // The error bar's height on the panel's root (raiseAbove) is the hub's own write, made by no batch at all.
        if (record.type === "attributes" && record.attributeName === "style" && (record.target as Element).classList.contains("bev-root")) continue;
        if (record.type === "childList") {
            const changed = [...Array.from(record.addedNodes), ...Array.from(record.removedNodes)];
            if (changed.length > 0 && changed.every(n => n.nodeType === 1 && (n as Element).classList && (n as Element).classList.contains("bev-overlay"))) continue;
        }
        if (inBevTools(record.target)) {
            bevToolsDomChanged = true;
            continue;
        }
        if (isNoOp(record)) {
            continue;
        }
        // The panel itself appearing or going away: its parent is the app's, the nodes are BevTools'.
        const nodes = [...Array.from(record.addedNodes), ...Array.from(record.removedNodes)];
        if (record.type === "childList" && nodes.length > 0 && nodes.every(n => n.nodeType === 1 && (n as Element).classList && (n as Element).classList.contains("bev-root"))) {
            bevToolsDomChanged = true;
        } else {
            appDomChanged = true;
        }
    }
}

function takeDomChanges(): "bevtools" | "app" | "none" {
    if (domObserver) noteMutations(domObserver.takeRecords());
    const result = appDomChanged ? "app" : bevToolsDomChanged ? "bevtools" : "none";
    appDomChanged = false;
    bevToolsDomChanged = false;
    return result;
}

function observeDom() {
    if (domObserver || typeof MutationObserver === "undefined" || !document.documentElement) return;
    domObserver = new MutationObserver(noteMutations);
    domObserver.observe(document.documentElement, { subtree: true, childList: true, attributes: true, characterData: true, attributeOldValue: true, characterDataOldValue: true });
}

function stopObservingDom() {
    domObserver?.disconnect();
    domObserver = null;
    appDomChanged = false;
    bevToolsDomChanged = false;
}

// Blazor's own error bar (#blazor-error-ui) runs along the bottom, where the badge and the panel are, so .bev-root carries
// the bar's height while it shows and the stylesheet keeps both above it. (The stylesheet has a one-line bar's height of
// its own for a page this module never attached to.) Of the bar its style and its size are watched, of the window its
// size; of the page only added and removed nodes and ids, since a layout can render the bar - and Blazor the panel -
// after the hub attached.
const ERROR_BAR_HEIGHT = "--bev-error-bar";
let errorBarObserver: MutationObserver | null = null;
let errorBarSizeObserver: ResizeObserver | null = null;
let errorBar: HTMLElement | null = null;
/** The roots raised now. One that left the document comes down at once, and is raised again if it comes back. */
const raisedRoots = new Set<HTMLElement>();

function watchPageForErrorBar() {
    errorBarObserver!.observe(document.documentElement, { subtree: true, childList: true, attributes: true, attributeFilter: ["id"] });
}

function noteErrorBar() {
    if (!errorBarObserver) return;
    const bar = document.getElementById("blazor-error-ui");
    if (bar !== errorBar) {
        // An observer cannot let go of one node: disconnecting is what drops the bar that was replaced.
        errorBarObserver.disconnect();
        errorBarSizeObserver?.disconnect();
        watchPageForErrorBar();
        if (bar) {
            errorBarObserver.observe(bar, { attributes: true, attributeFilter: ["style"] });
            // The border box, as offsetHeight measures: padding that changes alone leaves the content box as it was.
            errorBarSizeObserver?.observe(bar, { box: "border-box" });
        }
        errorBar = bar;
    }
    // Blazor shows the bar with an inline display: block and its dismiss button hides it with display: none. Half the
    // window at most: an application's bar that fills the page must not push the panel out of it.
    raiseAbove(bar && bar.style.display === "block" ? Math.min(bar.offsetHeight, Math.floor(window.innerHeight / 2)) : 0);
}

function raiseAbove(height: number) {
    raisedRoots.forEach(root => {
        if (height > 0 && root.isConnected) return;
        root.style.removeProperty(ERROR_BAR_HEIGHT);
        raisedRoots.delete(root);
    });
    if (height > 0) {
        const value = height + "px";
        document.querySelectorAll<HTMLElement>(".bev-root:not(.bev-overlay)").forEach(root => {
            if (root.style.getPropertyValue(ERROR_BAR_HEIGHT) !== value) root.style.setProperty(ERROR_BAR_HEIGHT, value);
            raisedRoots.add(root);
        });
    }
}

function observeErrorBar() {
    if (errorBarObserver || typeof MutationObserver === "undefined" || !document.documentElement) return;
    errorBarObserver = new MutationObserver(noteErrorBar);
    // A bar whose text wraps when the window narrows grows without a change of its style.
    if (typeof ResizeObserver === "function") errorBarSizeObserver = new ResizeObserver(noteErrorBar);
    // Half the window is the most the panel is raised by, and a window can get lower without the bar changing.
    window.addEventListener("resize", noteErrorBar);
    watchPageForErrorBar();
    noteErrorBar();
}

function stopObservingErrorBar() {
    if (!errorBarObserver) return;
    errorBarObserver.disconnect();
    errorBarObserver = null;
    errorBarSizeObserver?.disconnect();
    errorBarSizeObserver = null;
    window.removeEventListener("resize", noteErrorBar);
    errorBar = null;
    raiseAbove(0);
}

function stat(): BevMessageStat {
    return { count: 0, bytes: 0, maxBytes: 0 };
}

function add(s: BevMessageStat, bytes: number) {
    s.count++;
    s.bytes += bytes;
    if (bytes > s.maxBytes) s.maxBytes = bytes;
}

function classify(url: string): BevSocketStats["kind"] {
    try {
        const path = new URL(url, location.href).pathname;
        if (/\/_blazor\/?$/i.test(path)) return "blazor-circuit";
    } catch { /* relative or invalid: fall through */ }
    return /[?&]id=/.test(url) ? "signalr" : "websocket";
}

function socketStats(socket: any, observedFromOpen: boolean): BevSocketStats {
    let s = sockets.get(socket);
    if (!s) {
        const url = String(socket.url || "");
        s = {
            id: ++nextSocketId,
            url: clip(redactUrl(url), 500),
            kind: classify(url),
            protocol: null,
            openedAt: observedFromOpen ? Date.now() : null,
            observedFrom: Date.now(),
            closedAt: null,
            closeCode: null,
            closeReason: null,
            sent: stat(),
            received: stat(),
            own: stat(),
            messages: {},
            renderBatches: { count: 0, bytes: 0, maxBytes: 0, applyMs: 0, maxApplyMs: 0, pending: 0, bevTools: 0 },
            largest: [],
        };
        sockets.set(socket, s);
        watchCircuit(socket);
        const stats = s;
        const onMessage = (e: MessageEvent) => {
            // When the frame arrived: an existing socket's own handler (SignalR's) runs before this listener and has
            // already applied a render batch by now, so the time the batch took is measured from the event's time.
            frameArrivedAt = typeof e.timeStamp === "number" && e.timeStamp > 0 ? e.timeStamp : performance.now();
            try {
                onFrame(stats, "←", e.data);
            } finally {
                frameArrivedAt = null;
            }
        };
        const onClose = (e: CloseEvent) => {
            stats.closedAt = Date.now();
            stats.closeCode = e.code;
            stats.closeReason = e.reason ? clip(String(e.reason), 200) : null;
            trafficVersion++;
        };
        socket.addEventListener("message", onMessage);
        socket.addEventListener("close", onClose);
        socketCleanups.set(socket, () => {
            socket.removeEventListener("message", onMessage);
            socket.removeEventListener("close", onClose);
        });
        // Bounded: a page that opens sockets in a loop keeps the most recent ones.
        if (sockets.size > 50) {
            const oldest = sockets.keys().next().value;
            forgetSocket(oldest);
            unwatchCircuit(oldest);
        }
        trafficVersion++;
    }
    return s;
}

function forgetSocket(socket: any) {
    const cleanup = socketCleanups.get(socket);
    socketCleanups.delete(socket);
    sockets.delete(socket);
    try { cleanup?.(); } catch { /* never break the app's socket */ }
}

function byteLength(data: any): number {
    if (typeof data === "string") return data.length;
    if (data && typeof data.byteLength === "number") return data.byteLength;
    if (data && typeof data.size === "number") return data.size;
    return 0;
}

function noteMessage(s: BevSocketStats, direction: string, kind: string, bytes: number) {
    // Only application traffic counts as a change worth reporting: BevTools' own reports travel on the same circuit,
    // and counting them as news would make every report schedule the next one.
    trafficVersion++;
    // Message kinds are the application's hub method names: a fixed number per socket, each clipped, the rest counted
    // together - what keeps one socket's stats far under a report's size.
    kind = clip(kind, MAX_MESSAGE_KIND_LENGTH);
    let key = direction + " " + kind;
    if (!s.messages[key] && Object.keys(s.messages).length >= MAX_MESSAGE_KINDS) key = direction + " (other)";
    add(s.messages[key] ||= stat(), bytes);
    if (bytes >= LARGE_MESSAGE) {
        s.largest.push({ direction, kind, bytes, at: Date.now() });
        s.largest.sort((a, b) => b.bytes - a.bytes);
        if (s.largest.length > 5) s.largest.length = 5;
    }
}

function onFrame(s: BevSocketStats, direction: "→" | "←", data: any) {
    const bytes = byteLength(data);
    add(direction === "→" ? s.sent : s.received, bytes);
    try {
        if (typeof data === "string") {
            decodeText(s, direction, data);
        } else if (s.kind !== "websocket" && (data instanceof ArrayBuffer || ArrayBuffer.isView(data))) {
            const view = data instanceof ArrayBuffer ? new Uint8Array(data) : new Uint8Array(data.buffer, data.byteOffset, data.byteLength);
            decodeBinary(s, direction, view);
        } else {
            noteMessage(s, direction, "frame", bytes);
        }
    } catch {
        noteMessage(s, direction, "frame", bytes);
    }
}

function decodeText(s: BevSocketStats, direction: string, text: string) {
    if (s.kind === "websocket" && text.indexOf(RECORD_SEPARATOR) < 0) {
        noteMessage(s, direction, "text", text.length);
        return;
    }
    for (const record of text.split(RECORD_SEPARATOR)) {
        if (!record) continue;
        if (s.protocol === null && record.indexOf('"protocol"') >= 0) {
            const m = /"protocol"\s*:\s*"([^"]+)"/.exec(record);
            // Bounded like a message kind: the page chooses it, and one socket's stats must fit a report.
            s.protocol = m ? clip(m[1], MAX_MESSAGE_KIND_LENGTH) : null;
            noteMessage(s, direction, "handshake", record.length);
            continue;
        }
        // Only the envelope is read: type and target. Arguments - application data - are skipped, never kept.
        const type = /"type"\s*:\s*(\d+)/.exec(record);
        const target = /"target"\s*:\s*"([^"]+)"/.exec(record);
        const kind = describe(type ? +type[1] : -1, target ? target[1] : null);
        if (kind === "BeginInvokeDotNetFromJS" && direction === "→") {
            const args = /"arguments"\s*:\s*\[\s*"([^"]*)"\s*,\s*(null|"[^"]*")\s*,\s*"([^"]*)"\s*,\s*(\d+)/.exec(record);
            if (args && (isOwnObjectId(+args[4]) || (ownEventPending && args[3] === "DispatchEventAsync"))) {
                ownInvocations.add(args[1]);
                add(s.own, record.length);
                continue;
            }
        } else if (kind === "JS.EndInvokeDotNet" && direction === "←") {
            const args = /"arguments"\s*:\s*\[\s*"([^"]*)"/.exec(record);
            if (args && ownInvocations.delete(args[1])) {
                add(s.own, record.length);
                continue;
            }
        } else if (kind === "JS.BeginInvokeJS" && direction === "←") {
            // [asyncHandle, identifier, argsJson, resultType, targetInstanceId]
            const args = /"arguments"\s*:\s*\[\s*(\d+)\s*,\s*"(?:[^"\\]|\\.)*"\s*,\s*"((?:[^"\\]|\\.)*)"\s*,\s*\d+\s*,\s*(\d+)/.exec(record);
            if (args && isOwnModuleCall(+args[3], args[2].slice(0, 256))) {
                rememberOwnJsCall(+args[1]);
                add(s.own, record.length);
                continue;
            }
        } else if (kind === "EndInvokeJSFromDotNet" && direction === "→") {
            const args = /"arguments"\s*:\s*\[\s*(\d+)/.exec(record);
            if (args && ownJsCalls.delete(+args[1])) {
                add(s.own, record.length);
                continue;
            }
        }
        noteMessage(s, direction, kind, record.length);
    }
}

/**
 * A .NET -> JS call over a circuit into BevTools' own module: it names the module's JS object id, which the runtime
 * handed over on attach (or, for the import itself, this module's URL). Only Server runtimes count: a WebAssembly
 * runtime's calls never travel over a socket, and its object ids are numbered apart from a circuit's.
 */
function isOwnModuleCall(targetInstanceId: number | null, argsJson: string | null) {
    if (argsJson && argsJson.indexOf("_content/Bit.BevTools/bit-bevtools.js") >= 0) return true;
    let own = false;
    targets.forEach(t => { if (t.platform === "Server" && t.moduleObjectId !== null && t.moduleObjectId === targetInstanceId) own = true; });
    return own;
}

function rememberOwnJsCall(asyncHandle: number | null) {
    if (asyncHandle === null) return;
    ownJsCalls.add(asyncHandle);
    if (ownJsCalls.size > 256) ownJsCalls.delete(ownJsCalls.values().next().value!);
}

function isOwnObjectId(id: number) {
    let own = false;
    targets.forEach(t => { if (t.ref && t.ref._id === id) own = true; });
    return own;
}

function describe(type: number, target: string | null) {
    switch (type) {
        case 1: return target || "invocation";
        case 2: return "stream item";
        case 3: return "completion";
        case 4: return "stream invocation";
        case 5: return "cancel invocation";
        case 6: return "ping";
        case 7: return "close";
        case 8: return "ack";
        case 9: return "sequence";
        default: return target || "message";
    }
}

// A minimal MessagePack reader, enough for the SignalR envelope (blazorpack is SignalR's MessagePack protocol). It never
// materializes argument values: it skips them, reading only the message type, the target and the ids that tell
// BevTools' own messages and render batches apart.
class Pack {
    constructor(private readonly b: Uint8Array, public o: number, private readonly end: number) { }

    private byte() { if (this.o >= this.end) throw new Error("eof"); return this.b[this.o++]; }

    private uint(n: number) { let v = 0; for (let i = 0; i < n; i++) v = v * 256 + this.byte(); return v; }

    arrayLength(): number {
        const t = this.byte();
        if (t >= 0x90 && t <= 0x9f) return t & 0x0f;
        if (t === 0xdc) return this.uint(2);
        if (t === 0xdd) return this.uint(4);
        throw new Error("not an array");
    }

    int(): number | null {
        const t = this.byte();
        if (t <= 0x7f) return t;
        if (t >= 0xe0) return t - 0x100;
        switch (t) {
            case 0xc0: return null;
            case 0xcc: return this.uint(1);
            case 0xcd: return this.uint(2);
            case 0xce: return this.uint(4);
            case 0xcf: return this.uint(8);
            case 0xd0: { const v = this.uint(1); return v > 0x7f ? v - 0x100 : v; }
            case 0xd1: { const v = this.uint(2); return v > 0x7fff ? v - 0x10000 : v; }
            case 0xd2: { const v = this.uint(4); return v > 0x7fffffff ? v - 0x100000000 : v; }
            case 0xd3: return this.uint(8);
            default: this.o--; this.skip(); return null;
        }
    }

    str(): string | null {
        const t = this.byte();
        let n: number;
        if (t >= 0xa0 && t <= 0xbf) n = t & 0x1f;
        else if (t === 0xd9) n = this.uint(1);
        else if (t === 0xda) n = this.uint(2);
        else if (t === 0xdb) n = this.uint(4);
        else if (t === 0xc0) return null;
        else { this.o--; this.skip(); return null; }
        const start = this.o;
        this.o += n;
        if (this.o > this.end) throw new Error("eof");
        let text = "";
        // Targets and ids are ASCII; anything longer than this is a payload and is not wanted.
        for (let i = start; i < this.o && i - start < 256; i++) text += String.fromCharCode(this.b[i]);
        return text;
    }

    /** The size of a binary value, without reading it: a render batch's size is the size of its bin argument. */
    binLength(): number | null {
        const t = this.byte();
        let n: number;
        if (t === 0xc4) n = this.uint(1);
        else if (t === 0xc5) n = this.uint(2);
        else if (t === 0xc6) n = this.uint(4);
        else { this.o--; this.skip(); return null; }
        this.o += n;
        return n;
    }

    skip(): void {
        const t = this.byte();
        if (t <= 0x7f || t >= 0xe0 || t === 0xc0 || t === 0xc2 || t === 0xc3) return;
        if (t >= 0x80 && t <= 0x8f) { for (let i = 0; i < (t & 0x0f) * 2; i++) this.skip(); return; }
        if (t >= 0x90 && t <= 0x9f) { for (let i = 0; i < (t & 0x0f); i++) this.skip(); return; }
        if (t >= 0xa0 && t <= 0xbf) { this.o += t & 0x1f; return; }
        switch (t) {
            case 0xc4: this.o += this.uint(1); return;
            case 0xc5: this.o += this.uint(2); return;
            case 0xc6: this.o += this.uint(4); return;
            case 0xc7: this.o += this.uint(1) + 1; return;
            case 0xc8: this.o += this.uint(2) + 1; return;
            case 0xc9: this.o += this.uint(4) + 1; return;
            case 0xca: this.o += 4; return;
            case 0xcb: this.o += 8; return;
            case 0xcc: case 0xd0: this.o += 1; return;
            case 0xcd: case 0xd1: this.o += 2; return;
            case 0xce: case 0xd2: this.o += 4; return;
            case 0xcf: case 0xd3: this.o += 8; return;
            case 0xd4: this.o += 2; return;
            case 0xd5: this.o += 3; return;
            case 0xd6: this.o += 5; return;
            case 0xd7: this.o += 9; return;
            case 0xd8: this.o += 17; return;
            case 0xd9: this.o += this.uint(1); return;
            case 0xda: this.o += this.uint(2); return;
            case 0xdb: this.o += this.uint(4); return;
            case 0xdc: { const n = this.uint(2); for (let i = 0; i < n; i++) this.skip(); return; }
            case 0xdd: { const n = this.uint(4); for (let i = 0; i < n; i++) this.skip(); return; }
            case 0xde: { const n = this.uint(2); for (let i = 0; i < n * 2; i++) this.skip(); return; }
            case 0xdf: { const n = this.uint(4); for (let i = 0; i < n * 2; i++) this.skip(); return; }
            default: throw new Error("unknown type " + t);
        }
    }
}

function decodeBinary(s: BevSocketStats, direction: string, bytes: Uint8Array) {
    let offset = 0;
    while (offset < bytes.length) {
        // Each SignalR binary message is prefixed with its length as a VarInt.
        let length = 0, shift = 0, b = 0, n = 0;
        do {
            b = bytes[offset + n];
            length |= (b & 0x7f) << shift;
            shift += 7;
            n++;
        } while ((b & 0x80) !== 0 && n < 5 && offset + n < bytes.length);
        const start = offset + n;
        if (length < 0 || (b & 0x80) !== 0) break;
        const end = Math.min(start + length, bytes.length);
        // Seen mid-stream, after the handshake that names it: a circuit speaks blazorpack, an app's hub MessagePack.
        if (s.protocol === null) s.protocol = s.kind === "blazor-circuit" ? "blazorpack" : "messagepack";
        decodePacked(s, direction, bytes, start, end);
        offset = end;
        if (length === 0) break;
    }
}

function decodePacked(s: BevSocketStats, direction: string, bytes: Uint8Array, start: number, end: number) {
    const size = end - start;
    const r = new Pack(bytes, start, end);
    let kind = "message";
    try {
        const items = r.arrayLength();
        const type = r.int() ?? -1;
        if (type === 1 && items >= 5) {
            r.skip(); // headers
            const invocationId = r.str();
            const target = r.str();
            kind = describe(type, target);
            const argCount = r.arrayLength();
            if (target === "BeginInvokeDotNetFromJS" && argCount >= 4 && direction === "→") {
                const callId = r.str();
                r.skip(); // assembly name
                const method = r.str();
                const objectId = r.int();
                if ((objectId !== null && isOwnObjectId(objectId)) || (ownEventPending && method === "DispatchEventAsync")) {
                    if (callId) ownInvocations.add(callId);
                    add(s.own, size);
                    return;
                }
            } else if (target === "JS.EndInvokeDotNet" && argCount >= 1 && direction === "←") {
                const callId = r.str();
                if (callId && ownInvocations.delete(callId)) {
                    add(s.own, size);
                    return;
                }
            } else if (target === "JS.BeginInvokeJS" && argCount >= 5 && direction === "←") {
                const asyncHandle = r.int();
                r.skip(); // identifier
                const argsJson = r.str();
                r.skip(); // result type
                if (isOwnModuleCall(r.int(), argsJson)) {
                    rememberOwnJsCall(asyncHandle);
                    add(s.own, size);
                    return;
                }
            } else if (target === "EndInvokeJSFromDotNet" && argCount >= 1 && direction === "→") {
                const asyncHandle = r.int();
                if (asyncHandle !== null && ownJsCalls.delete(asyncHandle)) {
                    add(s.own, size);
                    return;
                }
            } else if (target === "JS.RenderBatch" && argCount >= 2 && direction === "←") {
                // Counted once the browser acknowledges it: only then is it known whose DOM it changed.
                const batchId = r.int();
                const batchBytes = r.binLength() ?? size;
                const arrived = frameArrivedAt ?? performance.now();
                if (batchId === null) {
                    noteRenderBatch(s, batchBytes, size, null);
                    return;
                }
                const key = s.id + ":" + batchId;
                const early = acknowledgedEarly.get(key);
                if (early !== undefined) {
                    acknowledgedEarly.delete(key);
                    settleRenderBatch(s, early.dom, batchBytes, size, early.size, early.at - arrived);
                    return;
                }
                pendingRenderBatches.set(key, { at: arrived, bytes: batchBytes, size });
                if (pendingRenderBatches.size > 256) pendingRenderBatches.delete(pendingRenderBatches.keys().next().value!);
                s.renderBatches.pending = pendingRenderBatches.size;
                return;
            } else if (target === "OnRenderCompleted" && argCount >= 1 && direction === "→") {
                const key = s.id + ":" + r.int();
                // The browser sends this right after applying the batch, so the DOM changes since the previous
                // acknowledgement are that batch's. One that changed only BevTools' panel was the panel rendering.
                const dom = takeDomChanges();
                const batch = pendingRenderBatches.get(key);
                if (batch === undefined) {
                    acknowledgedEarly.set(key, { at: performance.now(), dom, size });
                    if (acknowledgedEarly.size > 256) acknowledgedEarly.delete(acknowledgedEarly.keys().next().value!);
                    return;
                }
                pendingRenderBatches.delete(key);
                s.renderBatches.pending = pendingRenderBatches.size;
                settleRenderBatch(s, dom, batch.bytes, batch.size, size, performance.now() - batch.at);
                return;
            }
            void invocationId;
        } else {
            kind = describe(type, null);
        }
    } catch {
        kind = "message";
    }
    noteMessage(s, direction, kind, size);
}

/**
 * Whether the page's sockets are counted now. A wrapper can outlive that - the page keeps the constructor or send it once
 * read, and the hub the constructor for a circuit (unwrapWebSockets) - and counts nothing meanwhile.
 */
const countsTraffic = () => originalSend !== null;

function wrapWebSockets(): boolean {
    const WS = originalWebSocket || (window as any).WebSocket;
    if (!WS) return false;
    if (countsTraffic()) return true;
    // The sockets that exist already (a circuit, an app's hub connection) are found on their first send: SignalR
    // pings every 15 s, so even a quiet connection shows up within that time.
    // The wrappers hold what they wrap themselves, as the ones of DotNet do: SignalR's client keeps the constructor.
    const send = originalSend = WS.prototype.send;
    WS.prototype.send = function (this: any, data: any) {
        if (countsTraffic()) {
            try { onFrame(socketStats(this, false), "→", data); } catch { /* never break the app's socket */ }
        }
        return send.call(this, data);
    };
    if (originalWebSocket) return true;
    // Sockets created from now on are seen from their first frame.
    originalWebSocket = WS;
    const Wrapped = function (this: any, url: string, protocols?: any) {
        // new.target: a class of the application's that extends WebSocket gets an instance of itself.
        const socket = Reflect.construct(WS, protocols === undefined ? [url] : [url, protocols], new.target || WS);
        try {
            if (countsTraffic()) socketStats(socket, true);
            else if (circuits.size > 0) watchCircuit(socket);
        } catch { /* ignore */ }
        return socket;
    } as any;
    Wrapped.prototype = WS.prototype;
    for (const key of ["CONNECTING", "OPEN", "CLOSING", "CLOSED"]) Wrapped[key] = WS[key];
    (window as any).WebSocket = Wrapped;
    return true;
}

/**
 * Gives the page its WebSocket back. While a Server runtime is left whose circuit's socket was seen, the constructor stays
 * wrapped, for one thing only: Blazor reconnects with a new socket, and without seeing it the hub would take the circuit
 * for disconnected ever after.
 */
function unwrapWebSockets() {
    const WS = originalWebSocket || (window as any).WebSocket;
    if (originalSend && WS) WS.prototype.send = originalSend;
    originalSend = null;
    if (circuits.size > 0 && Array.from(targets.values()).some(t => t.platform === "Server")) return;
    if (originalWebSocket) (window as any).WebSocket = originalWebSocket;
    originalWebSocket = null;
    circuits.forEach((_, socket) => unwatchCircuit(socket));
}

/** The traffic the page's WebSockets carried since BevTools attached; sizes and message kinds only. */
export function traffic(): BevSocketStats[] {
    return Array.from(sockets.values()).map(s => ({ ...s, messages: { ...s.messages }, largest: s.largest.slice() }));
}

/**
 * The traffic snapshot in runs that each fit a circuit message. The snapshot replaces the one .NET holds, and .NET
 * reads a socket it has not seen as one that opened and a socket's change to closed as its close, so no socket may be
 * left out of one report and back in the next: every socket goes, in as many parts as it takes, and .NET puts the parts
 * back together before reading them. One socket's stats are bounded (its URL, close reason and message kinds are
 * clipped, its kinds and largest messages counted), so each fits a part.
 */
export function trafficParts(snapshot: BevSocketStats[], maxBytes = MAX_REPORT_BYTES): BevSocketStats[][] {
    const parts = splitBySize(snapshot, maxBytes);
    return parts.length > 0 ? parts : [[]];
}

function reportTraffic() {
    if (reportedTrafficVersion === trafficVersion || targets.size === 0) return;
    reportedTrafficVersion = trafficVersion;
    const parts = trafficParts(traffic());
    targets.forEach(t => {
        if (t.trackTraffic) parts.forEach((part, index) => invoke(t, "ReportTraffic", part, index, parts.length));
    });
    notify({ type: "traffic" });
}

// ----- responsiveness -----

/** A frame the main thread could not paint on time (long animation frame, or long task where that is all there is). */
export interface BevLongFrame {
    /** How long before the report it started, and how long it lasted: the browser's clock is not the runtime's. */
    ageMs: number;
    durationMs: number;
    /** The part of it that kept input waiting: beyond 50 ms per task (long animation frames only; else duration − 50). */
    blockingMs: number;
    /** The longest scripts that ran in it (long animation frames only): what invoked them, where they are. */
    scripts: { invoker: string; type: string; source: string; fn: string; durationMs: number }[];
}

/** One user interaction (Event Timing): from input to the next paint, in its three parts. */
export interface BevInteraction {
    ageMs: number;
    name: string;
    durationMs: number;
    inputDelayMs: number;
    processingMs: number;
    presentationMs: number;
    /** When its event handlers started and ended, as ages: what ran in between ran because of it. */
    processingStartAgeMs: number;
    processingEndAgeMs: number;
    /** The element, by tag, id and class: never its text. Null once it left the page. */
    target: string | null;
    /** The browser's interactionId: the runtime puts together the parts of one interaction that two reports carry. */
    interactionId: number;
}

let perfObservers: PerformanceObserver[] = [];
let pendingFrames: { start: number; duration: number; blocking: number; scripts: BevLongFrame["scripts"] }[] = [];
const pendingInteractions = new Map<number, { start: number; end: number; processingStart: number; processingEnd: number; longestProcessing: number; name: string; target: string | null }>();
// Interactions on BevTools' own UI: none of their entries is the application's. The newest are kept by id; an entry of
// an older one can still arrive once its element left the page, with no target to tell by, so an id no newer than the
// newest let go counts as BevTools' when it comes without one (an application's interaction since then has a newer id).
const ownInteractions = new Set<number>();
let ownInteractionsForgottenUpTo = 0;
const MAX_OWN_INTERACTIONS = 50;
let responsivenessTimer: ReturnType<typeof setInterval> | null = null;
const MAX_PENDING = 100;

function trimOwnInteractions() {
    // A Set iterates in insertion order, and ids only grow: the oldest go first.
    for (const id of ownInteractions) {
        if (ownInteractions.size <= MAX_OWN_INTERACTIONS) break;
        ownInteractions.delete(id);
        ownInteractionsForgottenUpTo = Math.max(ownInteractionsForgottenUpTo, id);
    }
}

/** Which of the browser's timing entries this browser has: long animation frames and long tasks are Chromium's, Event Timing is not in Safari. */
export function responsivenessSupport() {
    const types: string[] = typeof PerformanceObserver === "function" && (PerformanceObserver as any).supportedEntryTypes || [];
    return { longAnimationFrame: types.includes("long-animation-frame"), longTask: types.includes("longtask"), eventTiming: types.includes("event") };
}

function sourceName(url: string) {
    const clean = redactUrl(url).split(/[?#]/)[0];
    return clean.slice(clean.lastIndexOf("/") + 1) || clean;
}

function onLongFrames(entries: PerformanceEntryList) {
    for (const e of entries as any[]) {
        if (e.duration < 50 || pendingFrames.length >= MAX_PENDING) continue;
        const scripts = Array.isArray(e.scripts) ? e.scripts.slice().sort((a: any, b: any) => b.duration - a.duration).slice(0, 3).map((s: any) => ({
            invoker: clip(String(s.invoker || ""), 200),
            type: clip(String(s.invokerType || ""), 40),
            source: clip(sourceName(String(s.sourceURL || "")), 200),
            fn: clip(String(s.sourceFunctionName || ""), 200),
            durationMs: s.duration,
        })) : [];
        pendingFrames.push({ start: e.startTime, duration: e.duration, blocking: typeof e.blockingDuration === "number" ? e.blockingDuration : e.duration - 50, scripts });
    }
}

/**
 * Discrete user interactions only. A click is pointerdown, pointerup and click - one interaction, which the browser
 * reports as one entry per event: its latency runs from the first input to the next paint after all of them, and its
 * processing spans every handler (a 400 ms click handler leaves the pointerdown entry with no processing and a 400 ms
 * "presentation" of its own). Named after the event whose handlers took longest.
 */
function onEventTimings(entries: PerformanceEntryList) {
    for (const e of entries as any[]) {
        const id = e.interactionId;
        if (!id) continue;
        const element = e.target as Element | null;
        // Interacting with BevTools is not the application's responsiveness.
        if (ownInteractions.has(id) || inBevTools(element) || (!element && id <= ownInteractionsForgottenUpTo)) {
            ownInteractions.add(id);
            pendingInteractions.delete(id);
            continue;
        }
        const processing = e.processingEnd - e.processingStart;
        const name = clip(String(e.name || ""), 40);
        // An element id is the page's to choose; unbounded, it could make the interaction too large to report.
        const target = element && element.tagName ? clip(describeElement(element), MAX_IDENTIFIER_LENGTH) : null;
        const known = pendingInteractions.get(id);
        if (!known) {
            if (pendingInteractions.size >= MAX_PENDING) continue;
            pendingInteractions.set(id, { start: e.startTime, end: e.startTime + e.duration, processingStart: e.processingStart, processingEnd: e.processingEnd, longestProcessing: processing, name, target });
            continue;
        }
        known.start = Math.min(known.start, e.startTime);
        known.end = Math.max(known.end, e.startTime + e.duration);
        known.processingStart = Math.min(known.processingStart, e.processingStart);
        known.processingEnd = Math.max(known.processingEnd, e.processingEnd);
        if (processing > known.longestProcessing) {
            known.longestProcessing = processing;
            known.name = name;
            known.target = target ?? known.target;
        }
    }
}

function observeResponsiveness() {
    if (typeof PerformanceObserver !== "function" || perfObservers.length) return;
    const support = responsivenessSupport();
    const frameType = support.longAnimationFrame ? "long-animation-frame" : support.longTask ? "longtask" : null;
    const observe = (type: string, callback: (entries: PerformanceEntryList) => void, extra: object) => {
        try {
            const observer = new PerformanceObserver(list => { try { callback(list.getEntries()); } catch { /* a malformed entry */ } });
            observer.observe({ type, ...extra } as any);
            perfObservers.push(observer);
        } catch { /* refused by this browser */ }
    };
    if (frameType) observe(frameType, onLongFrames, {});
    // 16 ms is the lowest threshold the API takes: every interaction that cost a frame, so the slowest is the slowest.
    if (support.eventTiming) observe("event", onEventTimings, { durationThreshold: 16 });
    responsivenessTimer ??= setInterval(flushResponsiveness, 1000);
}

function stopObservingResponsiveness() {
    for (const observer of perfObservers) { try { observer.disconnect(); } catch { /* ignore */ } }
    perfObservers = [];
    pendingFrames = [];
    pendingInteractions.clear();
    ownInteractions.clear();
    ownInteractionsForgottenUpTo = 0;
    if (responsivenessTimer) { clearInterval(responsivenessTimer); responsivenessTimer = null; }
}

/** Sends what was observed since the last report, with ages rather than the browser's timestamps. */
export function flushResponsiveness() {
    // Bounded on every tick, a quiet one included: a page whose only interactions are with BevTools reports nothing.
    trimOwnInteractions();
    if (targets.size === 0 || (pendingFrames.length === 0 && pendingInteractions.size === 0)) return;
    const now = performance.now();
    const frames: BevLongFrame[] = pendingFrames.map(f => ({ ageMs: now - f.start, durationMs: f.duration, blockingMs: Math.max(0, f.blocking), scripts: f.scripts }));
    const interactions: BevInteraction[] = Array.from(pendingInteractions.entries()).map(([interactionId, i]) => ({
        ageMs: now - i.start, name: i.name, durationMs: i.end - i.start,
        inputDelayMs: Math.max(0, i.processingStart - i.start), processingMs: Math.max(0, i.processingEnd - i.processingStart),
        presentationMs: Math.max(0, i.end - i.processingEnd),
        processingStartAgeMs: now - i.processingStart, processingEndAgeMs: now - i.processingEnd, target: i.target,
        interactionId,
    }));
    pendingFrames = [];
    pendingInteractions.clear();
    // A janky stretch can fill both buffers with frames that each name three scripts: then sent in parts, one kind at a
    // time, which .NET puts back together and reads as one report - the ages are all from this moment, and its matching
    // of frames to what the app was doing must see each part's neighbours.
    const parts: [BevLongFrame[], BevInteraction[]][] = jsonBytes([frames, interactions]) <= MAX_REPORT_BYTES
        ? [[frames, interactions]]
        : [...splitBySize(frames).map(run => [run, []] as [BevLongFrame[], BevInteraction[]]), ...splitBySize(interactions).map(run => [[], run] as [BevLongFrame[], BevInteraction[]])];
    parts.forEach(([f, i], index) => broadcast("ReportResponsiveness", f, i, index, parts.length));
    notify({ type: "responsiveness" });
}

// ----- browser facts -----

function snapshot() {
    const nav = performance.getEntriesByType ? performance.getEntriesByType("navigation")[0] as PerformanceNavigationTiming | undefined : null;
    // performance.memory is Chromium-only and not part of the DOM typings.
    const mem = (performance as any).memory;
    return {
        online: navigator.onLine,
        visibility: document.visibilityState,
        userAgent: navigator.userAgent,
        jsHeapUsedMb: mem ? mem.usedJSHeapSize / 1048576 : null,
        jsHeapLimitMb: mem ? mem.jsHeapSizeLimit / 1048576 : null,
        navigationLoadMs: nav ? nav.loadEventEnd : null,
        domContentLoadedMs: nav ? nav.domContentLoadedEventEnd : null,
        resourceCount: performance.getEntriesByType ? performance.getEntriesByType("resource").length : null,
        responsiveness: responsivenessSupport(),
    };
}

// Page text sent to .NET: at most max UTF-16 code units, never cut inside a surrogate pair, and with no lone surrogate
// left (page script can put one in a message as easily as a cut can leave one). JSON.stringify writes one as a "\uD83D"
// escape that System.Text.Json refuses to read into a string, so the call carrying it would fail and what it reported
// would be lost.
function clip(value: string, max: number) {
    const cut = value.length <= max ? value : value.slice(0, (value.charCodeAt(max - 1) & 0xFC00) === 0xD800 ? max - 1 : max);
    return /[\uD800-\uDFFF]/.test(cut) ? cut.replace(/[\uD800-\uDBFF][\uDC00-\uDFFF]|[\uD800-\uDFFF]/g, s => s.length === 2 ? s : "\uFFFD") : cut;
}

/**
 * An error the page raised, within one circuit message. Its texts are clipped to what .NET accepts in UTF-16 code units,
 * which page text in other scripts (3 bytes a unit in UTF-8) or full of escaped control characters can still take past
 * the limit: then its longest text is cut in half, the stack first, until it fits.
 */
function reportJsError(payload: { message: string; source: string | null; stack: string | null; type: string }) {
    const fields = ["stack", "message", "source"] as const;
    while (jsonBytes(payload) > MAX_REPORT_BYTES) {
        let longest: typeof fields[number] = fields[0];
        for (const field of fields) if ((payload[field] || "").length > (payload[longest] || "").length) longest = field;
        const text = payload[longest] || "";
        if (text.length < 16) break;
        payload[longest] = clip(text, Math.floor(text.length / 2)) + "…";
    }
    broadcast("OnJsError", payload);
}

function installPageListeners() {
    on(window, "error", (e: ErrorEvent) => {
        const element = e.target as any;
        if (element && element !== window && element.tagName) {
            // A <script>, <link>, <img> that failed to load: with Blazor typically a _framework file, a stylesheet of a
            // component library, or a module import. Errors from elements do not bubble, hence the capture listener.
            const url = element.src || element.href || "";
            reportJsError({
                message: clip("Failed to load <" + String(element.tagName).toLowerCase() + "> " + redactUrl(String(url)), 4000),
                source: clip(redactUrl(String(url)), 4000) || null,
                stack: null,
                type: "ResourceLoadError",
            });
            return;
        }
        const err = e.error;
        if (isConnectionDown(err)) return;
        reportJsError({
            message: clip(String(e.message || (err && err.message) || "Unknown error"), 4000),
            source: e.filename ? clip(redactUrl(e.filename) + ":" + e.lineno + ":" + e.colno, 4000) : null,
            stack: err && err.stack ? clip(String(err.stack), 4000) : null,
            type: err && err.name ? clip(String(err.name), 200) : "Error",
        });
    }, true);
    on(window, "unhandledrejection", (e: PromiseRejectionEvent) => {
        const reason = e.reason;
        if (isConnectionDown(reason)) return;
        reportJsError({
            message: clip(String(reason && reason.message ? reason.message : reason), 4000),
            source: null,
            stack: reason && reason.stack ? clip(String(reason.stack), 4000) : null,
            type: "UnhandledRejection",
        });
    });
    on(document, "securitypolicyviolation", (e: SecurityPolicyViolationEvent) => {
        // Blazor WebAssembly needs 'wasm-unsafe-eval' in script-src; a policy without it stops the runtime here.
        reportJsError({
            message: clip("Content Security Policy blocked " + (e.blockedURI ? redactUrl(e.blockedURI) : "an inline resource") + " (" + (e.effectiveDirective || e.violatedDirective) + ")", 4000),
            source: e.sourceFile ? clip(redactUrl(e.sourceFile) + ":" + e.lineNumber + ":" + e.columnNumber, 4000) : null,
            stack: null,
            type: "CspViolation",
        });
    });
    on(document, "mouseover", onTreeHover, true);
    on(document, "mouseout", onTreeLeave, true);
    for (const type of OWN_EVENT_TYPES) on(document, type, markOwnEvent, true);
    on(window, "online", () => broadcast("OnBrowserEvent", "online", null));
    on(window, "offline", () => broadcast("OnBrowserEvent", "offline", null));
    on(document, "visibilitychange", () => broadcast("OnBrowserEvent", "visibility", document.visibilityState));
    // Blazor dispatches it on the app's own reconnect dialog (#components-reconnect-modal, in the .NET 10 templates)
    // and it does not bubble: only a capture listener above the dialog hears it. Without such a dialog Blazor shows its
    // default one and dispatches nothing; the circuit's own Connection down/up events still come from the server.
    on(document, "components-reconnect-state-changed", (e: CustomEvent) => {
        const d = e.detail || {};
        const state = [d.state || "unknown", d.currentAttempt || 0, d.secondsToNextAttempt || 0, Date.now()];
        // The last argument is how long ago it happened: a circuit's server need not share the browser's clock.
        const send = (t: BevTarget, s: any[]) => invoke(t, "OnReconnectState", s[0], s[1], s[2], Date.now() - s[3]);
        // Every state but "hide" means the connection is down. Blazor raises "show" from the socket's own close handler,
        // which can run before the hub hears that close, so the state itself is the evidence, not the hub's sockets.
        const connectionDown = state[0] !== "hide";
        targets.forEach(t => {
            // While the connection is down a circuit cannot be told, so its states wait for it to come back (then
            // "hide" arrives), and are told in order with their age.
            if (t.platform === "Server" && (connectionDown || unreachable(t))) {
                t.pendingReconnectStates.push(state);
                if (t.pendingReconnectStates.length > 20) t.pendingReconnectStates.shift();
                return;
            }
            for (const pending of t.pendingReconnectStates.splice(0)) send(t, pending);
            send(t, state);
        });
    }, true);
    on(document, "keydown", (e: KeyboardEvent) => {
        // The panel's tab list moves with the arrow keys (handled by the panel); the page must not scroll as well.
        const element = e.target as Element | null;
        if (element && typeof element.closest === "function" && element.closest(".bev-root [role=tablist]") && /^(Arrow(Left|Right|Up|Down)|Home|End)$/.test(e.key)) {
            e.preventDefault();
        }
        const target = focusedTarget();
        if (!target) return;
        if (matchesShortcut(e)) {
            e.preventDefault();
            invoke(target, "OnToggleShortcut");
        } else if (isPaletteShortcut(e) && isPanelOpen()) {
            // While the panel is open Ctrl+K belongs to it wherever focus is (opening the panel from the badge leaves
            // focus on the page), and the browser must not also act on it (Chrome focuses its address bar).
            e.preventDefault();
            invoke(target, "OnPaletteShortcut");
        }
    }, true);

    // Blazor Web Apps update the page without a reload ("enhanced navigation"); the browser has no other trace of it.
    const blazor = (window as any).Blazor;
    if (blazor && typeof blazor.addEventListener === "function") {
        enhancedLoadHandler = () => broadcast("OnBrowserEvent", "enhancedload", clip(redactUrl(location.pathname + location.search), 2000));
        try { blazor.addEventListener("enhancedload", enhancedLoadHandler); } catch { enhancedLoadHandler = null; }
    }
}

function removePageListeners() {
    while (listeners.length) listeners.pop()!();
    const blazor = (window as any).Blazor;
    if (enhancedLoadHandler && blazor && typeof blazor.removeEventListener === "function") {
        try { blazor.removeEventListener("enhancedload", enhancedLoadHandler); } catch { /* ignore */ }
    }
    enhancedLoadHandler = null;
}

// ----- components in the page -----
//
// Blazor's browser renderer keeps a logical element tree on the DOM nodes it creates: under Symbol() keys, the array of
// a node's logical children and a pointer to its logical parent, and a `true` marker on the container of every
// interactive root component while it is attached. The keys carry no description, so they are learned from a node
// known to be Blazor's - a BevTools panel's element - by the one relation that defines them: the parent's children
// array holds the node. Paths through the tree come from .NET (BevToolsDomMap), computed from the components' render
// trees, and every step is checked against the node found here: a mismatch is reported, never guessed around.

export interface BevDomStep {
    index: number;
    kind: string;
}

export interface BevDomLocation {
    instanceId: number;
    name: string;
    anchored: boolean;
    rootSignature: string;
    rootOrdinal: number;
    /** How many roots of this runtime share the signature: the ones `rootOrdinal` counts. */
    rootCount?: number;
    rootAmbiguous?: boolean;
    path: BevDomStep[];
}

export interface BevHighlightOptions {
    /** Scroll the component's first element into view first. */
    scroll?: boolean;
    /** Remove the outline after this long; it otherwise stays until the next highlight, a scroll, or clearHighlight. */
    durationMs?: number;
}

interface BevResolved {
    targetId: string;
    instanceId: number;
    name: string;
    renderedBy: string | null;
    element: string | null;
    ambiguous: boolean;
    container: Node;
}

interface BevPickResult {
    targetId?: string;
    instanceId?: number;
    name?: string;
    renderedBy?: string | null;
    element?: string | null;
    error?: string;
    at: number;
}

const NO_TREE = "This page's Blazor renderer does not expose the logical element tree BevTools maps components with (an unsupported Blazor version, or no BevTools panel rendered yet).";
const STALE = "The page does not match the component's latest render: a render is still on its way to the browser, or script changed the DOM. Try again.";

let childrenKey: symbol | null = null;
let parentKey: symbol | null = null;
// Boolean keys ordinary Blazor nodes carry too, so they cannot be what marks a root container. Empty in browsers; a page
// whose other libraries (or DOM implementation) keep flags on nodes under symbols would otherwise make every node a root.
let commonKeys = new Set<symbol>();

function learnKeys(): boolean {
    if (childrenKey && parentKey) return true;
    if (typeof document === "undefined" || !document.querySelectorAll) return false;
    // The panel's element is the first node of the panel component, so its logical parent is that component's
    // container: a comment. No physical parent is a comment, which keeps any other symbol-keyed tree on the nodes (a
    // DOM implementation's own, another library's) from being mistaken for Blazor's. Only when no panel has one is
    // the panel a root of its own (RootComponents.Add<BevToolsPanel>), whose container is an element carrying a marker
    // the panel's element does not.
    const panels = Array.from(document.querySelectorAll(".bev-root[data-bev-target]"));
    for (const commentParent of [true, false]) {
        for (const el of panels) {
            if (learnKeysFrom(el, commentParent)) return true;
        }
    }
    return false;
}

function learnKeysFrom(el: Element, commentParent: boolean): boolean {
    for (const key of Object.getOwnPropertySymbols(el)) {
        const parent = (el as any)[key];
        if (!parent || typeof parent !== "object" || typeof parent.nodeType !== "number") continue;
        if (commentParent ? parent.nodeType !== 8 : parent.nodeType !== 1 || !booleanKeys(parent, true).some(k => (el as any)[k] !== true)) continue;
        for (const listKey of Object.getOwnPropertySymbols(parent)) {
            const list = parent[listKey];
            if (Array.isArray(list) && list.indexOf(el) >= 0 && Array.isArray((el as any)[listKey])) {
                parentKey = key;
                childrenKey = listKey;
                // Learned from what the panel itself rendered - its element and its child components' containers -
                // which are never root containers, whatever the panel's own parent is.
                commonKeys = new Set();
                for (const ordinary of panelNodes(el)) booleanKeys(ordinary).forEach(k => commonKeys.add(k));
                return true;
            }
        }
    }
    return false;
}

function booleanKeys(node: any, value?: boolean): symbol[] {
    return Object.getOwnPropertySymbols(node).filter(key => typeof node[key] === "boolean" && (value === undefined || node[key] === value));
}

function panelNodes(panel: Node): Node[] {
    const nodes: Node[] = [panel];
    for (let i = 0; i < nodes.length && nodes.length < 64; i++) {
        for (const child of logicalChildren(nodes[i]) || []) if (child.nodeType !== 3) nodes.push(child);
    }
    return nodes;
}

function logicalChildren(node: any): Node[] | null {
    const list = childrenKey && node ? node[childrenKey] : null;
    return Array.isArray(list) ? list : null;
}

function logicalParent(node: any): Node | null {
    const parent = parentKey && node ? node[parentKey] : null;
    return parent && typeof parent.nodeType === "number" ? parent : null;
}

/**
 * An attached interactive root's container: Blazor marks it `true` when the root attaches and sets that mark `false`
 * when it is disposed - while a Web App root's second mark (preserve content) stays `true`. So a container is a live
 * root while it carries a `true` mark and no `false` one.
 */
function isRootContainer(node: any): boolean {
    if (!logicalChildren(node)) return false;
    let marked = false;
    for (const key of Object.getOwnPropertySymbols(node)) {
        if (key === childrenKey || key === parentKey || commonKeys.has(key)) continue;
        const value = node[key];
        if (value === false) return false;
        if (value === true) marked = true;
    }
    return marked;
}

function kindOf(node: Node): string {
    switch (node.nodeType) {
        case 1: return (node as Element).tagName.toLowerCase();
        case 3: return "#text";
        case 8: return "#c";
        default: return "#" + node.nodeType;
    }
}

function rootOf(node: Node | null): Node | null {
    for (let n = node, hops = 0; n && hops < 10000; n = logicalParent(n), hops++) {
        if (isRootContainer(n)) return n;
    }
    return null;
}

/** The `.bev-root` element of one runtime's BevTools panel. */
function panelRoot(targetId: string): Element | null {
    return document.querySelector(".bev-root[data-bev-target=\"" + String(targetId).replace(/["\\]/g, "") + "\"]");
}

/** The root container a runtime's BevTools panel renders in: the anchor of every path that runtime calls anchored. */
function anchorRoot(targetId: string): Node | null {
    const panel = panelRoot(targetId);
    return panel ? rootOf(logicalParent(panel)) : null;
}

let rootsCache: { at: number; roots: Node[] } | null = null;

/**
 * The interactive roots no BevTools panel renders in, in document order: the ones matched by signature and position.
 * Every runtime's anchor root is left out here and in .NET alike, so positions count the same roots on both sides. A
 * walk over the whole document, so it is reused for a second: picking and render flashes ask often.
 */
function unanchoredRoots(fresh = false): Node[] {
    const now = Date.now();
    if (fresh || !rootsCache || now - rootsCache.at > 1000) {
        const anchors = new Set<Node>();
        targets.forEach(t => { const anchor = anchorRoot(t.id); if (anchor) anchors.add(anchor); });
        const roots: Node[] = [];
        const walker = document.createTreeWalker(document.documentElement, 0x1 | 0x80 /* SHOW_ELEMENT | SHOW_COMMENT */);
        for (let n: Node | null = walker.currentNode; n; n = walker.nextNode()) {
            if (!anchors.has(n) && isRootContainer(n)) roots.push(n);
        }
        rootsCache = { at: now, roots };
    }
    return rootsCache.roots;
}

/** "3|div,#text,#c", as BevToolsDomMap.Signature computes it from the root's frames. */
function signatureOf(container: Node): string {
    const list = logicalChildren(container) || [];
    return list.length + "|" + list.slice(0, 12).map(kindOf).join(",");
}

function walkPath(from: Node, steps: BevDomStep[]): Node | null {
    let node: Node | null = from;
    for (const step of steps) {
        const list = logicalChildren(node);
        const next: Node | undefined = list ? list[step.index] : undefined;
        if (!next || kindOf(next) !== step.kind) return null;
        node = next;
    }
    return node;
}

const AMBIGUOUS = "Several identical interactive roots on the page render this, and BevTools cannot tell which one it is.";

function findContainer(targetId: string, location: BevDomLocation): { node: Node; positional?: boolean } | { error: string } {
    if (!learnKeys()) return { error: NO_TREE };
    if (location.anchored) {
        const root = anchorRoot(targetId);
        if (!root) return { error: "The BevTools panel of this runtime is not in the page." };
        const node = walkPath(root, location.path || []);
        return node ? { node } : { error: STALE };
    }
    for (const fresh of [false, true]) {
        // A position means something only against the current count of identical roots: never from the cache.
        if (!fresh && (location.rootCount || 1) > 1) continue;
        const same = unanchoredRoots(fresh).filter(r => r.isConnected && signatureOf(r) === location.rootSignature);
        if (same.length === 0) continue;
        // Exactly the roots the runtime counted: the position it gives is one of them. Otherwise another runtime's
        // identical roots are among them, and only a path that fits a single one of them identifies it.
        if (same.length === (location.rootCount || 1)) {
            const node = walkPath(same[Math.min(location.rootOrdinal, same.length - 1)], location.path || []);
            if (node) return { node, positional: same.length > 1 };
            continue;
        }
        const fitting = same.map(r => walkPath(r, location.path || [])).filter(n => n !== null) as Node[];
        if (fitting.length === 1) return { node: fitting[0] };
        if (fitting.length > 1) return { error: AMBIGUOUS };
    }
    return { error: "The root component of " + location.name + " is not in the page, or no longer matches its latest render." };
}

/** The boxes a component's output occupies: its elements and text, through nested component and markup containers. */
function rectsOf(container: Node, out: DOMRect[], budget: { n: number }) {
    for (const child of logicalChildren(container) || []) {
        if (budget.n-- <= 0) return;
        if (child.nodeType === 1) {
            const rect = (child as Element).getBoundingClientRect();
            if (rect.width > 0 || rect.height > 0) out.push(rect);
            else rectsOf(child, out, budget); // display: contents, or an empty element whose children still show
        } else if (child.nodeType === 3) {
            if (!(child.textContent || "").trim()) continue;
            const range = document.createRange();
            range.selectNodeContents(child);
            const rect = range.getBoundingClientRect();
            if (rect.width > 0 || rect.height > 0) out.push(rect);
        } else if (child.nodeType === 8) {
            rectsOf(child, out, budget);
        }
    }
}

function boundsOf(container: Node): { left: number; top: number; width: number; height: number } | null {
    const rects: DOMRect[] = [];
    if (container.nodeType === 1 && !isRootContainer(container)) {
        rects.push((container as Element).getBoundingClientRect());
    } else {
        rectsOf(container, rects, { n: 5000 });
    }
    if (rects.length === 0) return null;
    let left = Infinity, top = Infinity, right = -Infinity, bottom = -Infinity;
    for (const r of rects) {
        left = Math.min(left, r.left);
        top = Math.min(top, r.top);
        right = Math.max(right, r.right);
        bottom = Math.max(bottom, r.bottom);
    }
    return { left, top, width: right - left, height: bottom - top };
}

function firstElement(container: Node): Element | null {
    for (const child of logicalChildren(container) || []) {
        if (child.nodeType === 1) return child as Element;
        if (child.nodeType === 8) {
            const nested = firstElement(child);
            if (nested) return nested;
        }
    }
    return null;
}

// The overlay lives outside every element Blazor manages and carries .bev-root, so its DOM changes count as BevTools'
// own wherever the hub classifies mutations, and picking ignores it.
let overlay: HTMLElement | null = null;
let highlightBox: HTMLElement | null = null;
let highlightTimer: ReturnType<typeof setTimeout> | null = null;
let followListener: (() => void) | null = null;
let outlined: { node: Node; label: string; note: string | null } | null = null;

function overlayRoot(): HTMLElement {
    if (overlay && overlay.isConnected) return overlay;
    overlay = document.createElement("div");
    overlay.className = "bev-root bev-overlay";
    overlay.setAttribute("aria-hidden", "true");
    document.body.appendChild(overlay);
    return overlay;
}

function place(el: HTMLElement, bounds: { left: number; top: number; width: number; height: number }) {
    el.style.left = bounds.left + "px";
    el.style.top = bounds.top + "px";
    el.style.width = Math.max(1, bounds.width) + "px";
    el.style.height = Math.max(1, bounds.height) + "px";
}

function drawBox(bounds: { left: number; top: number; width: number; height: number } | null, label: string, note?: string | null) {
    const root = overlayRoot();
    if (!highlightBox || !highlightBox.isConnected) {
        highlightBox = document.createElement("div");
        highlightBox.className = "bev-hl";
        const tag = document.createElement("div");
        tag.className = "bev-hl-label";
        highlightBox.appendChild(tag);
        root.appendChild(highlightBox);
    }
    const tag = highlightBox.firstChild as HTMLElement;
    if (bounds) {
        place(highlightBox, bounds);
        highlightBox.classList.remove("bev-hl-empty");
        tag.textContent = label + " · " + Math.round(bounds.width) + "×" + Math.round(bounds.height) + (note ? " · " + note : "");
        // Inside the viewport even for a component at its top edge.
        tag.classList.toggle("bev-hl-label-inside", bounds.top < 22);
    } else {
        highlightBox.classList.add("bev-hl-empty");
        tag.textContent = label + (note ? " · " + note : "");
    }
}

/**
 * Outlines a component's container and keeps the outline on it while the page scrolls or resizes - scrolling to show a
 * component is the first thing Show in page does - until it is cleared or the component's nodes leave the page.
 */
function outline(node: Node | null, label: string, note?: string | null) {
    outlined = node ? { node, label, note: note || null } : null;
    const bounds = node ? boundsOf(node) : null;
    drawBox(bounds, label, bounds || !node ? note : (note ? note + " · " : "") + "renders nothing visible");
    if (!followListener) {
        let scheduled = false;
        followListener = () => {
            if (scheduled) return;
            scheduled = true;
            requestAnimationFrame(() => {
                scheduled = false;
                const current = outlined;
                if (!current) return;
                if (!current.node.isConnected) { clearHighlight(); return; }
                drawBox(boundsOf(current.node), current.label, current.note);
            });
        };
        window.addEventListener("scroll", followListener, { capture: true, passive: true });
        window.addEventListener("resize", followListener, { passive: true });
    }
    return !!bounds;
}

/** Outlines the component at a location the runtime computed; the panel calls this, the protocol path goes through highlightComponent. */
export function highlight(targetId: string, location: BevDomLocation, options?: BevHighlightOptions | null) {
    clearHighlight();
    const found = findContainer(targetId, location);
    if ("error" in found) return { ok: false, error: found.error };
    if (options && options.scroll) {
        const first = firstElement(found.node);
        if (first && typeof first.scrollIntoView === "function") first.scrollIntoView({ block: "nearest", inline: "nearest" });
    }
    const visible = outline(found.node, location.name, found.positional ? "one of several identical roots, matched by position" : null);
    if (options && options.durationMs) highlightTimer = setTimeout(clearHighlight, options.durationMs);
    return { ok: true, visible };
}

/** Outlines a component of a runtime by its instance id: the companion window and the extension use this. */
export async function highlightComponent(targetId: string, instanceId: number, options?: BevHighlightOptions | null) {
    try {
        const location = await request(targetId, "locate", { instanceId });
        if (!location || location.error) return { ok: false, error: location ? location.error : "No answer." };
        return highlight(targetId, location, options);
    } catch (err: any) {
        return { ok: false, error: String(err && err.message || err) };
    }
}

export function clearHighlight() {
    if (highlightTimer) { clearTimeout(highlightTimer); highlightTimer = null; }
    if (followListener) {
        window.removeEventListener("scroll", followListener, { capture: true } as any);
        window.removeEventListener("resize", followListener);
        followListener = null;
    }
    outlined = null;
    if (highlightBox) { highlightBox.remove(); highlightBox = null; }
}

const reducedMotion = () => typeof matchMedia === "function" && matchMedia("(prefers-reduced-motion: reduce)").matches;

/** Outlines components that just rendered, coloured by how many times since the last flash (React DevTools' "highlight updates"). */
export function flash(targetId: string, items: { location: BevDomLocation; count: number }[]) {
    if (!items || items.length === 0 || !learnKeys()) return 0;
    const root = overlayRoot();
    let drawn = 0;
    for (const item of items.slice(0, 150)) {
        const found = findContainer(targetId, item.location);
        if ("error" in found) continue;
        const bounds = boundsOf(found.node);
        if (!bounds) continue;
        const box = document.createElement("div");
        const count = item.count || 1;
        box.className = "bev-flash-box " + (count >= 10 ? "bev-flash-4" : count >= 4 ? "bev-flash-3" : count >= 2 ? "bev-flash-2" : "bev-flash-1");
        box.title = item.location.name;
        place(box, bounds);
        root.appendChild(box);
        drawn++;
        if (!reducedMotion()) requestAnimationFrame(() => box.classList.add("bev-flash-out"));
        setTimeout(() => box.remove(), 800);
    }
    return drawn;
}

// Hovering a row of a BevTools component tree outlines its component in the page. Handled here rather than by a
// Blazor event on each row: over a circuit every Blazor event is a message to the server, and hovering a tree is many.
let hoveredRow: Element | null = null;

function onTreeHover(e: MouseEvent) {
    const element = e.target as Element | null;
    const row = element && typeof element.closest === "function" ? element.closest(".bev-root[data-bev-target] .bev-tree [data-bev-id]") : null;
    if (!row || row === hoveredRow) return;
    hoveredRow = row;
    const panel = row.closest(".bev-root[data-bev-target]")!;
    const id = Number(row.getAttribute("data-bev-id"));
    if (Number.isFinite(id)) highlightComponent(panel.getAttribute("data-bev-target")!, id);
}

function onTreeLeave(e: MouseEvent) {
    if (!hoveredRow) return;
    const tree = hoveredRow.closest(".bev-tree");
    const to = e.relatedTarget as Node | null;
    if (tree && to && tree.contains(to)) return;
    hoveredRow = null;
    clearHighlight();
}

/** The component that rendered a node: resolved by the runtime the node belongs to, which verifies the path. */
async function resolveNode(node: Node | null, includeHidden: boolean): Promise<BevResolved | { error: string }> {
    if (!learnKeys()) return { error: NO_TREE };
    let n: Node | null = node;
    while (n && !logicalParent(n) && !isRootContainer(n)) n = n.parentNode;
    if (!n) return { error: "Blazor did not render this part of the page (static markup, or added by script)." };
    const steps: BevDomStep[] = [];
    let root: Node | null = null;
    for (let hops = 0; n && hops < 10000; hops++) {
        if (isRootContainer(n)) { root = n; break; }
        const parent = logicalParent(n);
        if (!parent) break;
        const list = logicalChildren(parent);
        const index = list ? list.indexOf(n) : -1;
        if (index < 0) return { error: STALE };
        steps.unshift({ index, kind: kindOf(n) });
        n = parent;
    }
    if (!root) return { error: "This part of the page is not inside an interactive component: it was rendered statically on the server (or is still prerendered)." };

    let anchoredTo: BevTarget | null = null;
    for (const t of Array.from(targets.values())) {
        if (anchorRoot(t.id) === root) { anchoredTo = t; break; }
    }
    const signature = signatureOf(root);
    const same = anchoredTo ? [root] : unanchoredRoots(true).filter(r => signatureOf(r) === signature);
    const ordinal = Math.max(0, same.indexOf(root));
    // A root no panel renders in could be any runtime's: every one is asked, and an answer counts only if it is the
    // only one - two runtimes both finding the path is two identical roots, and picking either would be a guess.
    const order: BevTarget[] = anchoredTo ? [anchoredTo] : Array.from(targets.values());
    let error = "No BevTools runtime on this page rendered it.";
    const found: BevResolved[] = [];
    for (const t of order) {
        try {
            const answer = await request(t.id, "resolve", { path: steps, anchored: t === anchoredTo, signature, ordinal, sameCount: same.length, includeHidden });
            if (!answer || answer.error) { error = answer ? answer.error : error; continue; }
            const container = answer.depth < 0 ? root : walkPath(root, steps.slice(0, answer.depth));
            if (!container) return { error: STALE };
            found.push({ targetId: t.id, instanceId: answer.instanceId, name: answer.name, renderedBy: answer.renderedBy || null, element: answer.element || null, ambiguous: !!answer.ambiguous, container });
        } catch (err: any) {
            error = String(err && err.message || err);
        }
    }
    if (found.length > 1) return { error: AMBIGUOUS };
    return found[0] || { error };
}

/** What owns a node, without the node itself: what the extension's Elements panel selection resolves to. */
export async function componentAt(node: Node | null, includeHidden?: boolean): Promise<BevPickResult> {
    const resolved = await resolveNode(node, !!includeHidden);
    if ("error" in resolved) return { error: resolved.error, at: Date.now() };
    return { targetId: resolved.targetId, instanceId: resolved.instanceId, name: resolved.name, renderedBy: resolved.renderedBy, element: resolved.element, at: Date.now() };
}

interface PickState {
    targetId: string | null;
    includeHidden: boolean;
    tellPanel: boolean;
    hovered: Node | null;
    seq: number;
}

let picking: PickState | null = null;
// Between the picking click and its answer: picking has ended in the page, the outcome is not known yet.
let resolvingPick = false;
let lastPicked: BevPickResult | null = null;
const pickListeners: (() => void)[] = [];

// Not passive: a touch must be able to cancel the click it would become (Chromium makes window touch listeners passive by default).
const PICK_LISTENER: AddEventListenerOptions = { capture: true, passive: false };

// For listeners that only watch or stop propagation: a passive one never makes the page's scrolling wait for it.
const PICK_WATCHER: AddEventListenerOptions = { capture: true, passive: true };

/** How far a finger may move between touching and lifting for it to still be a tap (browsers use about 10 px). */
const TAP_SLOP_PX = 10;

/**
 * A touch this soon after the page last scrolled is the one that stops a scroll still coasting from a flick (iOS keeps
 * scrolling after the finger lifts): not a tap, and Safari fires no click for it either.
 */
const SCROLL_SETTLE_MS = 150;

/**
 * How long after a touch that picked nothing a click is taken to be that touch's: browsers fire the click a tap becomes
 * right after its end, or up to about 350 ms later where they still wait to tell it from a double tap.
 */
const CLICK_AFTER_TOUCH_MS = 1000;

function onPick(type: string, handler: (e: any) => void, options: AddEventListenerOptions = PICK_LISTENER) {
    window.addEventListener(type, handler, options);
    pickListeners.push(() => window.removeEventListener(type, handler, options));
}

/** The panel's own Pick button: a click on it stops picking through the panel, so the hub lets it through untouched. */
function isPickToggle(node: Node | null) {
    const element = node && (node.nodeType === 1 ? node as Element : node.parentElement);
    return !!(element && typeof element.closest === "function" && element.closest("[data-bev-pick-toggle]"));
}

let crosshair: CSSStyleSheet | null = null;

/**
 * The crosshair cursor over the whole page while picking: a stylesheet of its own, there only meanwhile. As a rule in
 * bit-bevtools.css keyed on the page's state with :has(), its `*` let any DOM change restyle the whole page for as long
 * as BevTools was loaded. The repeated :root outranks the application's own !important cursors.
 */
function showCrosshair(shown: boolean) {
    const sheets = document.adoptedStyleSheets;
    if (!sheets) return;
    const others = Array.from(sheets).filter(s => s !== crosshair);
    if (shown && !crosshair) {
        try {
            const sheet = new CSSStyleSheet();
            sheet.replaceSync(":root:root:root, :root:root:root * { cursor: crosshair !important; }");
            crosshair = sheet;
        } catch { return; /* a browser without constructed stylesheets: picking works, the cursor stays */ }
    }
    if (shown) document.adoptedStyleSheets = [...others, crosshair!];
    else if (others.length !== sheets.length) document.adoptedStyleSheets = others;
}

function showNote(text: string, x: number, y: number) {
    const note = document.createElement("div");
    note.className = "bev-hl-note";
    note.textContent = text;
    note.style.left = Math.max(4, Math.min(x + 12, window.innerWidth - 320)) + "px";
    note.style.top = Math.max(4, Math.min(y + 12, window.innerHeight - 60)) + "px";
    overlayRoot().appendChild(note);
    setTimeout(() => note.remove(), 3500);
}

/**
 * Starts picking a component in the page: hovering outlines the component that rendered the element under the
 * pointer, a click selects it, Escape cancels. The click never reaches the application. A click in BevTools' own UI
 * ends picking and goes through.
 */
export function startPick(targetId?: string | null, options?: { includeHidden?: boolean; tellPanel?: boolean } | null): boolean {
    stopPick();
    if (!learnKeys()) {
        lastPicked = { error: NO_TREE, at: Date.now() };
        notify({ type: "pick", state: "unavailable", error: NO_TREE });
        return false;
    }
    picking = { targetId: targetId || null, includeHidden: !!(options && options.includeHidden), tellPanel: !options || options.tellPanel !== false, hovered: null, seq: 0 };
    showCrosshair(true);
    const swallow = (e: Event) => {
        if (inBevTools(e.target as Node)) return;
        if (e.cancelable) e.preventDefault();
        e.stopPropagation();
        e.stopImmediatePropagation();
    };
    for (const type of ["pointerdown", "pointerup", "mousedown", "mouseup", "dblclick", "auxclick", "contextmenu", "submit"]) onPick(type, swallow);
    // A touch is kept from the application from its start to its end but not cancelled: cancelling it would stop the
    // page from scrolling, and on a phone the component to pick is often further down. It is a tap only when one finger
    // touched while the page was not coasting from a flick, and lifted where it touched; anything else picks nothing.
    const keepFromApp = (e: Event) => {
        if (inBevTools(e.target as Node)) return;
        e.stopPropagation();
        e.stopImmediatePropagation();
    };
    let touchStart: { x: number; y: number; tap: boolean } | null = null;
    let lastScrollAt = 0;
    let ignoreClickUntil = 0;
    // Capturing on window hears every element's scroll too, though scroll events do not bubble.
    onPick("scroll", () => { lastScrollAt = Date.now(); }, PICK_WATCHER);
    onPick("touchstart", (e: TouchEvent) => {
        const touch = e.touches && e.touches[0];
        if (touch && e.touches.length === 1) touchStart = { x: touch.clientX, y: touch.clientY, tap: Date.now() - lastScrollAt > SCROLL_SETTLE_MS };
        // A second finger makes it a pinch or a gesture until every finger has lifted.
        else if (touchStart) touchStart.tap = false;
        keepFromApp(e);
    });
    onPick("touchmove", (e: TouchEvent) => {
        // Past the slop it is a swipe until every finger has lifted: coming back to where it touched does not make it a tap again.
        const touch = e.touches && e.touches[0];
        if (touchStart && touchStart.tap && (!touch || e.touches.length !== 1 || Math.hypot(touch.clientX - touchStart.x, touch.clientY - touchStart.y) > TAP_SLOP_PX)) {
            touchStart.tap = false;
        }
        keepFromApp(e);
    }, PICK_WATCHER);
    onPick("touchcancel", (e: TouchEvent) => {
        touchStart = null;
        keepFromApp(e);
    }, PICK_WATCHER);
    onPick("mousemove", (e: MouseEvent) => {
        const state = picking;
        const node = e.target as Node;
        if (!state || node === state.hovered) return;
        state.hovered = node;
        if (inBevTools(node)) { clearHighlight(); return; }
        const seq = ++state.seq;
        resolveNode(node, state.includeHidden).then(result => {
            if (picking !== state || seq !== state.seq) return;
            if ("error" in result) outline(null, "No component", result.error);
            else outline(result.container, result.name, result.renderedBy ? "through " + result.renderedBy : null);
        });
    });
    const pickAt = (node: Node | null, x: number, y: number) => {
        const state = picking;
        if (!state) return;
        stopPick("picking");
        resolvingPick = true;
        resolveNode(node, state.includeHidden).then(result => {
            resolvingPick = false;
            if ("error" in result) {
                lastPicked = { error: result.error, at: Date.now() };
                showNote(result.error, x, y);
                tellPickEnded(state, result.error);
                notify({ type: "pick", state: "failed", error: result.error });
                return;
            }
            lastPicked = { targetId: result.targetId, instanceId: result.instanceId, name: result.name, renderedBy: result.renderedBy, element: result.element, at: Date.now() };
            outline(result.container, result.name, result.ambiguous ? "one of several identical roots, matched by position" : result.element);
            highlightTimer = setTimeout(clearHighlight, 1500);
            if (state.tellPanel) {
                // Picked in another runtime than the panel that started: that panel stops picking, and the runtime that
                // rendered it shows its own panel, selected there - one panel at a time, as the runtime switcher does.
                if (state.targetId && state.targetId !== result.targetId) {
                    tellPickEnded(state, null);
                    show(result.targetId);
                }
                const t = targets.get(result.targetId);
                if (t) invoke(t, "OnComponentPicked", result.instanceId);
            }
            notify({ type: "picked", ...lastPicked });
        });
    };
    onPick("click", (e: MouseEvent) => {
        if (!picking) return;
        if (isPickToggle(e.target as Node)) return;
        if (inBevTools(e.target as Node)) { stopPick("cancelled"); return; }
        swallow(e);
        // The click a touch that picked nothing became (one that started before picking did, whose end is all the hub
        // heard): kept from the application like the touch, and no pick. A mouse's click is never a touch's.
        if (Date.now() < ignoreClickUntil && (e as PointerEvent).pointerType !== "mouse") {
            ignoreClickUntil = 0;
            return;
        }
        pickAt(e.target as Node, e.clientX, e.clientY);
    });
    onPick("touchend", (e: TouchEvent) => {
        const touch = e.changedTouches && e.changedTouches[0];
        if (!picking || !touch) return;
        const start = touchStart;
        const fingersLeft = e.touches ? e.touches.length : 0;
        if (!fingersLeft) touchStart = null;
        // A swipe, a pinch, a touch that stopped a coasting scroll, or one that started before picking did: not a tap,
        // so picking goes on. The application, which never saw it start, does not see it end. It is not cancelled, which
        // would stop a swipe's scroll, so a touch the browser still makes a click of (one that started before picking,
        // and lifted where it touched) has that click ignored.
        if (!start || !start.tap || fingersLeft || Math.hypot(touch.clientX - start.x, touch.clientY - start.y) > TAP_SLOP_PX) {
            if (!fingersLeft) ignoreClickUntil = Date.now() + CLICK_AFTER_TOUCH_MS;
            keepFromApp(e);
            return;
        }
        const node = document.elementFromPoint(touch.clientX, touch.clientY);
        if (isPickToggle(node)) return;
        if (inBevTools(node)) { stopPick("cancelled"); return; }
        // Cancelling the touch's end cancels the click it would have become: the tap is the pick.
        swallow(e);
        pickAt(node, touch.clientX, touch.clientY);
    });
    onPick("keydown", (e: KeyboardEvent) => {
        if (e.key !== "Escape") return;
        e.preventDefault();
        e.stopPropagation();
        stopPick("cancelled");
    });
    notify({ type: "pick", state: "started" });
    return true;
}

export function stopPick(reason?: string) {
    const state = picking;
    if (!state) return;
    picking = null;
    while (pickListeners.length) pickListeners.pop()!();
    showCrosshair(false);
    clearHighlight();
    if (reason === "cancelled") {
        notify({ type: "pick", state: "cancelled" });
        tellPickEnded(state, null);
    }
}

/** A panel that started picking shows that it is picking; it hears when that ends without a component. */
function tellPickEnded(state: PickState, error: string | null) {
    const t = state.targetId ? targets.get(state.targetId) : null;
    if (t && state.tellPanel) invoke(t, "OnPickEnded", error);
}

/** True while picking, and while the picked node is being resolved: the outcome is not known until lastPick says. */
export function isPicking() {
    return !!picking || resolvingPick;
}

/** The outcome of the last pick, for a frontend that polls (the extension cannot subscribe across inspectedWindow.eval). */
export function lastPick() {
    return lastPicked;
}

// ----- targets -----

function targetInfo(t: BevTarget): BevTargetInfo {
    return { id: t.id, sessionId: t.sessionId, platform: t.platform, renderMode: t.renderMode, label: t.label, attachedAt: t.attachedAt };
}

/** The runtimes on this page that BevTools runs in. */
export function targets_(): BevTargetInfo[] {
    return Array.from(targets.values()).map(targetInfo);
}

function targetsChanged() {
    const list = targets_();
    targets.forEach(t => invoke(t, "OnTargetsChanged", list));
    notify({ type: "targets", targets: list });
}

export function attach(ref: any, options: BevAttachOptions | null) {
    const first = targets.size === 0;
    if (first) {
        hubGeneration++;
        installPageListeners();
    }

    // The last runtime to attach decides the shortcut and the patterns; every runtime gets them from the same options.
    shortcut = parseShortcut(options ? options.shortcut : undefined);
    sensitivePatterns = normalizePatterns(options && options.sensitivePatterns);
    const id = "t" + (++nextTargetId);
    const target: BevTarget = {
        id,
        ref,
        sessionId: options && typeof options.sessionId === "number" ? options.sessionId : null,
        moduleObjectId: options && typeof options.moduleObjectId === "number" ? options.moduleObjectId : null,
        platform: options && options.platform || null,
        renderMode: options && options.renderMode || null,
        label: options && options.label || (options && options.platform) || "Blazor",
        attachedAt: Date.now(),
        key: options && options.key || null,
        jsToDotNetBatch: [],
        jsToDotNetFolded: new Map(),
        jsToDotNetUnlisted: 0,
        flushTimer: null,
        pendingReconnectStates: [],
        trackResponsiveness: !options || options.trackResponsiveness !== false,
        trackTraffic: !options || options.trackTraffic !== false,
    };
    // A circuit Blazor resumed on this page is a new one behind the same call dispatcher. The one it replaced ended
    // without its panel detaching, so its target goes now; after this one is in, so nothing the page holds is torn down.
    const dispatcher = ref && ref._callDispatcher;
    const replaced = Array.from(targets.values()).filter(t => dispatcher && t.platform === "Server" && t.ref && t.ref._callDispatcher === dispatcher
        && (t.sessionId !== target.sessionId || t.ref._id === ref._id));
    targets.set(id, target);

    if (options && options.trackJsToDotNet) wrapDotNet();
    if (target.trackTraffic && wrapWebSockets()) {
        observeDom();
        trafficTimer ??= setInterval(reportTraffic, 2000);
    }

    if (target.trackResponsiveness) observeResponsiveness();
    observeErrorBar();

    exposeHook();
    if (replaced.length > 0) replaced.forEach(t => detach(t.id));
    else targetsChanged();
    return { ...snapshot(), targetId: id };
}

/** Ends what only the traffic reports need: the page's sockets are left alone, and nothing counted is kept. */
function stopTrackingTraffic() {
    unwrapWebSockets();
    stopObservingDom();
    if (trafficTimer) { clearInterval(trafficTimer); trafficTimer = null; }
    for (const socket of Array.from(sockets.keys())) forgetSocket(socket);
    ownInvocations.clear();
    ownJsCalls.clear();
    pendingRenderBatches.clear();
    acknowledgedEarly.clear();
}

/**
 * Detaches one runtime, by its target id or by the key it attached with, or every runtime when called without an
 * argument; the page is left as it was once none is left. A panel that never attached names a key no target has, and
 * detaches nothing.
 */
export function detach(targetIdOrKey?: string | null) {
    const leaving = Array.from(targets.values());
    for (const t of arguments.length === 0 ? leaving : leaving.filter(t => t.id === targetIdOrKey || (t.key !== null && t.key === targetIdOrKey))) {
        const id = t.id;
        if (t.flushTimer) clearTimeout(t.flushTimer);
        // Never retain calls across panel/circuit lifetimes: a later attach belongs to a different BevTools session.
        t.jsToDotNetBatch = [];
        t.jsToDotNetFolded.clear();
        t.jsToDotNetUnlisted = 0;
        targets.delete(id);
        const tabRow = tabRows.get(id);
        if (tabRow && tabRowObserver) tabRowObserver.unobserve(tabRow);
        tabRows.delete(id);
        // Nobody is left to pick for: the page would stay in picking mode and swallow the application's next click.
        if (picking && picking.targetId === id) stopPick("cancelled");
    }

    if (targets.size === 0) {
        hubGeneration++;
        removePageListeners();
        unwrapDotNet();
        stopTrackingTraffic();
        stopObservingErrorBar();
        stopObservingResponsiveness();
        shortcut = null;
        stopPick();
        clearHighlight();
        overlay?.remove();
        overlay = null;
        lastPicked = null;
        auditedElements = [];
        childrenKey = null;
        parentKey = null;
        commonKeys = new Set();
        rootsCache = null;
        hoveredRow = null;
        resolvingPick = false;
        ownEventPending = false;
        if (ownEventTimer) { clearTimeout(ownEventTimer); ownEventTimer = null; }
    } else {
        // Where the runtimes left all opted out, nothing is observed for them.
        const left = Array.from(targets.values());
        if (!left.some(t => t.trackResponsiveness)) stopObservingResponsiveness();
        if (!left.some(t => t.trackTraffic)) stopTrackingTraffic();
    }

    targetsChanged();
}

/** Shows one runtime's panel and hides the others' (the panel header's runtime switcher). */
export function show(targetId: string) {
    targets.forEach(t => invoke(t, t.id === targetId ? "OnShowRequested" : "OnHideRequested"));
}

export function refresh() {
    return snapshot();
}

/**
 * Focuses an element of one runtime's panel. Moving to the badge on close happens only when focus was in the panel:
 * closing with the shortcut from the app must leave focus in the app.
 */
export function focusIn(targetId: string, selector: string, onlyFromPanel?: boolean) {
    const root = panelRoot(targetId);
    if (!root) return false;
    // Focus is moved within the panel, or back to it when it was lost (the focused element was re-rendered away); never
    // taken from the app.
    if ((selector === ".bev-badge" || onlyFromPanel) && document.activeElement && document.activeElement !== document.body && !root.contains(document.activeElement)) return false;
    const element = root.querySelector(selector) as HTMLElement | null;
    if (!element || typeof element.focus !== "function") return false;
    element.focus();
    return true;
}

let tabRowObserver: ResizeObserver | null = null;

/** The tab row each runtime's panel showed last, watched for size changes: one per runtime, however often it reopens. */
const tabRows = new Map<string, Element>();

function scrollActiveTabIntoRow(row: Element) {
    const tab = row.querySelector(".bev-tab.bev-active") as HTMLElement | null;
    if (!tab || row.scrollWidth <= row.clientWidth) return false;
    const tabBox = tab.getBoundingClientRect();
    const rowBox = row.getBoundingClientRect();
    if (tabBox.left >= rowBox.left && tabBox.right <= rowBox.right) return false;
    row.scrollLeft += tabBox.left - rowBox.left - (rowBox.width - tabBox.width) / 2;
    return true;
}

/**
 * Brings the active tab into view in a tab row that scrolls sideways (a narrow panel shows its tabs in one row), so a
 * tab opened from the palette, a link or the saved preferences is not hidden past the edge. Scrolls only the row: the
 * page and focus stay where they are, which scrollIntoView would not promise.
 */
export function revealActiveTab(targetId: string) {
    const root = panelRoot(targetId);
    const row = root && root.querySelector(".bev-tabs");
    if (!row) return false;
    // The row scrolls only in the narrow layout and is hidden while picking, so it may start to scroll after the tab was
    // shown (the phone turned, the panel docked right, picking ended): its size changes then, and the tab is brought
    // into view at that moment instead.
    const watched = tabRows.get(targetId);
    if (watched !== row && typeof ResizeObserver === "function") {
        if (!tabRowObserver) tabRowObserver = new ResizeObserver(entries => entries.forEach(entry => scrollActiveTabIntoRow(entry.target)));
        if (watched) tabRowObserver.unobserve(watched);
        tabRows.set(targetId, row);
        tabRowObserver.observe(row);
    }
    return scrollActiveTabIntoRow(row);
}

// ----- the protocol for external frontends -----

/** How long a frontend waits for a runtime's answer; one that never comes would otherwise hold the frontend forever. */
const REQUEST_TIMEOUT_MS = 30_000;

/** Sends one protocol request to a runtime; it answers in .NET (BevToolsProtocol) with JSON. */
export async function request(targetId: string, method: string, params?: any): Promise<any> {
    const t = targets.get(targetId);
    if (!t) throw new Error("No BevTools runtime " + targetId + " on this page.");
    if (unreachable(t)) throw new Error("The circuit of " + t.label + " is disconnected: it cannot answer until it reconnects.");
    const args = params === undefined ? null : JSON.stringify(params);
    // A circuit closes its connection on a message over its limit (32 KB by default), which would end the app's session
    // too: a request that large is refused here rather than sent.
    if (t.platform === "Server" && jsonBytes([method, args]) > MAX_REPORT_BYTES) {
        throw new Error("The request is larger than " + MAX_REPORT_BYTES / 1024 + " KB, more than a circuit message safely carries.");
    }
    let timer: ReturnType<typeof setTimeout> | undefined;
    const timeout = new Promise<never>((_, reject) => {
        timer = setTimeout(() => reject(new Error(t.label + " did not answer within " + REQUEST_TIMEOUT_MS / 1000 + " s.")), REQUEST_TIMEOUT_MS);
    });
    try {
        const json = await Promise.race([t.ref.invokeMethodAsync("Protocol", method, args), timeout]);
        return typeof json === "string" ? JSON.parse(json) : json;
    } finally {
        clearTimeout(timer);
    }
}

export function subscribe(listener: (event: { type: string; [key: string]: any }) => void) {
    subscribers.add(listener);
    return () => subscribers.delete(listener);
}

/** The companion window: the same protocol in a window of its own, which can show every runtime of the page at once. */
export function openCompanion(url?: string) {
    try {
        const href = url || new URL("_content/Bit.BevTools/companion.html", document.baseURI).href;
        const w = window.open(href, "bit-bevtools-companion", "popup,width=1280,height=820");
        return !!w;
    } catch {
        return false;
    }
}

/**
 * The one way in for a frontend outside the panel: the companion window reads it from its opener, the browser
 * extension through the DevTools' own inspectedWindow.eval, which runs only while DevTools is open on the tab. No
 * message channel is opened on the page: anything that can reach this hook could already run script in the page.
 */
function exposeHook() {
    const w = window as any;
    if (w.__BIT_BEVTOOLS__ && w.__BIT_BEVTOOLS__.protocol === 1) return;
    Object.defineProperty(w, "__BIT_BEVTOOLS__", {
        configurable: true,
        value: Object.freeze({
            protocol: 1, targets: targets_, request, subscribe, traffic, show,
            // Components in the page (added within protocol 1: a frontend checks for them before offering picking).
            startPick, stopPick, isPicking, lastPick, highlightComponent, clearHighlight, componentAt,
        }),
    });
}

// ----- accessibility of the page -----
//
// A small set of checks that an automated tool can make without false alarms, each tied to a WCAG success criterion:
// what they find is a fact about the markup. What they cannot judge - contrast against images, focus order, whether a
// name makes sense, how a screen reader announces it - is left to a person, and the panel says so. Each finding names
// the component that rendered the element, through the same path mapping as picking. BevTools' own UI is checked only
// when asked (the self-check its tests run).

export interface BevA11yFinding {
    rule: string;
    wcag: string;
    message: string;
    element: string;
    targetId?: string;
    instanceId?: number;
    component?: string;
    /** Why the component could not be found, when it is not that Blazor did not render the element. */
    ownerUnknown?: string;
}

let auditedElements: Element[] = [];

/** The lookups that do say the element is not a component's: markup Blazor did not render, or rendered statically. */
const STATIC_MARKUP = /^(Blazor did not render this part|This part of the page is not inside an interactive component)/;

function describeElement(element: Element): string {
    const id = element.id ? "#" + element.id : "";
    const cls = !id && typeof element.className === "string" && element.className.trim() ? "." + element.className.trim().split(/\s+/)[0] : "";
    return "<" + element.tagName.toLowerCase() + id + cls + ">";
}

function isHidden(element: Element): boolean {
    for (let e: Element | null = element; e; e = e.parentElement) {
        if (e.getAttribute("aria-hidden") === "true" || isStyleHidden(e)) return true;
    }
    return false;
}

/** Not rendered, or not shown: hidden, display:none, visibility:hidden. */
function isStyleHidden(element: Element): boolean {
    if ((element as HTMLElement).hidden) return true;
    if (typeof getComputedStyle !== "function") return false;
    const style = getComputedStyle(element);
    return style.display === "none" || style.visibility === "hidden";
}

/** Whether a keyboard can reach the element: not tabindex=-1, shown, and not inside an inert part of the page. */
function isKeyboardReachable(element: Element): boolean {
    if (element.getAttribute("tabindex") === "-1" || element.closest("[inert]")) return false;
    for (let e: Element | null = element; e; e = e.parentElement) {
        if (isStyleHidden(e)) return false;
    }
    return true;
}

/**
 * The text a screen reader reads for an element's content: without aria-hidden or hidden parts, and through shadow
 * roots (a custom element's button text), with an image's alternative in its place.
 */
function readableText(node: Node, depth = 0): string {
    if (depth > 50) return "";
    if (node.nodeType === 3) return node.textContent || "";
    if (node.nodeType !== 1) return "";
    const element = node as Element;
    if (element.getAttribute("aria-hidden") === "true" || isStyleHidden(element)) return "";
    if (depth > 0) {
        const label = (element.getAttribute("aria-label") || "").trim();
        if (label) return " " + label + " ";
        if (element.tagName === "IMG") return " " + (element.getAttribute("alt") || "") + " ";
    }
    const children = element.shadowRoot ? element.shadowRoot.childNodes : element.childNodes;
    let text = "";
    for (const child of Array.from(children)) text += readableText(child, depth + 1);
    return text;
}

function textOf(ids: string | null): string {
    if (!ids) return "";
    // A referenced element's own name: its aria-label when it has one, else what it reads.
    return ids.split(/\s+/).map(id => {
        const target = document.getElementById(id);
        return target ? ((target.getAttribute("aria-label") || "").trim() || readableText(target)) : "";
    }).join(" ").trim();
}

/** The accessible name of a control, as far as markup decides it: enough to tell "none" from "some". */
function accessibleName(element: Element): string {
    const labelledBy = textOf(element.getAttribute("aria-labelledby"));
    if (labelledBy) return labelledBy;
    const label = (element.getAttribute("aria-label") || "").trim();
    if (label) return label;
    const tag = element.tagName.toLowerCase();
    if (tag === "input") {
        const type = (element.getAttribute("type") || "text").toLowerCase();
        if (type === "image") return (element.getAttribute("alt") || "").trim();
        if (type === "submit" || type === "reset" || type === "button") return ((element as HTMLInputElement).value || (type === "button" ? "" : type)).trim();
    }
    if (tag === "img") return (element.getAttribute("alt") || "").trim();
    if (tag === "input" || tag === "select" || tag === "textarea") {
        const id = element.id;
        const forLabel = id ? Array.from(document.querySelectorAll("label")).find(l => l.htmlFor === id) : null;
        const wrapping = element.closest("label");
        const text = ((forLabel && readableText(forLabel)) || (wrapping && readableText(wrapping)) || "").trim();
        if (text) return text;
    } else {
        // What is read, not what is in the markup: an aria-hidden glyph is no name.
        const text = readableText(element).trim();
        if (text) return text;
    }
    return (element.getAttribute("title") || "").trim();
}

const FOCUSABLE = "a[href], button:not([disabled]), input:not([disabled]):not([type=hidden]), select:not([disabled]), textarea:not([disabled]), [tabindex]:not([tabindex='-1']), [contenteditable=true]";

function check(includeBevTools: boolean): { element: Element | null; rule: string; wcag: string; message: string }[] {
    const found: { element: Element | null; rule: string; wcag: string; message: string }[] = [];
    const add = (element: Element | null, rule: string, wcag: string, message: string) => {
        if (element && !includeBevTools && inBevTools(element)) return;
        if (found.length < 200) found.push({ element, rule, wcag, message });
    };
    if (!document.documentElement.getAttribute("lang")) {
        add(null, "page-lang", "3.1.1", "The page does not declare its language (<html lang>): screen readers guess how to pronounce it.");
    }
    for (const img of Array.from(document.querySelectorAll("img:not([alt])"))) {
        const role = img.getAttribute("role");
        // Named another way (aria-label, aria-labelledby): a text alternative all the same.
        if (role === "presentation" || role === "none" || isHidden(img) || textOf(img.getAttribute("aria-labelledby")) || (img.getAttribute("aria-label") || "").trim()) continue;
        add(img, "image-alt", "1.1.1", "An image without an alt attribute: add a text alternative, or alt=\"\" when it is decorative.");
    }
    for (const control of Array.from(document.querySelectorAll("button, a[href], [role=button], [role=link], input[type=button], input[type=submit], input[type=reset], input[type=image]"))) {
        if (isHidden(control) || accessibleName(control)) continue;
        add(control, "control-name", "4.1.2", "A button or link with no accessible name: a screen reader announces it as \"button\" or reads its URL.");
    }
    for (const field of Array.from(document.querySelectorAll("input, select, textarea"))) {
        const type = (field.getAttribute("type") || "text").toLowerCase();
        if (field.tagName === "INPUT" && ["hidden", "button", "submit", "reset", "image"].includes(type)) continue;
        if (isHidden(field) || accessibleName(field)) continue;
        add(field, "field-label", "1.3.1, 4.1.2", "A form field with no label" + (field.getAttribute("placeholder") ? " (a placeholder is not one: it disappears as soon as something is typed)" : "") + ".");
    }
    for (const hidden of Array.from(document.querySelectorAll("[aria-hidden=true]"))) {
        // Only what a keyboard reaches: tabindex=-1 is the usual remedy, and a hidden or inert part is reached by nobody.
        const candidates = hidden.matches(FOCUSABLE) ? [hidden] : Array.from(hidden.querySelectorAll(FOCUSABLE));
        const focusable = candidates.find(isKeyboardReachable);
        if (focusable) add(focusable, "hidden-focusable", "4.1.2", "Focusable inside aria-hidden=\"true\": keyboard users reach something screen readers are told is not there.");
    }
    for (const positive of Array.from(document.querySelectorAll("[tabindex]"))) {
        if (Number(positive.getAttribute("tabindex")) > 0) add(positive, "tabindex-positive", "2.4.3", "tabindex greater than 0 moves this ahead of the page's natural order for every keyboard user.");
    }
    const ids = new Map<string, number>();
    for (const element of Array.from(document.querySelectorAll("[id]"))) ids.set(element.id, (ids.get(element.id) || 0) + 1);
    for (const referrer of Array.from(document.querySelectorAll("label[for], [aria-labelledby], [aria-describedby], [aria-controls]"))) {
        const refs = [referrer.getAttribute("for"), referrer.getAttribute("aria-labelledby"), referrer.getAttribute("aria-describedby"), referrer.getAttribute("aria-controls")]
            .filter(Boolean).join(" ").split(/\s+/).filter(Boolean);
        const duplicated = refs.find(id => (ids.get(id) || 0) > 1);
        if (duplicated) add(referrer, "duplicate-id", "4.1.2", "It refers to id \"" + duplicated + "\", which " + ids.get(duplicated) + " elements carry: the reference reaches the first one only.");
    }
    for (const heading of Array.from(document.querySelectorAll("h1, h2, h3, h4, h5, h6"))) {
        if (!isHidden(heading) && !accessibleName(heading)) add(heading, "heading-empty", "2.4.6", "An empty heading: screen-reader users navigating by headings land on nothing.");
    }
    return found;
}

/**
 * Checks the page and names, for each finding, the component that rendered the element (when Blazor did). Elements are
 * kept for highlightFinding until the next check.
 */
export async function auditPage(options?: { includeBevTools?: boolean } | null): Promise<BevA11yFinding[]> {
    const found = check(!!(options && options.includeBevTools));
    auditedElements = found.map(f => f.element as Element);
    const owners = learnKeys()
        ? await Promise.all(found.map(f => f.element ? resolveNode(f.element, false).catch(() => ({ error: "" })) : Promise.resolve({ error: "" })))
        : found.map(() => ({ error: "" }));
    return found.map((f, i) => {
        const owner = owners[i] as any;
        const result: BevA11yFinding = { rule: f.rule, wcag: f.wcag, message: f.message, element: f.element ? describeElement(f.element) : "<html>" };
        if (owner && !owner.error) {
            result.targetId = owner.targetId;
            result.instanceId = owner.instanceId;
            result.component = owner.name;
        } else if (f.element && owner && owner.error && !STATIC_MARKUP.test(owner.error)) {
            // Not "static markup": the lookup itself did not succeed (no tree yet, a stale page, a runtime that did not answer).
            result.ownerUnknown = owner.error;
        }
        return result;
    });
}

/** Outlines the element of a finding from the last check, scrolled into view. */
export function highlightFinding(index: number, label: string) {
    const element = auditedElements[index];
    clearHighlight();
    if (!element || !element.isConnected) return false;
    if (typeof element.scrollIntoView === "function") element.scrollIntoView({ block: "nearest", inline: "nearest" });
    outline(element, label);
    highlightTimer = setTimeout(clearHighlight, 2500);
    return true;
}

// ----- symbols -----

/**
 * The PDB of one assembly, for a runtime that has no files to read it from (WebAssembly): the one the runtime's own
 * resource list names for this build, so it matches the code
 * that runs. Null when the app serves none (a Release build, or one published without symbols).
 */
/**
 * The PDB the runtime's resource list names for this build, fetched with the integrity hash the list gives (so a PDB
 * of an earlier build, which a cache or an unfingerprinted name can serve, is refused) and past the HTTP cache. Null
 * when the app lists no PDB for the assembly; a failed download throws, so it is not taken for "no symbols".
 */
export async function fetchPdb(assemblyName: string): Promise<Uint8Array | null> {
    const runtime = (window as any).Blazor && (window as any).Blazor.runtime;
    const pdb = runtime && typeof runtime.getConfig === "function" ? runtime.getConfig()?.resources?.pdb : null;
    const file = assemblyName + ".pdb";
    let url: string | null = null;
    let integrity: string | undefined;
    if (Array.isArray(pdb)) {
        const entry = pdb.find((e: any) => e && (e.virtualPath === file || e.name === file));
        url = entry ? entry.resolvedUrl || "_framework/" + entry.name : null;
        integrity = entry && typeof entry.integrity === "string" ? entry.integrity : undefined;
    }
    if (!url) return null;
    const response = await fetch(new URL(url, document.baseURI).href, { integrity, cache: "no-cache" });
    if (!response.ok) throw new Error("The PDB for " + assemblyName + " could not be downloaded: HTTP " + response.status);
    return new Uint8Array(await response.arrayBuffer());
}

// ----- storage, preferences, downloads -----

export function getStorage(kind: string, patterns: string[] | null, previews?: boolean) {
    const lowered = normalizePatterns(patterns);
    const result: BevStorageEntry[] = [];
    try {
        // Inside: the getter itself throws where storage is denied (sandboxed frames, blocked cookies).
        const storage = kind === "session" ? window.sessionStorage : window.localStorage;
        for (let i = 0; i < storage.length; i++) {
            const key = storage.key(i);
            const value = storage.getItem(key!) || "";
            // Redaction happens before the value leaves the browser: BevTools never holds the plaintext. Without
            // previews (ValueAccess None) no value leaves it at all.
            const sensitive = lowered.some(p => matchesSensitivePattern(key || "", p)) || looksLikeSecret(value);
            result.push({
                key,
                size: value.length,
                preview: previews === false ? "«hidden»" : sensitive ? REDACTED : clip(value, 120) + (value.length > 120 ? "…" : ""),
                redacted: sensitive || previews === false,
            });
        }
    } catch (err) {
        result.push({ key: "(error)", size: 0, preview: String(err), redacted: false });
    }
    return result;
}

/** The page's other storage, read on request: structure and sizes, never a cookie's value or a cached response. */
export interface BevAppStorage {
    /** Cookies script can read (HttpOnly ones are invisible to the page): names and sizes; the values are never read. */
    cookies: { name: string; size: number }[];
    /** IndexedDB databases by name and version; null where the browser cannot list them. The databases are not opened. */
    indexedDb: { name: string; version: number }[] | null;
    /** Cache Storage caches (a service worker's offline copy) and how many requests each holds. */
    caches: { name: string; entries: number }[] | null;
    serviceWorkers: { scope: string; active: string | null; activeState: string | null; waiting: string | null; installing: string | null }[] | null;
    /** Whether a service worker controls this page, and which script. */
    controller: string | null;
    usageBytes: number | null;
    quotaBytes: number | null;
    /** Usage per kind of storage (Chromium): indexedDB, caches, serviceWorkerRegistrations, fileSystem. */
    usageDetails: { [kind: string]: number } | null;
    persisted: boolean | null;
    errors: string[];
}

const MAX_STORAGE_ITEMS = 200;

/** Runs one part of the inventory, given up after a timeout; the work sees `cancelled` then, and starts nothing more. */
async function settle<T>(work: (state: { cancelled: boolean }) => Promise<T>, errors: string[], what: string, timeoutMs = 3000): Promise<T | null> {
    const state = { cancelled: false };
    try {
        return await Promise.race([work(state), new Promise<T>((_, reject) => setTimeout(() => { state.cancelled = true; reject(new Error("timed out")); }, timeoutMs))]);
    } catch (err: any) {
        errors.push(what + ": " + clip(String(err && err.message || err), 200));
        return null;
    }
}

export async function getAppStorage(): Promise<BevAppStorage> {
    const errors: string[] = [];
    const cookies: BevAppStorage["cookies"] = [];
    try {
        for (const part of String(document.cookie || "").split(";")) {
            const trimmed = part.trim();
            if (!trimmed || cookies.length >= MAX_STORAGE_ITEMS) continue;
            const eq = trimmed.indexOf("=");
            // The name and the value's length: a cookie is where a session id lives. A name shaped like a credential is
            // redacted whole, judged before it is cut: a token cut short no longer looks like one.
            const name = eq < 0 ? trimmed : trimmed.slice(0, eq);
            cookies.push({ name: looksLikeSecret(name) ? REDACTED : clip(name, 200), size: eq < 0 ? 0 : trimmed.length - eq - 1 });
        }
    } catch (err) {
        errors.push("cookies: " + clip(String(err), 200));
    }

    const idb: any = (window as any).indexedDB;
    const indexedDb = idb && typeof idb.databases === "function"
        ? await settle(async () => (await idb.databases() as any[]).slice(0, MAX_STORAGE_ITEMS).map(d => ({ name: clip(String(d.name || ""), 200), version: Number(d.version) || 0 })), errors, "IndexedDB")
        : null;

    const cacheStorage: any = (window as any).caches;
    const caches = cacheStorage && typeof cacheStorage.keys === "function"
        ? await settle(async state => {
            const names: string[] = (await cacheStorage.keys()).slice(0, MAX_STORAGE_ITEMS);
            const result: { name: string; entries: number }[] = [];
            for (const name of names) {
                // open() creates a cache it does not find: one deleted since keys(), or after the timeout, is left alone.
                if (state.cancelled) break;
                const present = typeof cacheStorage.has === "function" ? await cacheStorage.has(name) : (await cacheStorage.keys()).includes(name);
                if (!present || state.cancelled) continue;
                const cache = await cacheStorage.open(name);
                result.push({ name: clip(String(name), 200), entries: (await cache.keys()).length });
            }
            return result;
        }, errors, "Cache Storage")
        : null;

    const sw: any = (navigator as any).serviceWorker;
    const script = (worker: any) => worker && worker.scriptURL ? clip(redactUrl(String(worker.scriptURL)), 400) : null;
    const serviceWorkers = sw && typeof sw.getRegistrations === "function"
        ? await settle(async () => (await sw.getRegistrations() as any[]).slice(0, MAX_STORAGE_ITEMS).map(r => ({
            scope: clip(redactUrl(String(r.scope || "")), 400),
            active: script(r.active), activeState: r.active ? String(r.active.state) : null,
            waiting: script(r.waiting), installing: script(r.installing),
        })), errors, "service workers")
        : null;

    const storageManager: any = (navigator as any).storage;
    const estimate: any = storageManager && typeof storageManager.estimate === "function" ? await settle(() => storageManager.estimate(), errors, "storage estimate") : null;
    const persisted = storageManager && typeof storageManager.persisted === "function" ? await settle<boolean>(() => storageManager.persisted(), errors, "persistence") : null;

    return {
        cookies,
        indexedDb,
        caches,
        serviceWorkers,
        controller: sw ? script(sw.controller) : null,
        usageBytes: estimate && typeof estimate.usage === "number" ? estimate.usage : null,
        quotaBytes: estimate && typeof estimate.quota === "number" ? estimate.quota : null,
        usageDetails: estimate && estimate.usageDetails ? { ...estimate.usageDetails } : null,
        persisted: typeof persisted === "boolean" ? persisted : null,
        errors,
    };
}

/** The WebAssembly runtime's linear memory in bytes (it only grows); null where there is no such runtime on the page. */
export function wasmMemory(): number | null {
    try {
        const runtime = typeof (globalThis as any).getDotnetRuntime === "function" ? (globalThis as any).getDotnetRuntime(0) : null;
        const heap = runtime && runtime.Module && runtime.Module.HEAPU8;
        return heap && typeof heap.length === "number" ? heap.length : null;
    } catch {
        return null;
    }
}

export function loadPrefs() {
    try { return window.localStorage.getItem("bit-bevtools:prefs"); } catch { return null; }
}

export function savePrefs(json: string) {
    try { window.localStorage.setItem("bit-bevtools:prefs", json); } catch { /* ignore */ }
}

export function copyText(text: string) {
    if (navigator.clipboard && navigator.clipboard.writeText) {
        return navigator.clipboard.writeText(text).then(() => true, () => false);
    }
    return false;
}

// Offers captured data as a file. The content is built on the .NET side (already redacted and bounded); this only
// hands it to the browser's download machinery and revokes the object URL afterwards.
export function downloadText(fileName: string, content: string, contentType: string) {
    try {
        const blob = new Blob([content], { type: contentType || "text/plain" });
        const url = URL.createObjectURL(blob);
        const a = document.createElement("a");
        a.href = url;
        a.download = fileName || "bit-bevtools.txt";
        a.rel = "noopener";
        a.style.display = "none";
        document.body.appendChild(a);
        a.click();
        setTimeout(() => {
            a.remove();
            URL.revokeObjectURL(url);
        }, 0);
        return true;
    } catch {
        return false;
    }
}

export { targets_ as targets };
