// Guards the fetch path against the "frozen progress bar" failure.
//
// respondWith() is a commitment: once called, the worker owns the response and the browser will
// not fall back to its own network stack, so a rejected promise becomes a hard network error for
// the page. Previous versions called respondWith unconditionally and only then decided what to
// do, routing every request on the origin through a fetch() inside the worker. A single blip on
// a proxied request that Bswup did not even care about could fail a Blazor boot asset, leaving
// Blazor half-started and the splash stuck at whatever percent it had reached until a refresh.
//
// Two invariants keep that from happening, and both are tested here:
//   1. Requests Bswup does not manage never reach respondWith at all.
//   2. The managed path never rejects - it degrades cache -> network -> stale cache -> error.

import { describe, it, expect } from 'vitest';
import { createHash, webcrypto } from 'node:crypto';
import { createServiceWorkerContext, ORIGIN, FakeBlob, FakeResponse, decodeBody } from './harness.js';

function boot({ config = {}, assets = [{ url: 'app.js', hash: 'h1' }], fetchHandler, cacheStorageError, configure } = {}) {
    const sw = createServiceWorkerContext({ fetchHandler, cacheStorageError });
    sw.addClient();
    sw.configure(config);
    sw.self.assetsManifest = { version: 'v1', assets: sw.array(assets) };
    if (configure) configure(sw);
    return sw.load();
}

const NETWORK_DOWN = async () => { throw new TypeError('Failed to fetch'); };

// The asset cache bucket every test here boots into: `bit-bswup:<scope-path> - <version>` with
// the harness's root scope and the 'v1' manifest version set in boot(). Named once so a change
// to the cache-key format is a one-line update rather than a sweep through the file.
const ASSET_CACHE = 'bit-bswup:/ - v1';
const openAssetCache = sw => sw.caches.open(ASSET_CACHE);

describe('requests Bswup does not manage', () => {
    it('ignores non-GET requests instead of proxying them', async () => {
        const sw = boot();
        const { handled } = await sw.fetchEvent({ url: `${ORIGIN}/api/orders`, method: 'POST' });
        expect(handled).toBe(false);
    });

    it('ignores server-handled URLs', async () => {
        const sw = boot({ configure: c => { c.self.serverHandledUrls = c.array([c.regex('/api/')]); } });
        const { handled } = await sw.fetchEvent({ url: `${ORIGIN}/api/orders` });
        expect(handled).toBe(false);
    });

    it('ignores URLs that match no asset', async () => {
        const sw = boot();
        const { handled } = await sw.fetchEvent({ url: `${ORIGIN}/something/unknown.txt` });
        expect(handled).toBe(false);
    });

    it('ignores a non-navigation request for the default document under forcePrerender', async () => {
        const sw = boot({ config: { forcePrerender: true, defaultUrl: 'index.html' }, assets: [{ url: 'index.html' }] });
        const { handled } = await sw.fetchEvent({ url: `${ORIGIN}/index.html` });
        expect(handled).toBe(false);
    });

    it('leaves forcePrerender navigations to the browser when there is no default document to fall back to', async () => {
        const sw = boot({ config: { forcePrerender: true, defaultUrl: '/' }, assets: [{ url: 'app.js', hash: 'h1' }] });
        const { handled } = await sw.fetchEvent({ url: `${ORIGIN}/counter`, mode: 'navigate' });
        expect(handled).toBe(false);
    });

    // The whole point: if the worker never responds, its own network stack cannot be the thing
    // that breaks the request - the browser just does what it always would.
    it('stays out of the way even when every fetch in the worker would fail', async () => {
        const sw = boot({ fetchHandler: NETWORK_DOWN });
        for (const url of [`${ORIGIN}/unknown.txt`, `${ORIGIN}/api/x`]) {
            const { handled } = await sw.fetchEvent({ url });
            expect(handled).toBe(false);
        }
    });

    it('still blocks prohibited URLs (those it must answer)', async () => {
        const sw = boot({ configure: c => { c.self.prohibitedUrls = c.array([c.regex('/admin/')]); } });
        const { handled, response } = await sw.fetchEvent({ url: `${ORIGIN}/admin/x` });
        expect(handled).toBe(true);
        expect(response.status).toBe(403);
    });
});

describe('the managed path never rejects', () => {
    const managed = { url: 'app.js', hash: 'h1' };

    it('serves a stale cached copy when the network is down', async () => {
        const sw = boot({ config: { isPassive: true }, assets: [managed], fetchHandler: NETWORK_DOWN });
        const cache = await openAssetCache(sw);
        await cache.put(`${ORIGIN}/app.js`, { ok: true, status: 200, body: 'stale', clone: () => ({}) });

        const { handled, response } = await sw.fetchEvent({ url: `${ORIGIN}/app.js` });
        expect(handled).toBe(true);
        expect(response.body).toBe('stale');
    });

    // Hashed assets are keyed `reqUrl.<hash>`, so a raw-URL lookup can never hit them: when
    // the current-hash entry is missing and the network is down, a previous version's copy of
    // the same URL is the only thing left that can keep the app alive.
    it('serves a previous-hash copy when the network is down', async () => {
        const sw = boot({ config: { isPassive: true }, assets: [{ url: 'app.js', hash: 'sha256-new' }], fetchHandler: NETWORK_DOWN });
        const cache = await openAssetCache(sw);
        await cache.put(`${ORIGIN}/app.js.sha256-old`, { ok: true, status: 200, body: 'previous-version', clone: () => ({}) });

        const { handled, response } = await sw.fetchEvent({ url: `${ORIGIN}/app.js` });
        expect(handled).toBe(true);
        expect(response.body).toBe('previous-version');
    });

    it('never serves a sibling file (app.js.map / app.js.br) as the stale fallback', async () => {
        const sw = boot({ config: { isPassive: true }, assets: [{ url: 'app.js', hash: 'sha256-new' }], fetchHandler: NETWORK_DOWN });
        const cache = await openAssetCache(sw);
        await cache.put(`${ORIGIN}/app.js.map`, { ok: true, status: 200, body: 'a source map', clone: () => ({}) });
        await cache.put(`${ORIGIN}/app.js.br`, { ok: true, status: 200, body: 'brotli bytes', clone: () => ({}) });
        await cache.put(`${ORIGIN}/app.js.map.sha256-x`, { ok: true, status: 200, body: 'hashed map', clone: () => ({}) });

        // A hard network error beats silently serving the wrong file's bytes.
        const { response } = await sw.fetchEvent({ url: `${ORIGIN}/app.js` });
        expect(response.type).toBe('error');
    });

    it('returns a network-error response rather than rejecting when nothing is cached', async () => {
        const sw = boot({ config: { isPassive: true }, assets: [managed], fetchHandler: NETWORK_DOWN });

        // The assertion that matters: this resolves. A rejection here is what hard-fails the
        // request in a real browser.
        const { handled, response } = await sw.fetchEvent({ url: `${ORIGIN}/app.js` });
        expect(handled).toBe(true);
        expect(response.type).toBe('error');
    });

    it('survives CacheStorage being unavailable', async () => {
        const sw = boot({
            config: { isPassive: true },
            assets: [managed],
            cacheStorageError: new Error('QuotaExceededError'),
        });
        const { handled, response } = await sw.fetchEvent({ url: `${ORIGIN}/app.js` });
        expect(handled).toBe(true);
        expect(response.status).toBe(200); // fell through to the network, no rejection
    });

    it('falls back to the plain request when the versioned one fails', async () => {
        // The `?v=` buster (and no-store headers under enableCacheControl) can be rejected by a
        // fussy proxy while the page's own plain request still succeeds.
        const seen = [];
        const sw = boot({
            config: { isPassive: true },
            assets: [managed],
            fetchHandler: async url => {
                seen.push(url);
                if (url.includes('?v=')) throw new TypeError('proxy rejected the query');
                return { ok: true, status: 200, body: 'plain', clone: () => ({ body: 'plain' }) };
            },
        });

        const { response } = await sw.fetchEvent({ url: `${ORIGIN}/app.js` });
        expect(seen.some(u => u.includes('?v='))).toBe(true);
        expect(response.body).toBe('plain');
    });

    // Retrying without integrity would serve exactly the unverified bytes SRI exists to reject.
    it('does NOT retry without integrity when the integrity-checked request fails', async () => {
        const attempts = [];
        const sw = boot({
            config: { isPassive: true, enableIntegrityCheck: true },
            assets: [{ url: 'app.js', hash: 'sha256-abc' }],
            fetchHandler: async url => { attempts.push(url); throw new TypeError('integrity mismatch'); },
        });

        const { handled, response } = await sw.fetchEvent({ url: `${ORIGIN}/app.js` });
        expect(handled).toBe(true);
        expect(response.type).toBe('error');   // failed, as it must
        expect(attempts.length).toBe(1);       // and did not silently downgrade
    });

    it('serves from cache without touching the network', async () => {
        const sw = boot({ config: { isPassive: true }, assets: [managed], fetchHandler: NETWORK_DOWN });
        const cache = await openAssetCache(sw);
        await cache.put(`${ORIGIN}/app.js.h1`, { ok: true, status: 200, body: 'cached', clone: () => ({}) });

        const { response } = await sw.fetchEvent({ url: `${ORIGIN}/app.js` });
        expect(response.body).toBe('cached');
        expect(sw.fetchLog.length).toBe(0);
    });

    it('falls back to cache in active mode when the network is down', async () => {
        const sw = boot({ config: { isPassive: false }, assets: [managed], fetchHandler: NETWORK_DOWN });
        const cache = await openAssetCache(sw);
        await cache.put(`${ORIGIN}/app.js`, { ok: true, status: 200, body: 'stale', clone: () => ({}) });

        const { handled, response } = await sw.fetchEvent({ url: `${ORIGIN}/app.js` });
        expect(handled).toBe(true);
        expect(response.body).toBe('stale');
    });

    // Routing switched from an O(assets) regex scan to a Map keyed by origin+pathname; the
    // regex semantics that matter (any query tolerated, caseInsensitiveUrl folding) must hold.
    it('matches an asset URL regardless of its query string (Map lookup is query-tolerant)', async () => {
        const sw = boot({ config: { isPassive: true }, assets: [managed], fetchHandler: NETWORK_DOWN });
        const cache = await openAssetCache(sw);
        await cache.put(`${ORIGIN}/app.js.h1`, { ok: true, status: 200, body: 'cached', clone: () => ({}) });

        const { handled, response } = await sw.fetchEvent({ url: `${ORIGIN}/app.js?asp-append-version=abc123` });
        expect(handled).toBe(true);
        expect(response.body).toBe('cached');
    });

    it('matches case-insensitively when caseInsensitiveUrl is set', async () => {
        const sw = boot({ config: { isPassive: true, caseInsensitiveUrl: true }, assets: [managed], fetchHandler: NETWORK_DOWN });
        const cache = await openAssetCache(sw);
        await cache.put(`${ORIGIN}/app.js.h1`, { ok: true, status: 200, body: 'cached', clone: () => ({}) });

        const { handled, response } = await sw.fetchEvent({ url: `${ORIGIN}/APP.JS` });
        expect(handled).toBe(true);
        expect(response.body).toBe('cached');
    });
});

