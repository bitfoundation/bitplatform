// The failed download of a lazy assembly the runtime is made to forget (BitLazyLoad.forget).

import test from 'node:test';
import assert from 'node:assert/strict';
import path from 'node:path';
import { pathToFileURL } from 'node:url';

globalThis.window ??= globalThis;

await import(pathToFileURL(path.join(process.env.BIT_MODULES, 'BitLazyLoad.js')).href);
const { LazyLoad } = globalThis.BitBlazorUI;

const asset = virtualPath => ({ virtualPath, name: virtualPath + '.hash', pendingDownload: 1, pendingDownloadInternal: 2 });

test('only the request of the assembly asked for is forgotten', () => {
    const chart = asset('Bit.Chart.wasm'), other = asset('Bit.Chart.Core.wasm'), dll = asset('Bit.Grid.dll');
    globalThis.getDotnetRuntime = () => ({ getConfig: () => ({ resources: { lazyAssembly: [chart, other, dll] } }) });

    LazyLoad.forget('bit.chart');
    LazyLoad.forget('Bit.Grid');

    assert.deepEqual([chart.pendingDownload, chart.pendingDownloadInternal, chart.name], [undefined, undefined, 'Bit.Chart.wasm.hash']);
    assert.equal(other.pendingDownloadInternal, 2);
    assert.equal(dll.pendingDownloadInternal, undefined);
});

test('the symbols a debug build downloads with the assembly are forgotten with it', () => {
    const chart = asset('Bit.Chart.wasm'), symbols = asset('Bit.Chart.pdb'), other = asset('Bit.Chart.Core.pdb');
    globalThis.getDotnetRuntime = () => ({ getConfig: () => ({ resources: { lazyAssembly: [chart, symbols, other] } }) });

    LazyLoad.forget('Bit.Chart');

    assert.deepEqual([chart, symbols].map(a => a.pendingDownloadInternal), [undefined, undefined]);
    assert.equal(other.pendingDownloadInternal, 2);
});

test('a page with no runtime, or one shaped otherwise, is left alone', () => {
    for (const runtime of [undefined, {}, { getConfig: () => undefined }, { getConfig: () => ({ resources: {} }) }]) {
        globalThis.getDotnetRuntime = () => runtime;
        assert.doesNotThrow(() => LazyLoad.forget('Bit.Chart'));
    }

    delete globalThis.getDotnetRuntime;
    assert.doesNotThrow(() => LazyLoad.forget('Bit.Chart'));
});
