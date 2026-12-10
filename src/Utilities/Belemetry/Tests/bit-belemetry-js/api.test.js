import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { log, mockFetch, span } from './helpers.js';


let api;

async function load() {
    vi.resetModules();
    api = await import('../../Bit.Belemetry/Scripts/bit-belemetry.ts');
    return api;
}

const relayConfig = (overrides = {}) => ({
    service: { name: 'shop', version: '1.0.0' },
    sdkVersion: '10.6.2',
    transport: 'relay',
    performance: { webVitals: false, documentLoad: false },
    dependencies: { fetch: false, xhr: false },
    ...overrides,
});

function fakeDotNet(drain = null) {
    const calls = [];
    return {
        calls,
        invokeMethodAsync: vi.fn(async (id, arg) => {
            calls.push([id, JSON.parse(JSON.stringify(arg))]);
        }),
        invokeMethod: vi.fn(id => {
            calls.push([id]);
            return drain;
        }),
    };
}

beforeEach(() => {
    localStorage.clear();
    sessionStorage.clear();
    document.head.innerHTML = '';
    history.replaceState(null, '', '/');
});

afterEach(() => {
    if (api) api._reset();
    api = null;
    vi.unstubAllGlobals();
});

describe('auto-start', () => {
    it('starts from the config element on module evaluation', async () => {
        document.head.innerHTML = '<script type="application/json" id="bit-belemetry-config">'
            + JSON.stringify(relayConfig({ consent: { default: 4095 } })) + '</script>';
        await load();
        expect(api._getState()).not.toBeNull();
        expect(api.getConsent()).toBe(4095);
        expect(window.BitBelemetry.start).toBe(api.start);
        // The initial page view is already queued.
        expect(api._getState().pipeline.size).toBe(1);
    });

    it('ignores an invalid config element', async () => {
        document.head.innerHTML = '<script type="application/json" id="bit-belemetry-config">{not json</script>';
        await load();
        expect(api._getState()).toBeNull();
    });

    it('does not start without the element', async () => {
        await load();
        expect(api._getState()).toBeNull();
        expect(api.getContext()).toEqual({ consent: 0, decided: false, sessionId: null, pseudoId: null, userId: null });
    });
});