// Media elements fetch audio/video with Range headers. Answering a ranged request with a
// cached full 200 breaks playback (Safari refuses it outright), and caching a server's 206
// under the asset's key would pin a fragment into the cache as if it were the whole file.
describe('range requests', () => {
    const managed = { url: 'clip.mp4', hash: 'h1' };
    const includeMp4 = c => { c.self.assetsInclude = c.array([c.regex('\\.mp4$')]); };
    const TEXT = '0123456789';
    // A REAL FakeResponse, not a hand-rolled object: its one-shot body and clone-after-use
    // throw are exactly what protects the clone-before-read discipline in applyRangeHeader -
    // a fixture with a free clone() would keep these tests green with the clone deleted.
    const fullBody = () => new FakeResponse(TEXT, { status: 200, headers: { 'content-type': 'video/mp4' } });
    const decode = decodeBody;

    async function bootCached() {
        const sw = boot({ config: { isPassive: true }, assets: [managed], fetchHandler: NETWORK_DOWN, configure: includeMp4 });
        const cache = await openAssetCache(sw);
        await cache.put(`${ORIGIN}/clip.mp4.h1`, fullBody());
        return sw;
    }

    it('serves a real 206 slice from the cached full body', async () => {
        const sw = await bootCached();
        const { handled, response } = await sw.fetchEvent({ url: `${ORIGIN}/clip.mp4`, headers: { range: 'bytes=2-5' } });
        expect(handled).toBe(true);
        expect(response.status).toBe(206);
        expect(decode(response)).toBe('2345');
        expect(response.headers.get('content-range')).toBe('bytes 2-5/10');
        expect(response.headers.get('content-length')).toBe('4');
    });

    it('supports open-ended and suffix ranges', async () => {
        const sw = await bootCached();

        const openEnded = await sw.fetchEvent({ url: `${ORIGIN}/clip.mp4`, headers: { range: 'bytes=4-' } });
        expect(openEnded.response.status).toBe(206);
        expect(decode(openEnded.response)).toBe('456789');

        const suffix = await sw.fetchEvent({ url: `${ORIGIN}/clip.mp4`, headers: { range: 'bytes=-3' } });
        expect(suffix.response.status).toBe(206);
        expect(decode(suffix.response)).toBe('789');
        expect(suffix.response.headers.get('content-range')).toBe('bytes 7-9/10');
    });

    it('falls back to the full response for multi-range, foreign-unit or unsatisfiable specs', async () => {
        const sw = await bootCached();
        for (const range of ['bytes=0-2,5-7', 'bytes=99-', 'lines=1-2', 'bytes=-0']) {
            const { response } = await sw.fetchEvent({ url: `${ORIGIN}/clip.mp4`, headers: { range } });
            expect(response.status).toBe(200); // unchanged full body - the pre-slicing behavior
            expect(response.body).toBe(TEXT);
        }
    });

    it('never caches a 206 partial response under the asset key', async () => {
        // Active-mode miss with a ranged request: the page's own request goes out and the
        // server honors the Range with a 206. response.ok is TRUE for 206, so without an
        // explicit guard the fragment would be cached and served later as the whole file.
        const sw = boot({
            config: { isPassive: false },
            assets: [managed],
            fetchHandler: async () => ({ ok: true, status: 206, body: '23', clone: () => ({ status: 206, body: '23' }) }),
            configure: includeMp4,
        });

        // The Cache API itself also rejects 206 puts, so an empty cache alone cannot prove
        // the worker's own guard exists - assert the put was never even attempted.
        const cache = await openAssetCache(sw);
        let putAttempts = 0;
        const originalPut = cache.put.bind(cache);
        cache.put = async (...args) => { putAttempts++; return originalPut(...args); };

        const { response } = await sw.fetchEvent({ url: `${ORIGIN}/clip.mp4`, headers: { range: 'bytes=2-3' } });
        expect(response.status).toBe(206); // the server's partial passes through untouched
        expect(putAttempts).toBe(0);
        expect(sw.caches.snapshot()[ASSET_CACHE] || []).toHaveLength(0);
    });

    it('sends a ranged passive-mode fetch with the page\'s own request so the server can answer 206', async () => {
        const seen = [];
        const sw = boot({
            config: { isPassive: true },
            assets: [managed],
            fetchHandler: async url => { seen.push(url); return { ok: true, status: 206, body: '23', clone: () => ({}) }; },
            configure: includeMp4,
        });

        const { response } = await sw.fetchEvent({ url: `${ORIGIN}/clip.mp4`, headers: { range: 'bytes=2-3' } });
        expect(response.status).toBe(206);
        // The versioned request would have dropped the Range header (full download per range
        // request) - the plain request keeps it, so no `?v=` may appear.
        expect(seen).toHaveLength(1);
        expect(seen[0].includes('?v=')).toBe(false);
    });

    // blob() yields the DECODED body, while browsers keep the Content-Encoding header of a decoded
    // response - Chromium does for cached ones, so every asset a compressing host (MapStaticAssets)
    // served carries one, next to the compressed Content-Length. The slice is decoded bytes: it has
    // to be served as a 206 that declares no encoding. Skipping such responses (the earlier behavior)
    // left those hosts without a single 206 - the browser suite caught it.
    it('slices the decoded body of a cached response that still declares a content encoding', async () => {
        const sw = boot({ config: { isPassive: true }, assets: [managed], fetchHandler: NETWORK_DOWN, configure: includeMp4 });
        const cache = await openAssetCache(sw);
        await cache.put(`${ORIGIN}/clip.mp4.h1`, new FakeResponse(TEXT, { status: 200, headers: new Headers({ 'content-encoding': 'br', 'content-length': '7', 'content-type': 'video/mp4' }) }));

        const { response } = await sw.fetchEvent({ url: `${ORIGIN}/clip.mp4`, headers: { range: 'bytes=2-5' } });
        expect(response.status).toBe(206);
        expect(decode(response)).toBe('2345');
        expect(response.headers.get('content-encoding')).toBeNull();
        expect(response.headers.get('content-length')).toBe('4');
        expect(response.headers.get('content-range')).toBe('bytes 2-5/10');
        expect(response.headers.get('content-type')).toBe('video/mp4');
    });

    // 'identity' is the no-op encoding and must still slice normally.
    it('still slices when the content encoding is identity', async () => {
        const sw = boot({ config: { isPassive: true }, assets: [managed], fetchHandler: NETWORK_DOWN, configure: includeMp4 });
        const cache = await openAssetCache(sw);
        await cache.put(`${ORIGIN}/clip.mp4.h1`, new FakeResponse(TEXT, { status: 200, headers: new Headers({ 'content-encoding': 'identity' }) }));

        const { response } = await sw.fetchEvent({ url: `${ORIGIN}/clip.mp4`, headers: { range: 'bytes=2-5' } });
        expect(response.status).toBe(206);
        expect(decode(response)).toBe('2345');
    });
});

// The active-mode heal path caches whatever it fetches under the asset key. With SRI enabled it
// must fetch the VERIFIED versioned request (integrity attached), not the page's plain request -
// otherwise a lazily-healed asset (missed a lax precache, or evicted) could cache tampered bytes
// and serve them offline as trusted. Every other download path already attaches integrity.
describe('active-mode lazy heal respects integrity', () => {
    const asset = { url: 'app.js', hash: 'sha256-abc' };

    it('fetches the verified versioned request, not the plain page request', async () => {
        const seen = [];
        const sw = boot({
            config: { isPassive: false, enableIntegrityCheck: true },
            assets: [asset],
            fetchHandler: async (url, req) => { seen.push({ url, integrity: req && req.integrity }); return new FakeResponse('verified', { status: 200 }); },
        });

        const { handled, response } = await sw.fetchEvent({ url: `${ORIGIN}/app.js` });
        expect(handled).toBe(true);
        expect(decodeBody(response)).toBe('verified');
        // The versioned request carries the ?v= buster and the integrity attribute; the plain
        // page request carries neither. ?v= present proves the heal did not downgrade SRI.
        expect(seen).toHaveLength(1);
        expect(seen[0].url.includes('?v=')).toBe(true);
        expect(seen[0].integrity).toBe('sha256-abc');
    });

    it('does not cache tampered bytes when the verified fetch fails SRI', async () => {
        const sw = boot({
            config: { isPassive: false, enableIntegrityCheck: true },
            assets: [asset],
            fetchHandler: async () => { throw new TypeError('integrity mismatch'); },
        });

        const { response } = await sw.fetchEvent({ url: `${ORIGIN}/app.js` });
        expect(response.type).toBe('error'); // failed, not served
        expect(sw.caches.snapshot()[ASSET_CACHE] || []).toHaveLength(0);
    });

    // A ranged heal keeps the page's own request: a 206 can't be SRI-verified and Safari needs
    // the Range to reach the server, so the versioned/integrity request must NOT be substituted.
    it('keeps the plain request for a ranged heal even with integrity enabled', async () => {
        const seen = [];
        const sw = boot({
            config: { isPassive: false, enableIntegrityCheck: true },
            assets: [asset],
            fetchHandler: async url => { seen.push(url); return new FakeResponse('part', { status: 206 }); },
        });

        const { response } = await sw.fetchEvent({ url: `${ORIGIN}/app.js`, headers: { range: 'bytes=0-1' } });
        expect(response.status).toBe(206);
        expect(seen).toHaveLength(1);
        expect(seen[0].includes('?v=')).toBe(false); // plain request, Range preserved
    });
});

