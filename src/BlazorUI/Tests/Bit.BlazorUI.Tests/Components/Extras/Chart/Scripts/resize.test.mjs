// The size a chart reports to .NET (BitChart.observe): one report at a time, and the last size always the one drawn.

import test from 'node:test';
import assert from 'node:assert/strict';
import path from 'node:path';
import { pathToFileURL } from 'node:url';

globalThis.window ??= globalThis;
globalThis.document = { addEventListener() { }, removeEventListener() { } };
globalThis.MutationObserver = class { observe() { } disconnect() { } };
let resized = null;
globalThis.ResizeObserver = class { constructor(callback) { resized = callback; } observe() { } disconnect() { } };

// What .NET was told, each answered when the test says so.
let calls = [];
globalThis.BitBlazorUI = {
    Utils: {
        isRtl: () => false,
        notifyDotNet: (_, method, ...args) => new Promise(resolve => calls.push({ method, args, answer: resolve }))
    }
};
await import(pathToFileURL(path.join(process.env.BIT_MODULES, 'BitChart.js')).href);

function observe() {
    calls = [];
    const size = { width: 100, height: 50 };
    const element = { addEventListener() { }, removeEventListener() { }, parentElement: null, getBoundingClientRect: () => size };
    const handle = globalThis.BitBlazorUI.BitChart.observe(element, {}, true);
    return { size, handle, resize(width) { size.width = width; resized(); } };
}
const widths = () => calls.map(c => c.args[0]);
const settle = () => new Promise(resolve => setImmediate(resolve));

test('the sizes of a chart still drawing the last one are dropped but for the latest', async () => {
    const chart = observe();
    assert.deepEqual(widths(), [100]);

    for (let width = 110; width <= 200; width += 10) chart.resize(width);
    assert.deepEqual(widths(), [100]);

    calls[0].answer();
    await settle();
    assert.deepEqual(widths(), [100, 200]);

    calls[1].answer();
    await settle();
    assert.deepEqual(widths(), [100, 200]);

    chart.resize(210);
    assert.deepEqual(widths(), [100, 200, 210]);
});

test('a chart gone meanwhile reports nothing more', async () => {
    const chart = observe();
    chart.resize(150);
    chart.handle.dispose();
    calls[0].answer();
    await settle();
    assert.deepEqual(widths(), [100]);
});