describe('public API', () => {
    it('holds records until consent and relays the granted ones with the record model', async () => {
        await load();
        api.start(relayConfig());
        const dotnet = fakeDotNet();
        api.attachDotNet(dotnet, { relay: true });
        api.trackEvent('checkout', { items: 2, bad: { nested: true } });
        api.trackException('TypeError', 'mail a@b.io', 'at x');
        await api.flush();
        expect(dotnet.calls.filter(c => c[0] === 'Belemetry.Relay')).toHaveLength(0);

        api.setConsent(1 /* Errors */);
        await api.flush();
        const relays = dotnet.calls.filter(c => c[0] === 'Belemetry.Relay').map(c => c[1]);
        expect(relays).toHaveLength(1);
        const batch = relays[0];
        expect(batch.resource).toMatchObject({ 'service.name': 'shop', 'telemetry.sdk.name': 'bit-belemetry', 'telemetry.sdk.language': 'webjs', 'telemetry.sdk.version': '10.6.2' });
        expect(batch.spans).toEqual([]);
        expect(batch.logs).toHaveLength(1);
        const record = batch.logs[0];
        expect(Object.keys(record).sort()).toEqual(['attributes', 'body', 'eventName', 'feature', 'scope', 'severityNumber', 'severityText', 'spanId', 'time', 'traceId']);
        expect(record).toMatchObject({ eventName: 'exception', feature: 1, severityNumber: 17, body: 'mail [email]' });
        expect(record.attributes['session.id']).toMatch(/^[0-9a-f]{32}$/);
        expect(record.attributes['enduser.pseudo.id']).toBeUndefined();
    });

    it('relays in parts of at most maxRelayBytes, as a Blazor Server circuit needs, and drops a record too large alone', async () => {
        // A circuit's connection closes on a message over 32 KB: 25 JS errors with their stacks used to make one.
        await load();
        api.start(relayConfig({ consent: { default: 4095 } }));
        const dotnet = fakeDotNet();
        api.attachDotNet(dotnet, { relay: true, maxRelayBytes: 4096 });
        for (let i = 0; i < 25; i++) api.trackEvent('checkout.failed', { detail: 'x'.repeat(600), i });
        api.trackEvent('huge', { detail: 'y'.repeat(8000) });
        await api.flush();

        const relays = dotnet.calls.filter(c => c[0] === 'Belemetry.Relay').map(c => c[1]);
        expect(relays.length).toBeGreaterThan(1);
        for (const part of relays) {
            expect(new TextEncoder().encode(JSON.stringify(part)).length).toBeLessThanOrEqual(4096);
            expect(part.resource['service.name']).toBe('shop');
        }
        const events = relays.flatMap(part => part.logs).filter(log => log.eventName === 'checkout.failed');
        expect(events.map(log => log.attributes.i)).toEqual(Array.from({ length: 25 }, (_, i) => i));
        expect(relays.flatMap(part => part.logs).some(log => log.eventName === 'huge')).toBe(false);
        expect(api.getStats().dropped.size_limit).toBe(1);
    });

    it('relays a batch whole without maxRelayBytes', async () => {
        await load();
        api.start(relayConfig({ consent: { default: 4095 } }));
        const dotnet = fakeDotNet();
        api.attachDotNet(dotnet, { relay: true });
        for (let i = 0; i < 25; i++) api.trackEvent('checkout.failed', { detail: 'x'.repeat(600), i });
        await api.flush();

        const relays = dotnet.calls.filter(c => c[0] === 'Belemetry.Relay').map(c => c[1]);
        expect(relays.filter(part => part.logs.some(log => log.eventName === 'checkout.failed')), 'the events go in one call').toHaveLength(1);
    });

    it('stops calling a detached bridge, but keeps one attached since', async () => {
        // A disposed .NET bridge (a WebAssembly or Hybrid scope, an Auto app's circuit) whose page lives on.
        await load();
        api.start(relayConfig({ consent: { default: 4095 } }));
        const circuit = fakeDotNet();
        const first = api.attachDotNet(circuit, { relay: true });
        expect(first).toBeGreaterThan(0);
        await api.flush();

        api.detachDotNet(first);
        const before = circuit.calls.length;
        api.trackEvent('held');
        await api.flush();
        expect(circuit.calls.slice(before), 'a released object is never called').toEqual([]);

        const wasm = fakeDotNet();
        const second = api.attachDotNet(wasm, { relay: true });
        expect(second).not.toBe(first);
        await api.flush();
        expect(wasm.calls.filter(c => c[0] === 'Belemetry.Relay').flatMap(c => c[1].logs).map(log => log.eventName), 'the records waited in the queue').toContain('held');

        api.detachDotNet(first); // The earlier bridge's late detach.
        api.trackEvent('later');
        await api.flush();
        expect(wasm.calls.filter(c => c[0] === 'Belemetry.Relay').flatMap(c => c[1].logs).map(log => log.eventName)).toContain('later');
        expect(api.attachDotNet(null)).toBe(0);
    });

    it('sends a batch that fits whole, and nothing when the resource alone fills maxRelayBytes', async () => {
        vi.resetModules();
        const { splitRelayBatch, utf8Length } = await import('../../Bit.Belemetry/Scripts/exporters/relay.ts');
        const { statsSnapshot } = await import('../../Bit.Belemetry/Scripts/stats.ts');
        const record = i => ({ name: 'e', body: 'x'.repeat(100), i });

        const small = { resource: { 'service.name': 'shop' }, spans: [], logs: [record(0), record(1)] };
        const whole = splitRelayBatch(small, 1, 4096);
        expect(whole).toEqual([{ ...small, sessionRatio: 1 }]);

        // A resource over the limit: every record is dropped, and no part goes - one would close the circuit.
        const large = { resource: { 'service.name': 'shop', big: 'r'.repeat(5000) }, spans: [], logs: [record(0), record(1), record(2)] };
        expect(splitRelayBatch(large, 1, 4096)).toEqual([]);
        expect(statsSnapshot().dropped.size_limit).toBe(3);

        // Two records that each fit exactly, alone: one part each, both kept - no comma counted before the first of an array.
        const exact = { resource: { 'service.name': 'shop' }, spans: [], logs: [record(0), record(1)] };
        const exactLimit = utf8Length(JSON.stringify({ ...exact, logs: [record(0)], sessionRatio: 1 }));
        const exactParts = splitRelayBatch(exact, 1, exactLimit);
        expect(exactParts).toEqual([{ ...exact, logs: [record(0)], sessionRatio: 1 }, { ...exact, logs: [record(1)], sessionRatio: 1 }]);
        for (const part of exactParts) expect(utf8Length(JSON.stringify(part))).toBeLessThanOrEqual(exactLimit);
        expect(statsSnapshot().dropped.size_limit).toBe(3);

        // Two records in one part count the comma between them.
        const pairLimit = utf8Length(JSON.stringify({ ...exact, sessionRatio: 1 }));
        expect(splitRelayBatch({ ...exact, spans: [{ s: 1 }] }, 1, pairLimit + 1).every(part => utf8Length(JSON.stringify(part)) <= pairLimit + 1)).toBe(true);

        // The UTF-8 length, without encoding: 1, 2, 3 and 4 (a surrogate pair) bytes a character.
        for (const text of ['a', 'é', '€', '😀', 'aé€😀', '']) expect(utf8Length(text)).toBe(new TextEncoder().encode(text).length);
    });

    it('syncs the context with .NET and keeps user ids only with UserTracking', async () => {
        await load();
        api.start(relayConfig());
        const dotnet = fakeDotNet();
        api.attachDotNet(dotnet, { relay: true });
        const contexts = () => dotnet.calls.filter(c => c[0] === 'Belemetry.ContextChanged').map(c => c[1]);
        expect(contexts()).toHaveLength(1);
        expect(contexts()[0]).toMatchObject({ consent: 0, decided: false, pseudoId: null, userId: null });

        api.setUser('alice');
        expect(api.getContext().userId).toBeNull();

        api.setConsent(4095);
        api.setUser('alice');
        const context = api.getContext();
        expect(context).toMatchObject({ consent: 4095, decided: true, userId: 'alice' });
        expect(context.pseudoId).toMatch(/^[0-9a-f]{32}$/);
        expect(contexts().at(-1)).toEqual(context);
        expect(api.isConsentDecided()).toBe(true);

        api.trackEvent('e');
        await api.flush();
        const relayed = dotnet.calls.filter(c => c[0] === 'Belemetry.Relay').flatMap(c => c[1].logs);
        const event = relayed.find(l => l.eventName === 'e');
        expect(event.attributes).toMatchObject({ 'user.id': 'alice', 'enduser.pseudo.id': context.pseudoId, 'session.id': context.sessionId });

        api.setConsent(1);
        expect(api.getContext()).toMatchObject({ pseudoId: null, userId: null });
        expect(localStorage.getItem('bit-belemetry-pseudo-id')).toBeNull();
    });

    it('does not add an id the configuration blocks', async () => {
        await load();
        api.start(relayConfig({ consent: { default: 4095 }, privacy: { blockedAttributes: ['user.id', 'session.id'] } }));
        const dotnet = fakeDotNet();
        api.attachDotNet(dotnet, { relay: true });
        api.setUser('alice');
        api.trackEvent('e');
        await api.flush();
        const event = dotnet.calls.filter(c => c[0] === 'Belemetry.Relay').flatMap(c => c[1].logs).find(l => l.eventName === 'e');
        expect(event.attributes['enduser.pseudo.id']).toMatch(/^[0-9a-f]{32}$/);
        expect(event.attributes['user.id']).toBeUndefined();
        expect(event.attributes['session.id']).toBeUndefined();
        expect(api.getContext().userId).toBe('alice'); // still the context .NET is kept in step with
    });

    it('takes the ids of a record from consent, never from its attributes', async () => {
        await load();
        api.start(relayConfig({ consent: { default: 4095 & ~64 } }));
        const dotnet = fakeDotNet();
        api.attachDotNet(dotnet, { relay: true });
        api.trackEvent('e', { 'user.id': 'jane@example.com', 'enduser.pseudo.id': 'p', 'app.kind': 'k' });
        await api.flush();
        const event = dotnet.calls.filter(c => c[0] === 'Belemetry.Relay').flatMap(c => c[1].logs).find(l => l.eventName === 'e');
        expect(event.attributes['app.kind']).toBe('k');
        expect(event.attributes['user.id']).toBeUndefined();
        expect(event.attributes['enduser.pseudo.id']).toBeUndefined();
    });

    it('purges queued records of revoked features', async () => {
        await load();
        api.start(relayConfig({ consent: { default: 0 } }));
        api.setConsent(4095);
        api.trackEvent('a');
        api.trackException('E', 'm');
        expect(api._getState().pipeline.size).toBe(3); // with the initial page view
        api.setConsent(1);
        expect(api._getState().pipeline.size).toBe(1);
    });

    it('exports directly over OTLP and drains .NET on unload', async () => {
        const fetch = mockFetch(200);
        vi.stubGlobal('fetch', fetch);
        await load();
        api.start({
            ...relayConfig({ transport: 'direct' }),
            consent: { default: 4095 },
            exporters: [{ type: 'otlp', endpoint: 'https://collector.test', protocol: 'http/json' }],
        });
        const body = btoa('{"resourceMetrics":[]}');
        const dotnet = fakeDotNet([{ exporter: 'otlp', url: 'https://collector.test/v1/metrics', contentType: 'application/json', contentEncoding: null, headers: {}, body }]);
        api.attachDotNet(dotnet, { relay: false, unloadDrain: true });
        // Attaching flushed the queued initial page view.
        expect(fetch.calls).toHaveLength(1);
        api.trackEvent('bye');
        window.dispatchEvent(new Event('pagehide'));
        // Everything was started synchronously inside the pagehide handler.
        const calls = fetch.calls.slice(1);
        expect(calls.map(c => c.url)).toEqual(['https://collector.test/v1/logs', 'https://collector.test/v1/metrics']);
        expect(calls.every(c => c.init.keepalive)).toBe(true);
        expect(dotnet.invokeMethod).toHaveBeenCalledWith('Belemetry.DrainForUnload');
        const logs = JSON.parse(new TextDecoder().decode(calls[0].init.body)).resourceLogs[0].scopeLogs.flatMap(s => s.logRecords);
        expect(logs.map(l => l.eventName)).toEqual(['bye']);
        expect(new TextDecoder().decode(calls[1].init.body)).toBe('{"resourceMetrics":[]}');
    });

    it('sends the session sampling ratio to Azure Monitor as every item\'s sampleRate', async () => {
        const fetch = mockFetch(200);
        vi.stubGlobal('fetch', fetch);
        // A session the ratio keeps: the first 32 bits of its id are 0.
        const now = Date.now();
        sessionStorage.setItem('bit-belemetry-session', JSON.stringify({ id: '00000000' + 'a'.repeat(24), start: now, last: now }));
        await load();
        api.start({
            ...relayConfig({ transport: 'direct' }),
            consent: { default: 4095 },
            sampling: { sessionRatio: 0.25 },
            exporters: [{ type: 'azureMonitor', connectionString: 'InstrumentationKey=ikey-1;IngestionEndpoint=https://dc.test' }],
        });
        api.trackEvent('checkout');
        await api.flush();
        await api._getState().transport.idle();
        const items = fetch.calls.flatMap(c => JSON.parse(new TextDecoder().decode(c.init.body)));
        expect(items.map(e => e.name)).toEqual(['Microsoft.ApplicationInsights.PageView', 'Microsoft.ApplicationInsights.Event']);
        expect(items.map(e => e.sampleRate)).toEqual([25, 25]);
    });

    it('does not add belemetry.sampling.ratio to OTLP records when privacy blocks that key', async () => {
        const fetch = mockFetch(200);
        vi.stubGlobal('fetch', fetch);
        const now = Date.now();
        sessionStorage.setItem('bit-belemetry-session', JSON.stringify({ id: '00000000' + 'a'.repeat(24), start: now, last: now }));
        await load();
        const config = relayConfig({ transport: 'direct' });
        api.start({
            ...config,
            consent: { default: 4095 },
            sampling: { sessionRatio: 0.25 },
            privacy: { ...config.privacy, blockedAttributes: ['belemetry.sampling.ratio'] },
            exporters: [{ type: 'otlp', endpoint: 'https://otlp.test', protocol: 'http/json' }],
        });
        api.trackEvent('checkout');
        await api.flush();
        await api._getState().transport.idle();
        const bodies = fetch.calls.map(c => new TextDecoder().decode(c.init.body));
        expect(bodies.length).toBeGreaterThan(0);
        expect(bodies.some(b => b.includes('checkout'))).toBe(true);
        expect(bodies.some(b => b.includes('belemetry.sampling.ratio'))).toBe(false);
    });

    it('reads a session ratio given as a string as the number it samples by, for the sampleRate too', async () => {
        const fetch = mockFetch(200);
        vi.stubGlobal('fetch', fetch);
        const now = Date.now();
        sessionStorage.setItem('bit-belemetry-session', JSON.stringify({ id: '00000000' + 'a'.repeat(24), start: now, last: now }));
        await load();
        api.start({
            ...relayConfig({ transport: 'direct' }),
            consent: { default: 4095 },
            sampling: { sessionRatio: '0.25' },
            exporters: [{ type: 'azureMonitor', connectionString: 'InstrumentationKey=ikey-1;IngestionEndpoint=https://dc.test' }],
        });
        expect(api._getState().config.sampling.sessionRatio).toBe(0.25);
        api.trackEvent('checkout');
        await api.flush();
        await api._getState().transport.idle();
        const items = fetch.calls.flatMap(c => JSON.parse(new TextDecoder().decode(c.init.body)));
        expect(items.map(e => e.sampleRate)).toEqual([25, 25]);
    });

    it('relays the ratio it sampled its session at, which a repeated start (Auto) does not change', async () => {
        const now = Date.now();
        sessionStorage.setItem('bit-belemetry-session', JSON.stringify({ id: '00000000' + 'a'.repeat(24), start: now, last: now }));
        await load();
        api.start({ ...relayConfig(), consent: { default: 4095 }, sampling: { sessionRatio: 0.1 } });
        // The WebAssembly side of an Auto app starting the script the server started, with its own ratio.
        api.start({ ...relayConfig(), consent: { default: 4095 }, sampling: { sessionRatio: 1 } });
        const dotnet = fakeDotNet();
        api.attachDotNet(dotnet, { relay: true });
        api.trackEvent('checkout');
        await api.flush();
        const relays = dotnet.calls.filter(c => c[0] === 'Belemetry.Relay').map(c => c[1]);
        expect(relays.length).toBeGreaterThan(0);
        expect(relays.map(r => r.sessionRatio)).toEqual(relays.map(() => 0.1));
    });

    describe('record sampling', () => {
        const azure = { type: 'azureMonitor', connectionString: 'InstrumentationKey=ikey-1;IngestionEndpoint=https://dc.test' };

        // A session whose id starts with `prefix`: its first 32 bits, as a fraction of 2^32, decide it.
        function session(prefix) {
            const now = Date.now();
            sessionStorage.setItem('bit-belemetry-session', JSON.stringify({ id: prefix + 'a'.repeat(24), start: now, last: now }));
        }

        async function sent(fetch) {
            await api.flush();
            await api._getState().transport.idle();
            const items = fetch.calls.flatMap(c => JSON.parse(new TextDecoder().decode(c.init.body)));
            fetch.calls.length = 0;
            return items;
        }

        it('keeps every error and samples the rest, each item counted at the ratio it was kept at', async () => {
            const fetch = mockFetch(200);
            vi.stubGlobal('fetch', fetch);
            // 0: kept by the session ratio and the record ratio alike.
            session('00000000');
            await load();
            api.start({ ...relayConfig({ transport: 'direct' }), consent: { default: 4095 }, sampling: { sessionRatio: 0.5, recordRatio: 0.25 }, exporters: [azure] });
            api.trackEvent('checkout');
            api.trackException('TypeError', 'boom');
            const items = await sent(fetch);
            expect(items.map(e => e.name)).toEqual(['Microsoft.ApplicationInsights.PageView', 'Microsoft.ApplicationInsights.Event', 'Microsoft.ApplicationInsights.Exception']);
            // Decided on the session id at both ratios, which nest: kept at the smaller. The error is kept whole, in a session kept at 0.5.
            expect(items.map(e => e.sampleRate)).toEqual([25, 25, 50]);
        });

        it('drops the records of a kept session the record ratio does not keep, but not its errors', async () => {
            const fetch = mockFetch(200);
            vi.stubGlobal('fetch', fetch);
            // 0.375: inside the session ratio (0.5), outside the record ratio (0.25).
            session('60000000');
            await load();
            api.start({ ...relayConfig({ transport: 'direct' }), consent: { default: 4095 }, sampling: { sessionRatio: 0.5, recordRatio: 0.25 }, exporters: [azure] });
            api.trackEvent('checkout');
            api.trackException('TypeError', 'boom');
            const items = await sent(fetch);
            expect(items.map(e => e.name)).toEqual(['Microsoft.ApplicationInsights.Exception']);
            expect(items[0].sampleRate).toBe(50);
            expect(api.getStats().dropped.sampled_out).toBe(2);
        });

        it('keeps a failed or slow call whatever the ratio, and samples a successful one on its trace id', async () => {
            const fetch = mockFetch(200);
            vi.stubGlobal('fetch', fetch);
            session('00000000');
            await load();
            api.start({ ...relayConfig({ transport: 'direct' }), consent: { default: 4095 }, sampling: { recordRatio: 0.5 }, exporters: [azure] });
            const pipeline = api._getState().pipeline;
            pipeline.emit(span({ traceId: '40000000000000000000000000000000', name: 'dropped' }));
            pipeline.emit(span({ traceId: '3fffffffffffffff0000000000000000', name: 'kept' }));
            pipeline.emit(span({ traceId: '40000000000000000000000000000000', name: 'failed', status: { code: 2 } }));
            pipeline.emit(span({ traceId: '40000000000000000000000000000000', name: 'slow', startTime: 0, endTime: 3000 }));
            const items = (await sent(fetch)).filter(e => e.name === 'Microsoft.ApplicationInsights.RemoteDependency');
            expect(items.map(e => [e.data.baseData.name, e.sampleRate])).toEqual([['kept', 50], ['failed', 100], ['slow', 100]]);
        });

        it('lets the app sampler override the decision, with the built-in one to go by', async () => {
            const fetch = mockFetch(200);
            vi.stubGlobal('fetch', fetch);
            session('60000000');
            await load();
            const seen = [];
            api.setSampler((record, ratio) => {
                seen.push([record.eventName, ratio]);
                if (record.eventName === 'checkout') return true;
                if (record.eventName === 'search') return 0.1;
                if (record.eventName === 'browser.page_view') return undefined;
                if (record.eventName === 'exception') return null;
                throw new Error('a broken sampler leaves the built-in decision');
            });
            api.start({ ...relayConfig({ transport: 'direct' }), consent: { default: 4095 }, sampling: { sessionRatio: 0.5, recordRatio: 0.25 }, exporters: [azure] });
            api.trackEvent('checkout');
            api.trackEvent('search');
            api.trackEvent('other');
            api.trackException('TypeError', 'boom');
            const items = await sent(fetch);
            expect(seen).toEqual([['browser.page_view', 0], ['checkout', 0], ['search', 0], ['other', 0], ['exception', 1]]);
            expect(items.map(e => [e.data.baseData.name || e.name, e.sampleRate])).toEqual([
                ['checkout', 50],
                // Its own decision, independent of the session's: 0.5 * 0.1.
                ['search', 5],
                ['Microsoft.ApplicationInsights.Exception', 50],
            ]);
            api.setSampler(null);
            api.trackEvent('checkout');
            expect(await sent(fetch), 'Removed: the built-in decision drops it.').toEqual([]);
        });

        it('leaves the built-in decision to an app sampler that hands back the ratio it was given', async () => {
            const fetch = mockFetch(200);
            vi.stubGlobal('fetch', fetch);
            session('10000000');
            await load();
            api.setSampler((record, ratio) => (record.eventName === 'x' ? true : ratio));
            api.start({ ...relayConfig({ transport: 'direct' }), consent: { default: 4095 }, sampling: { sessionRatio: 0.5, recordRatio: 0.25 }, exporters: [azure] });
            api.trackEvent('checkout');
            const items = await sent(fetch);
            // Decided on the session id at both ratios, which nest: min(0.5, 0.25), not 0.5 * 0.25.
            expect(items.map(e => [e.name, e.sampleRate])).toEqual([
                ['Microsoft.ApplicationInsights.PageView', 25],
                ['Microsoft.ApplicationInsights.Event', 25],
            ]);
            api.setSampler(null);
        });

        it('keeps a poor web vital whose rating privacy blocks', async () => {
            const fetch = mockFetch(200);
            vi.stubGlobal('fetch', fetch);
            // 0.375: outside the record ratio.
            session('60000000');
            await load();
            api.start({
                ...relayConfig({ transport: 'direct' }), consent: { default: 4095 }, sampling: { recordRatio: 0.25 },
                privacy: { blockedAttributes: ['web_vital.rating'] }, exporters: [azure],
            });
            api._getState().pipeline.emit(log({
                eventName: 'browser.web_vital', feature: 8, scope: 'bit.belemetry.web_vitals',
                attributes: { 'web_vital.name': 'LCP', 'web_vital.value': 9000, 'web_vital.rating': 'poor' },
            }));
            const metrics = (await sent(fetch)).filter(e => e.name === 'Microsoft.ApplicationInsights.Metric');
            expect(metrics).toHaveLength(1);
            expect(metrics[0].sampleRate).toBe(100);
            expect(JSON.stringify(metrics[0]), 'Blocked all the same.').not.toContain('poor');
        });

        it('writes each OTLP record\'s own ratio as belemetry.sampling.ratio', async () => {
            const fetch = mockFetch(200);
            vi.stubGlobal('fetch', fetch);
            session('00000000');
            await load();
            api.start({
                ...relayConfig({ transport: 'direct' }), consent: { default: 4095 }, sampling: { recordRatio: 0.25 },
                exporters: [{ type: 'otlp', endpoint: 'https://otlp.test', protocol: 'http/json' }],
            });
            api.trackEvent('checkout');
            api.trackException('TypeError', 'boom');
            await api.flush();
            await api._getState().transport.idle();
            const records = fetch.calls
                .map(c => JSON.parse(new TextDecoder().decode(c.init.body)))
                .flatMap(b => (b.resourceLogs || []).flatMap(r => r.scopeLogs.flatMap(s => s.logRecords)));
            const ratioOf = r => (r.attributes.find(a => a.key === 'belemetry.sampling.ratio') || { value: {} }).value.doubleValue;
            expect(records.map(r => [r.eventName, ratioOf(r)])).toEqual([['browser.page_view', 0.25], ['checkout', 0.25], ['exception', undefined]]);
        });

        it('relays each record\'s ratio with it', async () => {
            session('00000000');
            await load();
            api.start({ ...relayConfig(), consent: { default: 4095 }, sampling: { recordRatio: 0.25 } });
            const dotnet = fakeDotNet();
            api.attachDotNet(dotnet, { relay: true });
            api.trackEvent('checkout');
            api.trackException('TypeError', 'boom');
            await api.flush();
            const logs = dotnet.calls.filter(c => c[0] === 'Belemetry.Relay').flatMap(c => c[1].logs);
            expect(logs.map(l => [l.eventName, l.samplingRatio])).toEqual([['browser.page_view', 0.25], ['checkout', 0.25], ['exception', undefined]]);
        });
    });

    it('sends .NET requests through the transport', async () => {
        const fetch = mockFetch(200);
        vi.stubGlobal('fetch', fetch);
        await load();
        await api.sendRequests([{ exporter: 'azureMonitor', url: 'https://dc.test/v2.1/track', contentType: 'application/json', headers: { a: 'b' }, body: btoa('[]') }]);
        expect(fetch.calls[0].init.headers).toMatchObject({ a: 'b', 'Content-Type': 'application/json' });
    });

    it('gives up a .NET request holding a feature the page no longer grants', async () => {
        const fetch = mockFetch(200);
        vi.stubGlobal('fetch', fetch);
        await load();
        api.start(relayConfig({ consent: { default: 0 } }));
        api.setConsent(4095 & ~api.Features.Logs);
        const request = features => ({ exporter: 'otlp', url: 'https://collector.test/v1/logs', contentType: 'application/json', body: btoa('{}'), features });
        // Built by .NET before it heard of the page's revoke of Logs.
        await api.sendRequests([request(api.Features.Logs | api.Features.Errors), request(api.Features.Errors)]);
        expect(fetch.calls).toHaveLength(1);
        expect(api.getStats().requests.withdrawn).toBe(1);
    });

    it('withdraws a batch whose feature is revoked while it is compressed, and only such a batch', async () => {
        const fetch = mockFetch(200);
        vi.stubGlobal('fetch', fetch);
        await load();
        api.start({
            ...relayConfig({ transport: 'direct' }),
            consent: { default: 0 },
            exporters: [{ type: 'otlp', endpoint: 'https://collector.test', protocol: 'http/json', compression: 'gzip' }],
        });
        api.setConsent(4095);
        expect(api._getState().pipeline.size).toBe(1);
        // The initial page view leaves the queue, and is compressed after the revoke: it is not sent.
        let flushed = api.flush();
        api.setConsent(4095 & ~api.Features.PageViews);
        await flushed;
        await api._getState().transport.idle();
        expect(fetch.calls).toHaveLength(0);

        // A revoke of features the batch does not hold leaves it alone.
        api.trackEvent('a');
        flushed = api.flush();
        api.setConsent(4095 & ~api.Features.PageViews & ~api.Features.Interactions & ~api.Features.Persistence);
        await flushed;
        await api._getState().transport.idle();
        expect(fetch.calls).toHaveLength(1);
    });

    it('reports the grant within the configured features', async () => {
        await load();
        api.start(relayConfig({ features: 1 | 128 }));
        api.setConsent(4095);
        expect(api.getConsent()).toBe(1 | 128);
        expect(api.getContext().consent).toBe(1 | 128);
    });

    it('recognizes a relative exporter endpoint as its own URL', async () => {
        await load();
        api.start({
            ...relayConfig({ transport: 'direct' }),
            exporters: [{ type: 'otlp', endpoint: '/otlp', headers: { 'x-api-key': 'k' } }],
            dependencies: { fetch: false, xhr: false, ignoreUrls: [] },
        });
        const ctx = api._getState().ctx;
        expect(ctx.isExporterUrl(location.origin + '/otlp/v1/traces')).toBe(true);
        expect(ctx.isExporterUrl('/otlp/v1/logs')).toBe(true);
        expect(ctx.isExporterUrl(location.origin + '/api/orders')).toBe(false);
    });

    it('retries the stored requests every retryIntervalMs', async () => {
        vi.useFakeTimers({ toFake: ['setInterval', 'clearInterval'] });
        try {
            const fetch = mockFetch(200);
            vi.stubGlobal('fetch', fetch);
            await load();
            api.start({
                ...relayConfig({ transport: 'direct' }),
                consent: { default: 4095 },
                persistence: { retryIntervalMs: 5000 },
            });
            localStorage.setItem('bit-belemetry-queue', JSON.stringify([
                { id: '1', exporter: 'otlp', url: 'https://collector.test/v1/logs', contentType: 'application/json', body: btoa('{}'), time: Date.now() },
            ]));
            expect(fetch.calls).toHaveLength(0);
            await vi.advanceTimersByTimeAsync(5000);
            expect(fetch.calls.map(c => c.url)).toEqual(['https://collector.test/v1/logs']);
        } finally {
            vi.useRealTimers();
        }
    });

    it('is idempotent and updates consent defaults on a second start', async () => {
        await load();
        api.start(relayConfig());
        const state = api._getState();
        api.start(relayConfig({ consent: { default: 1 } }));
        expect(api._getState()).toBe(state);
        expect(api.getConsent()).toBe(1);
    });

    it('never throws into the page', async () => {
        await load();
        expect(() => api.trackEvent('x')).not.toThrow();
        api.start(relayConfig());
        expect(() => api.trackEvent(null)).not.toThrow();
        expect(() => api.trackPageView(undefined, 'http://[bad')).not.toThrow();
        expect(() => api.attachDotNet({ invokeMethodAsync: () => { throw new Error('x'); } }, { relay: true })).not.toThrow();
        expect(() => api.setConsent(4095)).not.toThrow();
        await expect(api.flush()).resolves.toBeUndefined();
    });
});