describe('a full answer to a ranged request with integrity enabled', () => {
    const TEXT = '0123456789';
    const hash = `sha256-${createHash('sha256').update(TEXT).digest('base64')}`;
    const includeMp4 = c => { c.self.assetsInclude = c.array([c.regex('\\.mp4$')]); };

    const bootServing = (isPassive, body) => boot({
        config: { isPassive, enableIntegrityCheck: true, crypto: webcrypto },
        assets: [{ url: 'clip.mp4', hash }],
        fetchHandler: async () => new FakeResponse(body, { status: 200, headers: { 'content-type': 'video/mp4' } }),
        configure: includeMp4,
    });

    for (const isPassive of [false, true]) {
        const mode = isPassive ? 'passive' : 'active';

        it(`does not cache bytes that do not match the hash in ${mode} mode`, async () => {
            const sw = bootServing(isPassive, 'tampered!!');

            const { response } = await sw.fetchEvent({ url: `${ORIGIN}/clip.mp4`, headers: { range: 'bytes=2-5' } });
            expect(response.status).toBe(200);
            expect(decodeBody(response)).toBe('tampered!!');
            expect(sw.caches.snapshot()[ASSET_CACHE] || []).toHaveLength(0);
        });

        it(`caches bytes that match the hash in ${mode} mode`, async () => {
            const sw = bootServing(isPassive, TEXT);

            const { response } = await sw.fetchEvent({ url: `${ORIGIN}/clip.mp4`, headers: { range: 'bytes=2-5' } });
            expect(response.status).toBe(200);
            expect(sw.caches.snapshot()[ASSET_CACHE]).toEqual([`${ORIGIN}/clip.mp4.${hash}`]);

            const cached = await (await openAssetCache(sw)).match(`${ORIGIN}/clip.mp4.${hash}`);
            expect(cached.status).toBe(200);
            expect(decodeBody(cached)).toBe(TEXT);
        });
    }

    it('caches bytes that match a hash written without base64 padding', async () => {
        const unpadded = hash.replace(/=+$/, '');
        const sw = boot({
            config: { isPassive: false, enableIntegrityCheck: true, crypto: webcrypto },
            assets: [{ url: 'clip.mp4', hash: unpadded }],
            fetchHandler: async () => new FakeResponse(TEXT, { status: 200 }),
            configure: includeMp4,
        });

        await sw.fetchEvent({ url: `${ORIGIN}/clip.mp4`, headers: { range: 'bytes=2-5' } });
        expect(sw.caches.snapshot()[ASSET_CACHE]).toEqual([`${ORIGIN}/clip.mp4.${unpadded}`]);
    });
});

// The other two ways an integrity-checked asset reaches lazyFill through a request that carried no
// integrity attribute: the verified request could not be built (createNewAssetRequest throws on a
// URL it cannot compose, and the guarded call sites fall back to the page's own request), and an
// opaque answer, whose bytes cannot be read - so cannot be hashed - at all.
describe('bytes fetched without the integrity attribute', () => {
    const TEXT = 'console.log(1);';
    const hash = `sha256-${createHash('sha256').update(TEXT).digest('base64')}`;

    // Only the integrity-carrying request fails to build; the worker's other Requests are untouched.
    const failVerifiedRequest = c => {
        const Request = c.self.Request;
        c.self.Request = function (url, init) {
            if (init && init.integrity) throw new TypeError("Failed to construct 'Request': Invalid URL");
            return new Request(url, init);
        };
    };

    const bootServing = (isPassive, body) => boot({
        config: { isPassive, enableIntegrityCheck: true, crypto: webcrypto },
        assets: [{ url: 'app.js', hash }],
        fetchHandler: async () => new FakeResponse(body, { status: 200 }),
        configure: failVerifiedRequest,
    });

    for (const isPassive of [false, true]) {
        const mode = isPassive ? 'passive' : 'active';

        it(`hashes what the page's own request fetched when the verified one cannot be built in ${mode} mode`, async () => {
            const tampered = bootServing(isPassive, 'tampered');
            const { response } = await tampered.fetchEvent({ url: `${ORIGIN}/app.js` });
            expect(decodeBody(response)).toBe('tampered');
            expect(tampered.caches.snapshot()[ASSET_CACHE] || []).toHaveLength(0);

            const genuine = bootServing(isPassive, TEXT);
            await genuine.fetchEvent({ url: `${ORIGIN}/app.js` });
            expect(genuine.caches.snapshot()[ASSET_CACHE]).toEqual([`${ORIGIN}/app.js.${hash}`]);
        });
    }

    it('serves but does not cache an opaque answer it cannot verify', async () => {
        const CDN = 'https://cdn.example.com/clip.mp4';
        // A browser hands the worker none of an opaque answer's bytes. This one hands over bytes that
        // WOULD match the hash, with a crypto to hash them: so only lazyFill's opaque guard keeps it
        // out of the cache - not a hash mismatch, and not a fixture too thin to read, whose failure
        // lazyFill's catch would swallow just the same and pass this test with the guard gone.
        const opaque = () => Object.assign(new FakeResponse(TEXT, { status: 0 }), { type: 'opaque', clone: opaque });
        const sw = boot({
            config: { isPassive: true, enableIntegrityCheck: true, crypto: webcrypto },
            assets: [],
            fetchHandler: async () => opaque(),
            configure: c => { c.self.externalAssets = c.array([{ url: CDN, hash }]); },
        });

        // A ranged media request goes out as the page sent it - here a cross-origin no-cors one.
        const { handled, response } = await sw.fetchEvent({ url: CDN, mode: 'no-cors', headers: { range: 'bytes=0-1' } });
        expect(handled).toBe(true);
        expect(response.type).toBe('opaque');
        expect(sw.caches.snapshot()[ASSET_CACHE] || []).toHaveLength(0);
    });
});

// Offline navigation is the core feature: every route the user deep-links to must come back
// as the cached app shell, while URLs the server owns (and URLs that ARE assets) must not.
describe('offline navigation (SPA default document)', () => {
    const assets = [
        { url: 'index.html', hash: 'idx' },
        { url: 'manifest.json', hash: 'mf' },
    ];

    async function bootOffline(configure) {
        const sw = boot({ config: { isPassive: true }, assets, fetchHandler: NETWORK_DOWN, configure });
        const cache = await openAssetCache(sw);
        await cache.put(`${ORIGIN}/index.html.idx`, { ok: true, status: 200, body: 'the app shell', clone: () => ({}) });
        await cache.put(`${ORIGIN}/manifest.json.mf`, { ok: true, status: 200, body: '{"name":"app"}', clone: () => ({}) });
        return sw;
    }

    it('serves the cached app shell for a deep-link navigation while offline', async () => {
        const sw = await bootOffline();
        const { handled, response } = await sw.fetchEvent({ url: `${ORIGIN}/counter/42`, mode: 'navigate' });
        expect(handled).toBe(true);
        expect(response.body).toBe('the app shell');
    });

    // Opening /manifest.json (or an image) directly in a tab must show that file - serving
    // the SPA shell under an asset's URL renders markup where the browser expected data.
    it('serves the asset itself when the navigation targets a managed asset URL', async () => {
        const sw = await bootOffline();
        const { handled, response } = await sw.fetchEvent({ url: `${ORIGIN}/manifest.json`, mode: 'navigate' });
        expect(handled).toBe(true);
        expect(response.body).toBe('{"name":"app"}');
    });

    it('leaves serverRenderedUrls navigations to the network', async () => {
        const sw = await bootOffline(c => { c.self.serverRenderedUrls = c.array([c.regex('/account/')]); });
        const { handled } = await sw.fetchEvent({ url: `${ORIGIN}/account/login`, mode: 'navigate' });
        expect(handled).toBe(false);
    });

    it('leaves navigations alone when no asset matches the default document', async () => {
        const sw = boot({ config: { isPassive: true, defaultUrl: 'missing.html' }, assets, fetchHandler: NETWORK_DOWN });
        const { handled } = await sw.fetchEvent({ url: `${ORIGIN}/counter`, mode: 'navigate' });
        expect(handled).toBe(false);
    });

    // A RegExp externalAssets entry that happens to match a route URL must not hijack the
    // navigation away from the app shell: pattern assets are keyed by the live request URL,
    // so the route would be cached as a bogus "pattern generation" and answered with a
    // network error offline instead of the shell.
    it('never lets a pattern asset hijack a navigation', async () => {
        const sw = await bootOffline(c => { c.self.externalAssets = c.array([c.regex('/counter')]); });
        const { handled, response } = await sw.fetchEvent({ url: `${ORIGIN}/counter/42`, mode: 'navigate' });
        expect(handled).toBe(true);
        expect(response.body).toBe('the app shell');
    });

    // Cache-poisoning regression: an active-mode navigation whose shell entry is missing must
    // fetch the SHELL's own URL - never the route URL - because whatever comes back is written
    // under the shell's cache key. A server answering /counter with route-specific HTML would
    // otherwise become the app shell for every future navigation.
    it('a shell cache miss on a navigation fetches the shell URL, not the route URL', async () => {
        const seen = [];
        const sw = boot({
            config: { isPassive: false },
            assets,
            fetchHandler: async url => {
                seen.push(url);
                if (url.includes('index.html')) return { ok: true, status: 200, body: 'the real shell', clone: () => ({ ok: true, status: 200, body: 'the real shell' }) };
                return { ok: true, status: 200, body: 'route-specific html', clone: () => ({ ok: true, status: 200, body: 'route-specific html' }) };
            },
        });

        const { handled, response } = await sw.fetchEvent({ url: `${ORIGIN}/counter/42`, mode: 'navigate' });
        expect(handled).toBe(true);
        expect(response.body).toBe('the real shell');
        expect(seen.some(u => u.includes('/counter'))).toBe(false); // the route URL is never fetched

        // And what landed under the shell's key is the shell, not the route's HTML.
        const cache = await openAssetCache(sw);
        const cached = await cache.match(`${ORIGIN}/index.html.idx`);
        expect(cached && cached.body).toBe('the real shell');
    });
});

