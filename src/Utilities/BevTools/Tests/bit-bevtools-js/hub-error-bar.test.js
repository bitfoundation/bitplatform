// @vitest-environment happy-dom
// The badge and the panel stay above Blazor's own error bar while it shows: the hub sets the bar's height on .bev-root.
import fs from 'node:fs';
import path from 'node:path';
import { describe, it, expect, vi, beforeEach, afterEach } from 'vitest';

const ref = () => ({ _id: 1, invokeMethodAsync: () => Promise.resolve() });
const heightOf = root => root.style.getPropertyValue('--bev-error-bar');
const raised = () => [...document.querySelectorAll('.bev-root:not(.bev-overlay)')].map(heightOf);
const bar = () => document.getElementById('blazor-error-ui');
const settle = () => new Promise(resolve => setTimeout(resolve, 20));

// happy-dom lays nothing out.
function sized(element, height) {
    Object.defineProperty(element, 'offsetHeight', { value: height, configurable: true });
    return element;
}

let hub;
let resizeObservers;
const realResizeObserver = globalThis.ResizeObserver;

beforeEach(async () => {
    vi.resetModules();
    resizeObservers = [];
    globalThis.ResizeObserver = class {
        observed = new Map();
        constructor(callback) { this.callback = callback; resizeObservers.push(this); }
        observe(element, options) { this.observed.set(element, options?.box ?? 'content-box'); }
        unobserve(element) { this.observed.delete(element); }
        disconnect() { this.observed.clear(); }
    };
    document.body.innerHTML = '<main id="app"><p>app</p></main><div class="bev-root"><button class="bev-badge"></button></div><div id="blazor-error-ui"></div>';
    sized(bar(), 45);
    hub = await import('../../Bit.BevTools/wwwroot/bit-bevtools.js');
});

afterEach(() => {
    hub.detach();
    globalThis.ResizeObserver = realResizeObserver;
    vi.restoreAllMocks();
});