describe('a second start', () => {
    it('adds the ignored URLs it brings (a WebAssembly client\'s exporters) to those of the first', async () => {
        await load();
        vi.stubGlobal('fetch', mockFetch(200));
        api.start(relayConfig({ consent: { default: 4095 }, dependencies: { fetch: true, xhr: false } }));
        api.start(relayConfig({ consent: { default: 4095 }, dependencies: { ignoreUrls: ['/_framework/', '^https://wasm-collector\\.test/'] } }));
        expect(api._getState().config.dependencies.ignoreUrls).toEqual(['/_framework/', '/_blazor', '/_content/', '^https://wasm-collector\\.test/']);

        const before = api._getState().pipeline.size;
        await window.fetch('https://wasm-collector.test/v1/logs', { method: 'POST' });
        await window.fetch('https://api.test/items');
        const spans = api._getState().pipeline.queue.slice(before);
        expect(spans.map(s => s.attributes['url.full'])).toEqual(['https://api.test/items']);
    });

    it('adds the routes it brings (configured on the client only) to those of the first, as a new list', async () => {
        await load();
        api.start(relayConfig({ pageViews: { routes: ['/orders/{id:int}', '/'] } }));
        const first = api._getState().config.pageViews.routes;
        api.start(relayConfig({ pageViews: { routes: ['/Orders/{ID:int}', '/wizard/{step:int}', '/wizard/{STEP:int}', 42] } }));

        const routes = api._getState().config.pageViews.routes;
        expect(routes).toEqual(['/orders/{id:int}', '/', '/wizard/{step:int}']);
        expect(routes).not.toBe(first);

        api.start(relayConfig({ pageViews: { routes: ['/'] } }));
        expect(api._getState().config.pageViews.routes).toBe(routes);
    });

    it('joins the routes .NET writes as their segments, so no path in the page reads as a link', async () => {
        await load();
        api.start(relayConfig({ pageViews: { routes: [[], ['orders', '{id:int}']] } }));
        expect(api._getState().config.pageViews.routes).toEqual(['/', '/orders/{id:int}']);

        api.start(relayConfig({ pageViews: { routes: [['Orders', '{ID:int}'], ['wizard', '{step:int}']] } }));
        expect(api._getState().config.pageViews.routes).toEqual(['/', '/orders/{id:int}', '/wizard/{step:int}']);
    });
});