// Under forcePrerender (mode 'AlwaysPrerender') the server renders every navigation, but an
// installed app must still open when the server cannot answer - the connection fails, or the
// proxy in front of it answers 502/503/504 or one of Cloudflare's 52x/530 - from the cached
// default document, exactly as NoPrerender opens it (issue #15479).
describe('forcePrerender navigations fall back to the cached default document', () => {
    const SHELL_KEY = `${ORIGIN}/`;

    function bootPrerendered({ fetchHandler, configure } = {}) {
        return boot({
            config: { mode: 'AlwaysPrerender' },
            assets: [{ url: 'app.js', hash: 'h1' }],
            fetchHandler,
            configure: c => {
                c.self.externalAssets = c.array([{ url: '/' }]);
                if (configure) configure(c);
            },
        });
    }

    async function cacheShell(sw) {
        await (await openAssetCache(sw)).put(SHELL_KEY, new FakeResponse('the app shell', { status: 200 }));
    }

    // The default document's own versioned request (the background fill) - navigations carry no ?v=.
    const isShellFetch = url => new URL(url).searchParams.has('v');

    const answering = status => async url => isShellFetch(url)
        ? new FakeResponse('the app shell', { status: 200 })
        : new FakeResponse(`server ${status}`, { status });

    it('serves what the server rendered when it answers', async () => {
        const sw = bootPrerendered({ fetchHandler: answering(200) });
        await cacheShell(sw);
        const { handled, response } = await sw.fetchEvent({ url: `${ORIGIN}/counter`, mode: 'navigate' });
        expect(handled).toBe(true);
        expect(response.body).toBe('server 200');
        expect(sw.fetchLog).toContain(`${ORIGIN}/counter`);
    });

    it('serves the cached default document when the connection fails', async () => {
        const sw = bootPrerendered({ fetchHandler: NETWORK_DOWN });
        await cacheShell(sw);
        const { handled, response } = await sw.fetchEvent({ url: `${ORIGIN}/counter/42`, mode: 'navigate' });
        expect(handled).toBe(true);
        expect(response.body).toBe('the app shell');
    });

    for (const status of [502, 503, 504, 520, 521, 522, 523, 524, 525, 526, 527, 530]) {
        it(`serves the cached default document when a gateway answers ${status}`, async () => {
            const sw = bootPrerendered({ fetchHandler: answering(status) });
            await cacheShell(sw);
            const { response } = await sw.fetchEvent({ url: `${ORIGIN}/`, mode: 'navigate' });
            expect(response.body).toBe('the app shell');
        });
    }

    // A 404 or a 500 is the app's own answer - it must reach the page as the server sent it.
    for (const status of [404, 500, 501]) {
        it(`passes the server's own ${status} through`, async () => {
            const sw = bootPrerendered({ fetchHandler: answering(status) });
            await cacheShell(sw);
            const { response } = await sw.fetchEvent({ url: `${ORIGIN}/missing`, mode: 'navigate' });
            expect(response.status).toBe(status);
            expect(response.body).toBe(`server ${status}`);
        });
    }

    it('serves the gateway error when nothing is cached', async () => {
        const sw = bootPrerendered({ fetchHandler: answering(502) });
        const { response } = await sw.fetchEvent({ url: `${ORIGIN}/`, mode: 'navigate' });
        expect(response.status).toBe(502);
    });

    it('answers a network error when the server is unreachable and nothing is cached', async () => {
        const sw = bootPrerendered({ fetchHandler: NETWORK_DOWN });
        const { handled, response } = await sw.fetchEvent({ url: `${ORIGIN}/`, mode: 'navigate' });
        expect(handled).toBe(true);
        expect(response.type).toBe('error');
    });

    it('falls back to a copy cached under a previous hash of the default document', async () => {
        const sw = boot({
            config: { forcePrerender: true, defaultUrl: 'index.html' },
            assets: [{ url: 'index.html', hash: 'sha256-new' }],
            fetchHandler: NETWORK_DOWN,
        });
        await (await openAssetCache(sw)).put(`${ORIGIN}/index.html.sha256-old`, new FakeResponse('the old shell', { status: 200 }));
        const { response } = await sw.fetchEvent({ url: `${ORIGIN}/counter`, mode: 'navigate' });
        expect(response.body).toBe('the old shell');
    });

    it('rebuilds a redirected cached default document for the navigation', async () => {
        const sw = bootPrerendered({ fetchHandler: NETWORK_DOWN });
        await (await openAssetCache(sw)).put(SHELL_KEY, new FakeResponse('the app shell', { status: 200, redirected: true }));
        const { response } = await sw.fetchEvent({ url: `${ORIGIN}/counter`, mode: 'navigate' });
        expect(response.redirected).toBe(false);
        expect(decodeBody(response)).toBe('the app shell');
    });

    // A passive install precaches nothing, and no navigation ever requests the default document
    // under forcePrerender - so a navigation the server answered caches it in the background.
    it('caches the default document after a navigation the server answered', async () => {
        const sw = bootPrerendered({ fetchHandler: answering(200) });
        await sw.fetchEvent({ url: `${ORIGIN}/counter`, mode: 'navigate' });

        const shellFetch = sw.fetchLog.find(isShellFetch);
        expect(shellFetch).toBeDefined();
        expect(new URL(shellFetch).pathname).toBe('/'); // the default document's URL, never the route's
        const cached = await (await openAssetCache(sw)).match(SHELL_KEY);
        expect(cached && cached.body).toBe('the app shell');

        // Once cached, later navigations do not download it again.
        const before = sw.fetchLog.length;
        await sw.fetchEvent({ url: `${ORIGIN}/other`, mode: 'navigate' });
        await sw.fetchEvent({ url: `${ORIGIN}/third`, mode: 'navigate' });
        expect(sw.fetchLog.slice(before).filter(isShellFetch)).toHaveLength(0);
    });

    // The page that installed the worker is not controlled by it, so the first install caches
    // the default document itself - the app opens offline without a second online navigation.
    it('caches the default document during a passive first install', async () => {
        const sw = bootPrerendered({ fetchHandler: answering(200) });
        await sw.fire('install');

        const shellFetches = sw.fetchLog.filter(isShellFetch);
        expect(shellFetches).toHaveLength(1);
        expect(new URL(shellFetches[0]).pathname).toBe('/');
        const cached = await (await openAssetCache(sw)).match(SHELL_KEY);
        expect(cached && cached.body).toBe('the app shell');
    });

    // A copy lost while the worker stays alive (cache clear, storage eviction) is fetched again.
    it('refills the default document after it disappears from the cache', async () => {
        const sw = bootPrerendered({ fetchHandler: answering(200) });
        await sw.fetchEvent({ url: `${ORIGIN}/counter`, mode: 'navigate' });
        expect(await (await openAssetCache(sw)).match(SHELL_KEY)).toBeTruthy();

        await (await openAssetCache(sw)).delete(SHELL_KEY);
        const before = sw.fetchLog.length;
        await sw.fetchEvent({ url: `${ORIGIN}/other`, mode: 'navigate' });
        expect(sw.fetchLog.slice(before).filter(isShellFetch)).toHaveLength(1);
        const cached = await (await openAssetCache(sw)).match(SHELL_KEY);
        expect(cached && cached.body).toBe('the app shell');
    });

    // A sign-in page (an expired session cookie) or a captive portal answering for the shell is not
    // the shell, and must never be what an offline navigation gets.
    it('does not cache a default document that was redirected elsewhere', async () => {
        const sw = bootPrerendered({
            fetchHandler: async url => isShellFetch(url)
                ? new FakeResponse('a sign-in page', { status: 200, redirected: true, url: `${ORIGIN}/Account/Login` })
                : new FakeResponse('server 200', { status: 200 }),
        });
        await sw.fetchEvent({ url: `${ORIGIN}/counter`, mode: 'navigate' });
        expect(sw.fetchLog.filter(isShellFetch)).toHaveLength(1);
        expect(await (await openAssetCache(sw)).match(SHELL_KEY)).toBeFalsy();
    });

    // A broad RegExp externalAssets entry must not hijack a route away from the server: the
    // route still goes network first, and falls back to the default document, never cache-first.
    it('does not let a pattern asset capture a route navigation', async () => {
        let online = true;
        const sw = bootPrerendered({
            fetchHandler: async url => {
                if (!online) throw new TypeError('Failed to fetch');
                return isShellFetch(url)
                    ? new FakeResponse('the app shell', { status: 200 })
                    : new FakeResponse(`server ${new URL(url).pathname}`, { status: 200 });
            },
            configure: c => { c.self.externalAssets = c.array([{ url: '/' }, { url: c.regex('/content/.*') }]); },
        });
        await cacheShell(sw);

        const first = await sw.fetchEvent({ url: `${ORIGIN}/content/page`, mode: 'navigate' });
        expect(first.response.body).toBe('server /content/page');
        const second = await sw.fetchEvent({ url: `${ORIGIN}/content/page`, mode: 'navigate' });
        expect(second.response.body).toBe('server /content/page');
        expect(sw.fetchLog.filter(u => u === `${ORIGIN}/content/page`)).toHaveLength(2);

        online = false;
        const offline = await sw.fetchEvent({ url: `${ORIGIN}/content/page`, mode: 'navigate' });
        expect(offline.response.body).toBe('the app shell');
    });

    // The background fill is best-effort: nothing it does may turn the server's answer into a
    // failed navigation (the promise handed to respondWith must never reject).
    it('serves the server answer even when the event refuses waitUntil', async () => {
        const sw = bootPrerendered({ fetchHandler: answering(200) });
        let responded;
        sw.handlers.fetch({
            request: { url: `${ORIGIN}/counter`, method: 'GET', mode: 'navigate' },
            respondWith: p => { responded = p; },
            waitUntil: () => { throw new Error('InvalidStateError'); },
        });
        const response = await responded;
        expect(response.body).toBe('server 200');
    });

    it('does not cache anything after a navigation the server could not answer', async () => {
        const sw = bootPrerendered({ fetchHandler: answering(502) });
        await sw.fetchEvent({ url: `${ORIGIN}/counter`, mode: 'navigate' });
        expect(sw.fetchLog.some(isShellFetch)).toBe(false);
    });

    it('leaves serverRenderedUrls navigations to the browser', async () => {
        const sw = bootPrerendered({ configure: c => { c.self.serverRenderedUrls = c.array([c.regex('/account/')]); } });
        const { handled } = await sw.fetchEvent({ url: `${ORIGIN}/account/login`, mode: 'navigate' });
        expect(handled).toBe(false);
    });

    it('still serves a managed asset opened directly in a tab from the cache', async () => {
        const sw = bootPrerendered({ fetchHandler: NETWORK_DOWN });
        await (await openAssetCache(sw)).put(`${ORIGIN}/app.js.h1`, new FakeResponse('the script', { status: 200 }));
        const { response } = await sw.fetchEvent({ url: `${ORIGIN}/app.js`, mode: 'navigate' });
        expect(response.body).toBe('the script');
    });
});

