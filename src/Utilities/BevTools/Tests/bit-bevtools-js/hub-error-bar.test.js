// @vitest-environment happy-dom
// The badge moves above Blazor's own error bar while the bar shows. The hub marks .bev-root for it, so the stylesheet
// needs no :has() on body, which made the browser restyle the whole page on every change of any style attribute.
import fs from 'node:fs';
import path from 'node:path';
import { describe, it, expect, vi, beforeEach, afterEach } from 'vitest';

const ATTRIBUTE = 'data-bev-error-bar';
const ref = () => ({ _id: 1, invokeMethodAsync: () => Promise.resolve() });
const marked = () => [...document.querySelectorAll('.bev-root')].map(r => r.hasAttribute(ATTRIBUTE));
const bar = () => document.getElementById('blazor-error-ui');
const settle = () => new Promise(resolve => setTimeout(resolve, 20));

let hub;

beforeEach(async () => {
    vi.resetModules();
    document.body.innerHTML = '<main id="app"><p>app</p></main><div class="bev-root"><button class="bev-badge"></button></div><div id="blazor-error-ui"></div>';
    hub = await import('../../Bit.BevTools/wwwroot/bit-bevtools.js');
});

afterEach(() => hub.detach());

describe('the badge and Blazor\'s error bar', () => {
    it('marks the panel\'s root while the bar shows', async () => {
        hub.attach(ref(), { platform: 'WebAssembly' });
        expect(marked()).toEqual([false]);

        bar().style.display = 'block';
        await vi.waitFor(() => expect(marked()).toEqual([true]));
        bar().style.display = 'none';
        await vi.waitFor(() => expect(marked()).toEqual([false]));
    });

    it('sees a bar that showed before the attach, and leaves no mark after the last detach', async () => {
        bar().style.display = 'block';
        const first = hub.attach(ref(), { platform: 'Server' }).targetId;
        const second = hub.attach(ref(), { platform: 'WebAssembly' }).targetId;
        expect(marked()).toEqual([true]);

        hub.detach(first);
        expect(marked(), 'a runtime is still attached').toEqual([true]);
        hub.detach(second);
        expect(marked()).toEqual([false]);

        bar().style.display = 'none';
        bar().style.display = 'block';
        await settle();
        expect(marked(), 'nothing is watched any more').toEqual([false]);
    });

    it('follows a bar and a panel that are rendered again', async () => {
        hub.attach(ref(), { platform: 'Server' });
        const old = bar();
        const replaced = document.createElement('div');
        replaced.id = 'blazor-error-ui';
        old.replaceWith(replaced);
        await settle();
        replaced.style.display = 'block';
        await vi.waitFor(() => expect(marked()).toEqual([true]));

        const another = document.createElement('div');
        another.className = 'bev-root';
        document.body.appendChild(another);
        await vi.waitFor(() => expect(marked()).toEqual([true, true]));

        replaced.remove();
        await vi.waitFor(() => expect(marked()).toEqual([false, false]));
    });

    it('is not what the stylesheet watches the page for', () => {
        const css = fs.readFileSync(path.resolve(import.meta.dirname, '../../Bit.BevTools/wwwroot/bit-bevtools.css'), 'utf8').replace(/\/\*[\s\S]*?\*\//g, '');
        expect(css).toContain(`.bev-root[${ATTRIBUTE}] .bev-badge`);
        // [style], [class] and the like inside a :has() of the page's root elements restyle everything under them.
        expect(css).not.toMatch(/(?:body|html|:root):has\([^{]*\[(?:style|class)/);
    });
});