describe('getStats', () => {
    it('says what was dropped and why, and what became of the requests', async () => {
        await load();
        const fetch = mockFetch(200, 400);
        vi.stubGlobal('fetch', fetch);
        api.start({
            service: { name: 'shop' },
            performance: { webVitals: false, documentLoad: false },
            dependencies: { fetch: false, xhr: false },
            consent: { default: 0, pendingLimit: 2 },
            exporters: [{ type: 'otlp', endpoint: 'https://collector.test' }],
        });
        // Held before the decision: the initial page view plus 3 events, in a hold of 2.
        api.trackEvent('a');
        api.trackEvent('b');
        api.trackEvent('c');
        api.addProcessor(record => record.eventName !== 'c');
        // Errors only: the held page view and event are not consented.
        api.setConsent(1);
        api.trackEvent('after');
        for (let i = 0; i < 3; i++) api.trackException('TypeError', 'boom', 'TypeError: boom\n    at loop (app.js:1:2)');
        await api.flush();
        await api._getState().transport.idle();

        // pending_full: the page view and 'a' made room for 'b' and 'c'; not_consented: 'b' and 'c' at the decision,
        // then 'after'; error_limit: the loop's two duplicates.
        expect(api.getStats()).toEqual({
            dropped: { pending_full: 2, not_consented: 3, error_limit: 2 },
            requests: { delivered: 1 },
            queued: 0,
            pending: 0,
        });

        api.trackException('RangeError', 'other');
        await api.flush();
        await api._getState().transport.idle();
        expect(api.getStats().requests).toEqual({ delivered: 1, rejected: 1 });
    });
});