// A Blazor Server or Auto app shell carries the descriptor its circuit starts with, and ASP.NET
// Core rejects it 5 minutes after the document was rendered - so a cached shell older than that
// cannot start a circuit. networkFirstDefaultDocument answers every navigation with a fresh copy
// of the default document (its own URL with noPrerenderQuery, never the route), and the cached
// copy only when the server does not return one (issue #15656).
describe('networkFirstDefaultDocument navigations get a fresh default document', () => {
    const SHELL_KEY = `${ORIGIN}/`;

    function bootNetworkFirst({ fetchHandler, config = {}, configure } = {}) {
        return boot({
            config: { mode: 'InitialPrerender', networkFirstDefaultDocument: true, ...config },
            assets: [{ url: 'app.js', hash: 'h1' }],
            fetchHandler,
            configure: c => {
                c.self.externalAssets = c.array([{ url: '/' }]);
                if (configure) configure(c);
            },
        });
    }

    async function cacheShell(sw, body = 'the cached shell') {
        await (await openAssetCache(sw)).put(SHELL_KEY, new FakeResponse(body, { status: 200 }));
    }

    const isShellFetch = url => new URL(url).searchParams.has('v');

    const answering = status => async url => isShellFetch(url)
        ? new FakeResponse(status === 200 ? 'a fresh shell' : `shell ${status}`, { status })
        : new FakeResponse(`server ${status}`, { status });

    it('serves a fresh default document from the server instead of the cached one', async () => {
        const sw = bootNetworkFirst({ fetchHandler: answering(200) });
        await cacheShell(sw);
        const { handled, response } = await sw.fetchEvent({ url: `${ORIGIN}/counter`, mode: 'navigate' });
        expect(handled).toBe(true);
        expect(response.body).toBe('a fresh shell');
    });

    // The route itself must never reach the server - that is what forcePrerender does, and what
    // would prerender every navigation with its data.
    it('requests the default document with noPrerenderQuery, never the route', async () => {
        const sw = bootNetworkFirst({ fetchHandler: answering(200) });
        await sw.fetchEvent({ url: `${ORIGIN}/counter`, mode: 'navigate' });
        expect(sw.fetchLog).toHaveLength(1);
        const shell = new URL(sw.fetchLog[0]);
        expect(shell.pathname).toBe('/');
        expect(shell.searchParams.get('no-prerender')).toBe('true');
        expect(sw.fetchLog).not.toContain(`${ORIGIN}/counter`);
    });

    it('fetches the default document again on every navigation', async () => {
        const sw = bootNetworkFirst({ fetchHandler: answering(200) });
        await sw.fetchEvent({ url: `${ORIGIN}/counter`, mode: 'navigate' });
        await sw.fetchEvent({ url: `${ORIGIN}/counter`, mode: 'navigate' });
        await sw.fetchEvent({ url: `${ORIGIN}/`, mode: 'navigate' });
        expect(sw.fetchLog.filter(isShellFetch)).toHaveLength(3);
    });

    it('replaces the cached default document with the fresh copy', async () => {
        const sw = bootNetworkFirst({ fetchHandler: answering(200) });
        await cacheShell(sw);
        await sw.fetchEvent({ url: `${ORIGIN}/counter`, mode: 'navigate' });
        const cached = await (await openAssetCache(sw)).match(SHELL_KEY);
        expect(cached && cached.body).toBe('a fresh shell');
    });

    it('serves the cached default document when the connection fails', async () => {
        const sw = bootNetworkFirst({ fetchHandler: NETWORK_DOWN });
        await cacheShell(sw);
        const { response } = await sw.fetchEvent({ url: `${ORIGIN}/counter/42`, mode: 'navigate' });
        expect(response.body).toBe('the cached shell');
    });

    // The request targets the shell, not the route: its error is never the route's own page.
    for (const status of [404, 500, 502, 503]) {
        it(`serves the cached default document when the server answers ${status}`, async () => {
            const sw = bootNetworkFirst({ fetchHandler: answering(status) });
            await cacheShell(sw);
            const { response } = await sw.fetchEvent({ url: `${ORIGIN}/counter`, mode: 'navigate' });
            expect(response.body).toBe('the cached shell');
            const cached = await (await openAssetCache(sw)).match(SHELL_KEY);
            expect(cached.body).toBe('the cached shell');
        });
    }

    it("serves the server's error when nothing is cached", async () => {
        const sw = bootNetworkFirst({ fetchHandler: answering(502) });
        const { response } = await sw.fetchEvent({ url: `${ORIGIN}/`, mode: 'navigate' });
        expect(response.status).toBe(502);
        expect(await (await openAssetCache(sw)).match(SHELL_KEY)).toBeFalsy();
    });

    it('answers a network error when the server is unreachable and nothing is cached', async () => {
        const sw = bootNetworkFirst({ fetchHandler: NETWORK_DOWN });
        const { handled, response } = await sw.fetchEvent({ url: `${ORIGIN}/`, mode: 'navigate' });
        expect(handled).toBe(true);
        expect(response.type).toBe('error');
    });

    it('falls back to a copy cached under a previous hash of the default document', async () => {
        const sw = boot({
            config: { networkFirstDefaultDocument: true, defaultUrl: 'index.html' },
            assets: [{ url: 'index.html', hash: 'sha256-new' }],
            fetchHandler: NETWORK_DOWN,
        });
        await (await openAssetCache(sw)).put(`${ORIGIN}/index.html.sha256-old`, new FakeResponse('the old shell', { status: 200 }));
        const { response } = await sw.fetchEvent({ url: `${ORIGIN}/counter`, mode: 'navigate' });
        expect(response.body).toBe('the old shell');
    });

    it('rebuilds a redirected fresh default document for the navigation', async () => {
        const sw = bootNetworkFirst({ fetchHandler: async () => new FakeResponse('a fresh shell', { status: 200, redirected: true }) });
        const { response } = await sw.fetchEvent({ url: `${ORIGIN}/counter`, mode: 'navigate' });
        expect(response.redirected).toBe(false);
        expect(decodeBody(response)).toBe('a fresh shell');
    });

    it('leaves the default document cache first without the setting', async () => {
        const sw = bootNetworkFirst({ fetchHandler: answering(200), config: { networkFirstDefaultDocument: false } });
        await cacheShell(sw);
        const { response } = await sw.fetchEvent({ url: `${ORIGIN}/counter`, mode: 'navigate' });
        expect(response.body).toBe('the cached shell');
        expect(sw.fetchLog).toHaveLength(0);
    });

    it('keeps a non-navigation request for the default document cache first', async () => {
        const sw = bootNetworkFirst({ fetchHandler: answering(200) });
        await cacheShell(sw);
        const { response } = await sw.fetchEvent({ url: `${ORIGIN}/` });
        expect(response.body).toBe('the cached shell');
        expect(sw.fetchLog).toHaveLength(0);
    });

    // Blazor's enhanced navigation to the default document is a fetch() asking for HTML, and the circuit
    // starts from the descriptors it carries just as it does from a navigation's.
    it('serves a fresh default document to a fetch of it that asks for HTML', async () => {
        const sw = bootNetworkFirst({ fetchHandler: answering(200) });
        await cacheShell(sw);
        const { handled, response } = await sw.fetchEvent({ url: `${ORIGIN}/`, headers: { accept: 'text/html; blazor-enhanced-nav=on' } });
        expect(handled).toBe(true);
        expect(response.body).toBe('a fresh shell');
        expect(sw.fetchLog.filter(isShellFetch)).toHaveLength(1);
    });

    it('rebuilds a redirected fresh default document for a fetch that asks for HTML', async () => {
        const sw = bootNetworkFirst({
            fetchHandler: async () => new FakeResponse('a fresh shell', { status: 200, redirected: true, url: `${ORIGIN}/index.html?v=x` }),
        });
        const { response } = await sw.fetchEvent({ url: `${ORIGIN}/`, headers: { accept: 'text/html' } });
        // A redirected flag would make enhanced navigation move the address bar to the shell's URL.
        expect(response.redirected).toBe(false);
        expect(decodeBody(response)).toBe('a fresh shell');
    });

    // The request URL is the same on every navigation, so the HTTP cache (or a proxy) could answer it
    // with a shell rendered long ago - the stale shell this setting is there to avoid.
    it('bypasses the HTTP cache for the default document even without enableCacheControl', async () => {
        const requests = [];
        const sw = bootNetworkFirst({ fetchHandler: async (url, req) => { requests.push(req); return answering(200)(url); } });
        await sw.fetchEvent({ url: `${ORIGIN}/counter`, mode: 'navigate' });
        expect(requests).toHaveLength(1);
        expect(requests[0].cache).toBe('no-store');
        expect(requests[0].headers).toEqual([['cache-control', 'no-cache']]);
    });

    // A sign-in page (an expired session cookie) or a captive portal answering for the shell is not the
    // shell: it must not replace the cached one, and the route goes to the server, which answers or
    // redirects for it.
    for (const [name, target] of [['a sign-in page', `${ORIGIN}/Account/Login?ReturnUrl=%2F`], ['a captive portal', 'https://portal.example/login']]) {
        it(`does not cache ${name} the default document was redirected to, and sends the route to the server`, async () => {
            const sw = bootNetworkFirst({
                fetchHandler: async url => isShellFetch(url)
                    ? new FakeResponse(name, { status: 200, redirected: true, url: target })
                    : new FakeResponse('the server answer for the route', { status: 200 }),
            });
            await cacheShell(sw);
            const { response } = await sw.fetchEvent({ url: `${ORIGIN}/counter`, mode: 'navigate' });
            expect(response.body).toBe('the server answer for the route');
            expect(sw.fetchLog).toContain(`${ORIGIN}/counter`);
            const cached = await (await openAssetCache(sw)).match(SHELL_KEY);
            expect(cached.body).toBe('the cached shell');
        });
    }

    it('serves the cached default document when the default document was redirected elsewhere and the server is unreachable for the route', async () => {
        const sw = bootNetworkFirst({
            fetchHandler: async url => {
                if (!isShellFetch(url)) throw new TypeError('Failed to fetch');
                return new FakeResponse('a portal', { status: 200, redirected: true, url: 'https://portal.example/' });
            },
        });
        await cacheShell(sw);
        const { response } = await sw.fetchEvent({ url: `${ORIGIN}/counter`, mode: 'navigate' });
        expect(response.body).toBe('the cached shell');
    });

    // The host's own rewrites of the shell's path still answer with the shell.
    for (const [from, to] of [['/', '/index.html'], ['/index.html', '/']]) {
        it(`caches a default document redirected from ${from} to ${to}`, async () => {
            const sw = boot({
                config: { mode: 'InitialPrerender', networkFirstDefaultDocument: true, defaultUrl: from },
                assets: [{ url: 'app.js', hash: 'h1' }],
                fetchHandler: async () => new FakeResponse('a fresh shell', { status: 200, redirected: true, url: `${ORIGIN}${to}` }),
                configure: c => { c.self.externalAssets = c.array([{ url: from }]); },
            });
            const { response } = await sw.fetchEvent({ url: `${ORIGIN}/counter`, mode: 'navigate' });
            expect(decodeBody(response)).toBe('a fresh shell');
            expect(sw.fetchLog).toHaveLength(1);
            const cached = await (await openAssetCache(sw)).match(`${ORIGIN}${from}`);
            expect(cached && cached.body).toBe('a fresh shell');
        });
    }

    // A stalled network (or a captive portal that never answers) must not hold every navigation of an
    // installed app while a cached shell sits in the cache. The harness clamps the timeout to 5ms.
    const answeringLate = (ms = 60) => async url => {
        await new Promise(r => setTimeout(r, ms));
        return answering(200)(url);
    };

    it('serves the cached default document when the server does not answer in time', async () => {
        const sw = bootNetworkFirst({ fetchHandler: answeringLate() });
        await cacheShell(sw);
        const { response } = await sw.fetchEvent({ url: `${ORIGIN}/counter`, mode: 'navigate' });
        expect(response.body).toBe('the cached shell');
        // The late fresh copy still replaces the cached one (fetchEvent awaits every waitUntil).
        const cached = await (await openAssetCache(sw)).match(SHELL_KEY);
        expect(cached && cached.body).toBe('a fresh shell');
    });

    it('keeps waiting for the server past the timeout when nothing is cached', async () => {
        const sw = bootNetworkFirst({ fetchHandler: answeringLate() });
        const { response } = await sw.fetchEvent({ url: `${ORIGIN}/counter`, mode: 'navigate' });
        expect(response.body).toBe('a fresh shell');
    });

    it('waits for the server as long as the browser does with networkFirstDefaultDocumentTimeout 0', async () => {
        const sw = bootNetworkFirst({ fetchHandler: answeringLate(), config: { networkFirstDefaultDocumentTimeout: 0 } });
        await cacheShell(sw);
        const { response } = await sw.fetchEvent({ url: `${ORIGIN}/counter`, mode: 'navigate' });
        expect(response.body).toBe('a fresh shell');
    });

    // A fresh shell from another deploy references assets (fingerprinted scripts, an import map) this
    // worker's cache does not hold: it must not land in this worker's cache, and when its bytes prove it
    // (a hashed static index.html), the cached shell answers instead.
    describe('a fresh default document of another version', () => {
        const SHELL = '<html>this version</html>';
        const hash = `sha256-${createHash('sha256').update(SHELL).digest('base64')}`;
        const HASHED_KEY = `${ORIGIN}/index.html.${hash}`;

        const bootHashed = (body, config = {}) => boot({
            config: { networkFirstDefaultDocument: true, defaultUrl: 'index.html', crypto: webcrypto, ...config },
            assets: [{ url: 'index.html', hash }],
            fetchHandler: async () => new FakeResponse(body, { status: 200 }),
        });

        it('serves and caches a hashed default document whose bytes match its hash', async () => {
            const sw = bootHashed(SHELL);
            const { response } = await sw.fetchEvent({ url: `${ORIGIN}/counter`, mode: 'navigate' });
            expect(decodeBody(response)).toBe(SHELL);
            const cached = await (await openAssetCache(sw)).match(HASHED_KEY);
            expect(cached && decodeBody(cached)).toBe(SHELL);
        });

        it('serves the cached default document instead of a hashed one whose bytes do not match', async () => {
            const sw = bootHashed('<html>the next deploy</html>');
            await (await openAssetCache(sw)).put(HASHED_KEY, new FakeResponse(SHELL, { status: 200 }));
            const { response } = await sw.fetchEvent({ url: `${ORIGIN}/counter`, mode: 'navigate' });
            expect(decodeBody(response)).toBe(SHELL);
            const cached = await (await openAssetCache(sw)).match(HASHED_KEY);
            expect(decodeBody(cached)).toBe(SHELL);
        });

        it('serves a mismatching fresh default document without caching it when nothing is cached', async () => {
            const sw = bootHashed('<html>the next deploy</html>');
            const { response } = await sw.fetchEvent({ url: `${ORIGIN}/counter`, mode: 'navigate' });
            expect(decodeBody(response)).toBe('<html>the next deploy</html>');
            expect(await (await openAssetCache(sw)).match(HASHED_KEY)).toBeFalsy();
        });

        // A server-rendered shell differs on every request, so only a staged newer worker says the server
        // already runs another version. Its fresh shell still answers: a cached one older than 5 minutes
        // cannot start a Blazor Server circuit.
        for (const [slot, registration] of [['installing', { installing: {} }], ['waiting', { waiting: {} }]]) {
            it(`serves but does not cache a hashless fresh default document while a newer worker is ${slot}`, async () => {
                const sw = bootNetworkFirst({
                    fetchHandler: answering(200),
                    configure: c => { c.self.registration = { scope: `${ORIGIN}/`, ...registration }; },
                });
                await cacheShell(sw);
                const { response } = await sw.fetchEvent({ url: `${ORIGIN}/counter`, mode: 'navigate' });
                expect(response.body).toBe('a fresh shell');
                const cached = await (await openAssetCache(sw)).match(SHELL_KEY);
                expect(cached.body).toBe('the cached shell');
            });
        }
    });

    it('lets forcePrerender win when both are set', async () => {
        const sw = bootNetworkFirst({ fetchHandler: answering(200), config: { forcePrerender: true } });
        const { response } = await sw.fetchEvent({ url: `${ORIGIN}/counter`, mode: 'navigate' });
        expect(response.body).toBe('server 200');
        expect(sw.fetchLog).toContain(`${ORIGIN}/counter`);
    });

    it('leaves serverRenderedUrls navigations to the browser', async () => {
        const sw = bootNetworkFirst({ configure: c => { c.self.serverRenderedUrls = c.array([c.regex('/account/')]); } });
        const { handled } = await sw.fetchEvent({ url: `${ORIGIN}/account/login`, mode: 'navigate' });
        expect(handled).toBe(false);
    });

    it('still serves a managed asset opened directly in a tab from the cache', async () => {
        const sw = bootNetworkFirst({ fetchHandler: NETWORK_DOWN });
        await (await openAssetCache(sw)).put(`${ORIGIN}/app.js.h1`, new FakeResponse('the script', { status: 200 }));
        const { response } = await sw.fetchEvent({ url: `${ORIGIN}/app.js`, mode: 'navigate' });
        expect(response.body).toBe('the script');
    });
});