describe('BevTools and Blazor\'s error bar', () => {
    it('raises the panel\'s root by the bar\'s height while the bar shows', async () => {
        hub.attach(ref(), { platform: 'WebAssembly' });
        expect(raised()).toEqual(['']);

        bar().style.display = 'block';
        await vi.waitFor(() => expect(raised()).toEqual(['45px']));
        bar().style.display = 'none';
        await vi.waitFor(() => expect(raised()).toEqual(['']));
    });

    it('follows the height of a bar whose text wraps, up to half the window', async () => {
        hub.attach(ref(), { platform: 'WebAssembly' });
        bar().style.display = 'block';
        await vi.waitFor(() => expect(raised()).toEqual(['45px']));

        const observer = resizeObservers.find(o => o.observed.has(bar()));
        sized(bar(), 93);
        observer.callback([]);
        expect(raised()).toEqual(['93px']);

        sized(bar(), 100000);
        observer.callback([]);
        expect(raised(), 'the panel stays in the window').toEqual([Math.floor(window.innerHeight / 2) + 'px']);
    });

    it('follows a bar whose padding alone changes, by a class', async () => {
        hub.attach(ref(), { platform: 'WebAssembly' });
        bar().style.display = 'block';
        await vi.waitFor(() => expect(raised()).toEqual(['45px']));

        // What the browser does: the content box stayed as it was, so only an observer of the border box is told.
        bar().className = 'roomy';
        sized(bar(), 85);
        resizeObservers.filter(o => o.observed.get(bar()) === 'border-box').forEach(o => o.callback([]));
        expect(raised()).toEqual(['85px']);
    });

    it('stays within half the window when the window alone gets lower, until the last detach', async () => {
        const innerHeight = vi.spyOn(window, 'innerHeight', 'get').mockReturnValue(1000);
        sized(bar(), 400);
        bar().style.display = 'block';
        hub.attach(ref(), { platform: 'WebAssembly' });
        expect(raised()).toEqual(['400px']);

        innerHeight.mockReturnValue(500);
        window.dispatchEvent(new Event('resize'));
        expect(raised()).toEqual(['250px']);
        innerHeight.mockReturnValue(1000);
        window.dispatchEvent(new Event('resize'));
        expect(raised()).toEqual(['400px']);

        const removed = vi.spyOn(window, 'removeEventListener');
        hub.detach();
        expect(removed.mock.calls.map(c => c[0])).toContain('resize');
        window.dispatchEvent(new Event('resize'));
        expect(raised()).toEqual(['']);
    });

    it('lets go of a panel that leaves the page while the bar shows, and raises it again when it comes back', async () => {
        hub.attach(ref(), { platform: 'WebAssembly' });
        bar().style.display = 'block';
        await vi.waitFor(() => expect(raised()).toEqual(['45px']));

        const root = document.querySelector('.bev-root');
        root.remove();
        await vi.waitFor(() => expect(heightOf(root)).toBe(''));
        document.body.appendChild(root);
        await vi.waitFor(() => expect(raised()).toEqual(['45px']));
    });

    it('sees a bar that showed before the attach, and watches nothing after the last detach', async () => {
        const disconnect = vi.spyOn(MutationObserver.prototype, 'disconnect');
        const attach = platform => hub.attach(ref(), { platform, trackTraffic: false }).targetId;
        bar().style.display = 'block';
        const first = attach('Server');
        const second = attach('WebAssembly');
        expect(raised()).toEqual(['45px']);

        hub.detach(first);
        expect(raised(), 'a runtime is still attached').toEqual(['45px']);
        disconnect.mockClear();
        hub.detach(second);
        expect(raised()).toEqual(['']);
        expect(disconnect, 'the page is not watched any more').toHaveBeenCalledTimes(1);
        expect(resizeObservers.every(o => o.observed.size === 0)).toBe(true);

        bar().style.display = 'none';
        bar().style.display = 'block';
        await settle();
        expect(raised()).toEqual(['']);

        // And again from the start: the bar is the same element as before.
        bar().style.display = 'none';
        attach('Server');
        bar().style.display = 'block';
        await vi.waitFor(() => expect(raised()).toEqual(['45px']));
    });

    it('follows a bar and a panel that are rendered again', async () => {
        hub.attach(ref(), { platform: 'Server' });
        const replaced = sized(document.createElement('div'), 60);
        replaced.id = 'blazor-error-ui';
        bar().replaceWith(replaced);
        await settle();
        replaced.style.display = 'block';
        await vi.waitFor(() => expect(raised()).toEqual(['60px']));

        const another = document.createElement('div');
        another.className = 'bev-root';
        document.body.appendChild(another);
        await vi.waitFor(() => expect(raised()).toEqual(['60px', '60px']));

        // Out of the document while the bar hides, and back afterwards.
        another.remove();
        replaced.remove();
        await vi.waitFor(() => expect(raised()).toEqual(['']));
        document.body.appendChild(another);
        await settle();
        expect(raised()).toEqual(['', '']);
    });

    it('finds an element that becomes the bar by its id alone', async () => {
        bar().id = 'cookie-note';
        hub.attach(ref(), { platform: 'Server' });
        const note = document.getElementById('cookie-note');
        note.id = 'blazor-error-ui';
        await settle();
        note.style.display = 'block';
        await vi.waitFor(() => expect(raised()).toEqual(['45px']));
    });

    it('leaves the stylesheet to place the badge without the hub, by a rule that costs the page nothing', () => {
        const css = fs.readFileSync(path.resolve(import.meta.dirname, '../../Bit.BevTools/wwwroot/bit-bevtools.css'), 'utf8').replace(/\/\*[\s\S]*?\*\//g, '');
        expect(css).toContain('#blazor-error-ui[style*="display: block"] ~ .bev-root { --bev-error-bar:');
        // A :has() on the page's root elements makes changes anywhere on the page restyle more than what changed.
        expect(css).not.toContain('body:has(');
        expect(css).not.toMatch(/(^|[\s,}>])(html|body|:root|\*)[^\s,{}>]*:has\(/);
    });
});
