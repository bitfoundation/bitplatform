// The markers a map changes in one call (BitMapChrome.applyMarkers) and the pin they share (BitMapHelpers.withDefaultIcon).

import test from 'node:test';
import assert from 'node:assert/strict';
import path from 'node:path';
import { pathToFileURL } from 'node:url';

globalThis.window ??= globalThis;
globalThis.document = { getElementById: () => ({ querySelector: () => probe }) };
let fill = 'rgb(1, 2, 3)';
let styles = 0;
const probe = { style: {} };
globalThis.getComputedStyle = () => { styles++; return { fill, stroke: fill, color: fill }; };

await import(pathToFileURL(path.join(process.env.BIT_MODULES, 'BitMapChrome.js')).href);
const { BitMapChrome, BitMapHelpers } = globalThis.BitBlazorUI;

function provider(name, methods) {
    const log = [];
    globalThis.BitBlazorUI[name] = {
        removeMarker: (id, markerId) => { log.push(`-${markerId}`); },
        addMarker: (id, markerId, opts) => { log.push(`+${markerId}:${opts.lat}`); },
        ...methods
    };
    return log;
}

test('a provider of the app takes a batch through its own methods, removals first, before the call yields', async () => {
    const log = provider('AppMap', {});
    const done = BitMapChrome.applyMarkers('AppMap', 'map', ['a', 'b'], ['c', 'd'], [{ lat: 1 }, { lat: 2 }]);
    assert.deepEqual(log, ['-a', '-b', '+c:1', '+d:2']);
    assert.deepEqual(await done, []);
});

test('a marker the provider throws on, or rejects, is named with its error and leaves the rest applied', async () => {
    const seen = [];
    provider('AppMap', {
        addMarker: (id, markerId) => {
            seen.push(markerId);
            if (markerId === 'b') throw new Error('bad icon');
            if (markerId === 'c') return Promise.reject(new Error('late'));
        }
    });
    const refused = await BitMapChrome.applyMarkers('AppMap', 'map', [], ['a', 'b', 'c', 'd'], [{}, {}, {}, {}]);
    assert.deepEqual(seen, ['a', 'b', 'c', 'd']);
    assert.deepEqual(refused, ['b', 'bad icon', 'c', 'late']);
});

test('a provider that is not there fails the call', async () => {
    await assert.rejects(BitMapChrome.applyMarkers('Missing', 'map', [], ['a'], [{}]), /Missing/);
});

test('the pins of one batch are drawn once, and again after the theme changed', async () => {
    styles = 0;
    const pins = Array.from({ length: 400 }, () => BitMapHelpers.withDefaultIcon('map', { lat: 1 }));
    assert.equal(styles, 1);
    assert.equal(new Set(pins.map(p => p.iconUrl)).size, 1);
    assert.equal(pins[0].iconWidth, 25);
    assert.equal(pins[0].iconHeight, 41);
    assert.notEqual(BitMapHelpers.withDefaultIcon('map', { iconWidth: 50 }).iconUrl, pins[0].iconUrl);

    fill = 'rgb(9, 9, 9)';
    await Promise.resolve();
    assert.match(decodeURIComponent(BitMapHelpers.withDefaultIcon('map', {}).iconUrl), /rgb\(9, 9, 9\)/);
});

test('a marker with an icon of its own keeps it', () => {
    const opts = { iconUrl: 'x.png' };
    assert.equal(BitMapHelpers.withDefaultIcon('map', opts), opts);
});