// A navigation request's redirect mode is 'manual', so a response with response.redirected ===
// true cannot be replayed to it - the browser throws "a redirected response was used for a
// request whose redirect mode is not 'follow'" and the navigation hard-fails. Hosts that
// 30x-redirect the shell URL ('/' -> '/index.html' on Cloudflare Pages / Netlify / many reverse
// proxies) make the followed shell response carry that flag, so offline deep-link navigations
// break. serveAsset must strip the flag by rebuilding the response before it reaches a navigation.
describe('redirected shell responses are cleaned for navigations', () => {
    const assets = [{ url: 'index.html', hash: 'idx' }];

    it('rebuilds a cached redirected shell served to a deep-link navigation', async () => {
        const sw = boot({ config: { isPassive: true }, assets, fetchHandler: NETWORK_DOWN });
        const cache = await openAssetCache(sw);
        await cache.put(`${ORIGIN}/index.html.idx`, new FakeResponse('the app shell', { status: 200, redirected: true }));

        const { handled, response } = await sw.fetchEvent({ url: `${ORIGIN}/counter/42`, mode: 'navigate' });
        expect(handled).toBe(true);
        // Body is preserved, and the redirected flag the browser rejects is gone.
        expect(decodeBody(response)).toBe('the app shell');
        expect(response.redirected).toBeFalsy();
    });

    it('rebuilds a network-fetched redirected shell on a cache miss', async () => {
        const sw = boot({
            config: { isPassive: false },
            assets,
            fetchHandler: async url =>
                url.includes('index.html')
                    ? new FakeResponse('the real shell', { status: 200, redirected: true })
                    : new FakeResponse('route html', { status: 200 }),
        });

        const { handled, response } = await sw.fetchEvent({ url: `${ORIGIN}/counter/42`, mode: 'navigate' });
        expect(handled).toBe(true);
        expect(decodeBody(response)).toBe('the real shell');
        expect(response.redirected).toBeFalsy();
    });

    // A non-navigation subresource request (script/img) has redirect mode 'follow', so a
    // redirected response is legitimate there - the worker must not needlessly rebuild it.
    it('leaves a redirected non-navigation response untouched', async () => {
        const sw = boot({
            config: { isPassive: false },
            assets: [{ url: 'app.js', hash: 'h1' }],
            fetchHandler: async () => new FakeResponse('from-network', { status: 200, redirected: true }),
        });

        const { handled, response } = await sw.fetchEvent({ url: `${ORIGIN}/app.js`, mode: 'cors' });
        expect(handled).toBe(true);
        expect(decodeBody(response)).toBe('from-network');
        expect(response.redirected).toBe(true); // not rebuilt
    });
});