describe('processors and global attributes', () => {
    const relayed = dotnet => dotnet.calls.filter(c => c[0] === 'Belemetry.Relay').flatMap(c => c[1].logs);

    it('runs the processors at export, so one added after the start still sees the initial page view', async () => {
        await load();
        api.start(relayConfig({ consent: { default: 4095 } }));
        const seen = [];
        api.addProcessor(record => {
            seen.push(record.eventName);
            record.attributes['app.processed'] = true;
        });
        const remove = api.addProcessor(record => record.eventName !== 'noise');
        api.addProcessor(() => {
            throw new Error('broken processor');
        });
        api.trackEvent('noise');
        api.trackEvent('checkout');

        const dotnet = fakeDotNet();
        api.attachDotNet(dotnet, { relay: true });
        await api.flush();
        expect(seen).toEqual(['browser.page_view', 'noise', 'checkout']);
        expect(relayed(dotnet).map(l => l.eventName)).toEqual(['browser.page_view', 'checkout']);
        expect(relayed(dotnet).every(l => l.attributes['app.processed'] === true)).toBe(true);

        remove();
        api.trackEvent('noise');
        await api.flush();
        expect(relayed(dotnet).map(l => l.eventName)).toEqual(['browser.page_view', 'checkout', 'noise']);
    });

    const relayedSpans = dotnet => dotnet.calls.filter(c => c[0] === 'Belemetry.Relay').flatMap(c => c[1].spans);

    it('takes the exceptions a processor adds to a span off it without Errors, as in C#', async () => {
        await load();
        api.start(relayConfig({ consent: { default: 4095 & ~1 } }));
        api.addProcessor(record => {
            if (record.events) {
                record.events.push(
                    { name: 'exception', time: 1, attributes: { 'exception.type': 'TypeError' } },
                    { name: 'exception', time: 1, attributes: { 'exception.stacktrace': 'at x' } },
                    { name: 'retry', time: 1, attributes: {} });
            }
        });
        const dotnet = fakeDotNet();
        api.attachDotNet(dotnet, { relay: true });
        api._getState().pipeline.emit(span());
        await api.flush();
        expect(relayedSpans(dotnet).map(s => s.events.map(e => e.name)), 'A stack trace alone is Errors data too.').toEqual([['retry']]);
    });

    it('applies the error limits to the exceptions a processor adds to a span, and marks their batch with Errors', async () => {
        await load();
        api.start(relayConfig({ consent: { default: 4095 } }));
        api.addProcessor(record => {
            if (record.events) record.events.push({ name: 'exception', time: 1, attributes: { 'exception.type': 'TypeError', 'exception.message': 'boom' } });
        });
        const dotnet = fakeDotNet();
        api.attachDotNet(dotnet, { relay: true });
        const pipeline = api._getState().pipeline;
        const sink = pipeline.sink;
        const marks = [];
        pipeline.sink = (batch, unload, mark) => {
            marks.push(mark.features);
            return sink(batch, unload, mark);
        };
        pipeline.emit(span());
        pipeline.emit(span({ spanId: '1111111111111111' }));
        await api.flush();

        expect(relayedSpans(dotnet).map(s => s.events[0].limited), 'A repeat within the duplicate window stays on its span, limited.').toEqual([undefined, true]);
        expect(marks).toHaveLength(1);
        expect(marks[0] & 1, 'A revoke of Errors withdraws the batch.').toBe(1);
    });

    it('adds global attributes to every record, scrubbed, never over the record or the consent-governed ids', async () => {
        await load();
        api.setAttributes({ 'app.tenant': 'contoso', 'app.contact': 'ops@contoso.test', 'user.id': 'sneaky', 'event.kind': 'global' });
        api.start(relayConfig({ consent: { default: 4095 }, pageViews: { trackHashChanges: false } }));
        api.trackEvent('checkout', { 'event.kind': 'own' });
        api.setAttributes({ 'app.tenant': null, 'app.flag': true });
        api.trackEvent('later');

        const dotnet = fakeDotNet();
        api.attachDotNet(dotnet, { relay: true });
        await api.flush();
        const [, checkout, later] = relayed(dotnet);
        expect(checkout.attributes).toMatchObject({ 'app.tenant': 'contoso', 'app.contact': '[email]', 'event.kind': 'own' });
        expect(checkout.attributes['user.id']).toBeUndefined();
        expect(later.attributes['app.tenant']).toBeUndefined();
        expect(later.attributes['app.flag']).toBe(true);

        api.setAttributes(null);
        api.trackEvent('last');
        await api.flush();
        expect(relayed(dotnet).pop().attributes['app.contact']).toBeUndefined();
    });
});