// A miss in active mode means the asset failed to precache during a lax install or its cache
// entry was evicted. Install does not re-run until the next update, so the fetch path is the
// only chance to get the asset back into the cache - the documented lax semantics ("missing
// assets are filled in lazily on the first fetch" in both modes) depend on this write-back.
describe('active mode lazily heals the cache', () => {
    const managed = { url: 'app.js', hash: 'h1' };
    const networkResponse = () =>
        ({ ok: true, status: 200, body: 'from-network', clone: () => ({ ok: true, status: 200, body: 'from-network' }) });

    it('writes a cache-miss response back under the hash-suffixed key', async () => {
        const sw = boot({ config: { isPassive: false }, assets: [managed], fetchHandler: async () => networkResponse() });

        const { handled, response } = await sw.fetchEvent({ url: `${ORIGIN}/app.js` });
        expect(handled).toBe(true);
        expect(response.body).toBe('from-network');
        expect(sw.caches.snapshot()[ASSET_CACHE]).toContain(`${ORIGIN}/app.js.h1`);

        // The healed entry now serves offline: the second request never touches the network.
        const again = await sw.fetchEvent({ url: `${ORIGIN}/app.js` });
        expect(again.response.body).toBe('from-network');
        expect(sw.fetchLog.length).toBe(1);
    });

    it('does not cache non-ok responses', async () => {
        const sw = boot({
            config: { isPassive: false },
            assets: [managed],
            fetchHandler: async () => ({ ok: false, status: 404, body: 'nope', clone: () => ({}) }),
        });

        const { response } = await sw.fetchEvent({ url: `${ORIGIN}/app.js` });
        expect(response.status).toBe(404); // passed through to the page untouched
        expect(sw.caches.snapshot()[ASSET_CACHE] || []).toHaveLength(0);
    });

    // A cross-origin externalAssets host without CORS headers rejects the worker's cors-mode
    // request; the page's own no-cors request (a script/img tag) succeeds with an opaque
    // response. That opaque response must be cached - it is the asset's only offline story.
    it('lazily caches the opaque response of a cross-origin asset', async () => {
        const CDN = 'https://cdn.example.com/lib.js';
        const sw = boot({
            config: { isPassive: true },
            assets: [],
            fetchHandler: (url, req) => {
                if (req && req.mode === 'no-cors') return { ok: false, status: 0, type: 'opaque', body: 'opaque-bytes', clone: () => ({ type: 'opaque', body: 'opaque-bytes' }) };
                throw new TypeError('Failed to fetch');
            },
            configure: c => { c.self.externalAssets = c.array([{ url: CDN }]); },
        });

        const { handled, response } = await sw.fetchEvent({ url: CDN, mode: 'no-cors' });
        expect(handled).toBe(true);
        expect(response.body).toBe('opaque-bytes');
        expect(sw.caches.snapshot()[ASSET_CACHE]).toContain(CDN);
    });
});

// A server rendering a newer deployment's markup points each file at its new content hash
// (BitAssetVersion's `?v=sha256-<base64url>`, asp-append-version's bare base64url) while the
// worker still holds the previous version. Serving the cached copy for such a request runs the
// new markup on the old files (issue #15896), so the worker compares the `v` with the hash of the
// copy it holds and leaves another version to the network.
describe('a request naming another version of a cached asset', () => {
    const sha256 = text => createHash('sha256').update(text).digest('base64');
    const base64Url = b64 => b64.replace(/\+/g, '-').replace(/\//g, '_').replace(/=+$/, '');
    const OLD = sha256('old app.js');   // carries both '+' and '/', so both alphabets are exercised
    const NEW = sha256('new app.js');
    const asset = { url: 'app.js', hash: `sha256-${OLD}` };
    const CACHE_KEY = `${ORIGIN}/app.js.sha256-${OLD}`;

    async function bootCached({ config = {}, fetchHandler, assets = [asset], cacheKey = CACHE_KEY } = {}) {
        const sw = boot({
            config,
            assets,
            fetchHandler: fetchHandler || (async () => new FakeResponse('network bytes', { status: 200 })),
        });
        await (await openAssetCache(sw)).put(cacheKey, new FakeResponse('cached bytes', { status: 200 }));
        return sw;
    }

    for (const isPassive of [false, true]) {
        const mode = isPassive ? 'passive' : 'active';

        it(`goes to the network with the page's own request for BitAssetVersion's v of another version (${mode})`, async () => {
            const sw = await bootCached({ config: { isPassive } });
            const url = `${ORIGIN}/app.js?v=sha256-${base64Url(NEW)}`;

            const { handled, response } = await sw.fetchEvent({ url });
            expect(handled).toBe(true);
            expect(decodeBody(response)).toBe('network bytes');
            expect(sw.fetchLog).toEqual([url]);
            // Never written under this version's key, nor anywhere else.
            expect(sw.caches.snapshot()[ASSET_CACHE]).toEqual([CACHE_KEY]);
        });

        it(`serves the cache for BitAssetVersion's v of the cached version (${mode})`, async () => {
            const sw = await bootCached({ config: { isPassive } });

            const { response } = await sw.fetchEvent({ url: `${ORIGIN}/app.js?v=sha256-${base64Url(OLD)}` });
            expect(decodeBody(response)).toBe('cached bytes');
            expect(sw.fetchLog.length).toBe(0);
        });
    }

    it("compares asp-append-version's bare base64url SHA-256", async () => {
        const sw = await bootCached();

        const same = await sw.fetchEvent({ url: `${ORIGIN}/app.js?v=${base64Url(OLD)}` });
        expect(decodeBody(same.response)).toBe('cached bytes');
        expect(sw.fetchLog.length).toBe(0);

        const other = await sw.fetchEvent({ url: `${ORIGIN}/app.js?v=${base64Url(NEW)}` });
        expect(decodeBody(other.response)).toBe('network bytes');
        expect(sw.fetchLog.length).toBe(1);
    });

    it('reads the base64 alphabet, padding and a + decoded to a space as the same digest', async () => {
        const sw = await bootCached();

        // Unescaped standard base64: URLSearchParams decodes its '+' to a space.
        const { response } = await sw.fetchEvent({ url: `${ORIGIN}/app.js?v=sha256-${OLD}` });
        expect(decodeBody(response)).toBe('cached bytes');
        const escaped = await sw.fetchEvent({ url: `${ORIGIN}/app.js?v=sha256-${encodeURIComponent(OLD)}` });
        expect(decodeBody(escaped.response)).toBe('cached bytes');
        expect(sw.fetchLog.length).toBe(0);
    });

    it("serves the cache for the worker's own versioned request shape", async () => {
        const sw = await bootCached();
        const versioned = sw.fn('createNewAssetRequest')({ reqUrl: `${ORIGIN}/app.js`, hash: asset.hash });

        const { response } = await sw.fetchEvent({ url: versioned.url });
        expect(decodeBody(response)).toBe('cached bytes');
        expect(sw.fetchLog.length).toBe(0);
    });

    // dotnet.js imports dotnet.native.js and dotnet.runtime.js with the query of the URL it was
    // loaded from: when the worker answered it, that is the worker's own `?v=` of dotnet.js, and
    // the import's referrer is that dotnet.js URL.
    const DOTNET = { url: '_framework/dotnet.js', hash: `sha256-${sha256('dotnet.js')}` };
    const RUNTIME = { url: '_framework/dotnet.runtime.er77secmon.js', hash: `sha256-${OLD}` };
    const RUNTIME_KEY = `${ORIGIN}/${RUNTIME.url}.${RUNTIME.hash}`;
    const fromLoader = (module, query, loader = DOTNET) => ({ url: `${ORIGIN}/${module.url}${query}`, referrer: `${ORIGIN}/${loader.url}${query}` });

    it("serves the cache for a JS module dotnet.js imports with its own v, and still not for another version", async () => {
        const sw = await bootCached({ assets: [DOTNET, RUNTIME], cacheKey: RUNTIME_KEY });
        const dotnetQuery = new URL(sw.fn('createNewAssetRequest')({ reqUrl: `${ORIGIN}/${DOTNET.url}`, hash: DOTNET.hash }).url).search;

        for (const query of [dotnetQuery, `?v=sha256-${sha256('dotnet.js')}`]) {
            const { response } = await sw.fetchEvent(fromLoader(RUNTIME, query));
            expect(decodeBody(response)).toBe('cached bytes');
        }
        expect(sw.fetchLog.length).toBe(0);

        const other = await sw.fetchEvent(fromLoader(RUNTIME, `?v=sha256-${base64Url(NEW)}`));
        expect(decodeBody(other.response)).toBe('network bytes');
        expect(sw.fetchLog.length).toBe(1);
    });

    // Server markup can write the same `v` for a newer deployment's file whose bytes are those of
    // the dotnet.js the worker holds: without dotnet.js as the referrer, nothing says dotnet.js
    // passed the query on, so the request keeps naming a version.
    it("goes to the network for dotnet.js's v when dotnet.js did not pass it on", async () => {
        const sw = await bootCached({ assets: [DOTNET, RUNTIME], cacheKey: RUNTIME_KEY });
        const query = `?v=sha256-${base64Url(sha256('dotnet.js'))}`;
        const requests = [
            { url: `${ORIGIN}/${RUNTIME.url}${query}` },                                          // no referrer
            { url: `${ORIGIN}/${RUNTIME.url}${query}`, referrer: `${ORIGIN}/index.html` },         // the page
            { url: `${ORIGIN}/${RUNTIME.url}${query}`, referrer: `${ORIGIN}/${DOTNET.url}` },       // dotnet.js without that query
            { url: `${ORIGIN}/${RUNTIME.url}${query}`, referrer: `${ORIGIN}/app.js${query}` },      // another module
        ];

        for (const request of requests) {
            const { response } = await sw.fetchEvent(request);
            expect(decodeBody(response)).toBe('network bytes');
        }
        expect(sw.fetchLog.length).toBe(requests.length);
    });

    // The request names no version of the module, so a response fetched for it is not written under
    // the version the cache key names: during a deployment overlap it can be another version's bytes.
    it("does not cache the answer to a request with dotnet.js's v that missed the cache (active)", async () => {
        const sw = boot({ assets: [DOTNET, RUNTIME], fetchHandler: async () => new FakeResponse('newer bytes', { status: 200 }) });

        const { response } = await sw.fetchEvent(fromLoader(RUNTIME, `?v=sha256-${base64Url(sha256('dotnet.js'))}`));
        expect(decodeBody(response)).toBe('newer bytes');
        expect(sw.fetchLog.length).toBe(1);
        expect(sw.caches.snapshot()[ASSET_CACHE] || []).not.toContain(RUNTIME_KEY);
    });

    // A new deployment can give a file the content, and so the hash, of another asset: that `v`
    // names a new version of the file all the same. Only dotnet.js passes its query on.
    it("goes to the network for a v that is the hash of an asset other than dotnet.js", async () => {
        const favicon = { url: 'favicon.png', hash: `sha256-${OLD}` };
        const icon = { url: 'icon-192.png', hash: `sha256-${sha256('icon-192.png')}` };
        const sw = await bootCached({ assets: [favicon, icon], cacheKey: `${ORIGIN}/${favicon.url}.${favicon.hash}` });

        const { response } = await sw.fetchEvent({ url: `${ORIGIN}/${favicon.url}?v=sha256-${base64Url(sha256('icon-192.png'))}` });
        expect(decodeBody(response)).toBe('network bytes');
        expect(sw.fetchLog.length).toBe(1);
    });

    it("goes to the network for an asset other than a JS module whose v is dotnet.js's hash", async () => {
        const favicon = { url: 'favicon.png', hash: `sha256-${OLD}` };
        const sw = await bootCached({ assets: [DOTNET, favicon], cacheKey: `${ORIGIN}/${favicon.url}.${favicon.hash}` });

        const { response } = await sw.fetchEvent(fromLoader(favicon, `?v=sha256-${base64Url(sha256('dotnet.js'))}`));
        expect(decodeBody(response)).toBe('network bytes');
        expect(sw.fetchLog.length).toBe(1);
    });

    it("goes to the network for a JS module whose v is the hash of dotnet.runtime.js", async () => {
        const runtime = { url: '_framework/dotnet.runtime.js', hash: `sha256-${sha256('dotnet.runtime.js')}` };
        const native = { url: '_framework/dotnet.native.js', hash: `sha256-${OLD}` };
        const sw = await bootCached({ assets: [runtime, native], cacheKey: `${ORIGIN}/${native.url}.${native.hash}` });

        const { response } = await sw.fetchEvent(fromLoader(native, `?v=sha256-${base64Url(sha256('dotnet.runtime.js'))}`, runtime));
        expect(decodeBody(response)).toBe('network bytes');
        expect(sw.fetchLog.length).toBe(1);
    });

    it("serves the cache for a JS module a fingerprinted dotnet.js imports with its v", async () => {
        const dotnet = { url: '_framework/dotnet.k3x9q2mzpl.js', hash: `sha256-${sha256('dotnet.js')}` };
        const native = { url: '_framework/dotnet.native.8f2bd1c7xq.js', hash: `sha256-${OLD}` };
        const sw = await bootCached({ assets: [dotnet, native], cacheKey: `${ORIGIN}/${native.url}.${native.hash}` });

        const { response } = await sw.fetchEvent(fromLoader(native, `?v=sha256-${base64Url(sha256('dotnet.js'))}`, dotnet));
        expect(decodeBody(response)).toBe('cached bytes');
        expect(sw.fetchLog.length).toBe(0);
    });

    it('serves the cached version when the network fails', async () => {
        const sw = await bootCached({ fetchHandler: NETWORK_DOWN });

        const { handled, response } = await sw.fetchEvent({ url: `${ORIGIN}/app.js?v=sha256-${base64Url(NEW)}` });
        expect(handled).toBe(true);
        expect(decodeBody(response)).toBe('cached bytes');
    });

    for (const status of [502, 503, 504, 522, 530]) {
        it(`serves the cached version when a gateway answers ${status}`, async () => {
            const sw = await bootCached({ fetchHandler: async () => new FakeResponse('gateway error', { status }) });

            const { handled, response } = await sw.fetchEvent({ url: `${ORIGIN}/app.js?v=sha256-${base64Url(NEW)}` });
            expect(handled).toBe(true);
            expect(decodeBody(response)).toBe('cached bytes');
        });
    }

    it("answers the gateway's error page when a gateway answers 503 and nothing is cached", async () => {
        const sw = boot({ assets: [asset], fetchHandler: async () => new FakeResponse('gateway error', { status: 503 }) });

        const { handled, response } = await sw.fetchEvent({ url: `${ORIGIN}/app.js?v=sha256-${base64Url(NEW)}` });
        expect(handled).toBe(true);
        expect(response.status).toBe(503);
        expect(decodeBody(response)).toBe('gateway error');
    });

    it("passes the app's own error status through, which is not a gateway's", async () => {
        const sw = await bootCached({ fetchHandler: async () => new FakeResponse('not found', { status: 404 }) });

        const { response } = await sw.fetchEvent({ url: `${ORIGIN}/app.js?v=sha256-${base64Url(NEW)}` });
        expect(response.status).toBe(404);
    });

    it('answers a network error, never a rejection, when the network fails and nothing is cached', async () => {
        const sw = boot({ assets: [asset], fetchHandler: NETWORK_DOWN });

        const { handled, response } = await sw.fetchEvent({ url: `${ORIGIN}/app.js?v=sha256-${base64Url(NEW)}` });
        expect(handled).toBe(true);
        expect(response.type).toBe('error');
    });

    it("keeps the cache for a v that is not a digest (an app's own buster)", async () => {
        const sw = await bootCached();

        for (const v of ['2', 'abc123', 'sha256-short']) {
            const { response } = await sw.fetchEvent({ url: `${ORIGIN}/app.js?v=${v}` });
            expect(decodeBody(response)).toBe('cached bytes');
        }
        expect(sw.fetchLog.length).toBe(0);
    });

    it("keeps the cache, without backtracking, for a long run of '=' that does not end the v", async () => {
        const sw = await bootCached();

        const { response } = await sw.fetchEvent({ url: `${ORIGIN}/app.js?v=sha256-${'='.repeat(200_000)}a` });
        expect(decodeBody(response)).toBe('cached bytes');
        expect(sw.fetchLog.length).toBe(0);
    });

    it('keeps the cache for a digest of another algorithm, which cannot be compared', async () => {
        const sha384 = createHash('sha384').update('new app.js').digest('base64');
        const sw = await bootCached();

        const { response } = await sw.fetchEvent({ url: `${ORIGIN}/app.js?v=sha384-${base64Url(sha384)}` });
        expect(decodeBody(response)).toBe('cached bytes');
        expect(sw.fetchLog.length).toBe(0);
    });

    it('keeps the cache for an asset without an SRI hash, which has nothing to compare', async () => {
        const sw = await bootCached({ assets: [{ url: 'app.js', hash: 'h1' }], cacheKey: `${ORIGIN}/app.js.h1` });

        const { response } = await sw.fetchEvent({ url: `${ORIGIN}/app.js?v=sha256-${base64Url(NEW)}` });
        expect(decodeBody(response)).toBe('cached bytes');
        expect(sw.fetchLog.length).toBe(0);
    });
});
