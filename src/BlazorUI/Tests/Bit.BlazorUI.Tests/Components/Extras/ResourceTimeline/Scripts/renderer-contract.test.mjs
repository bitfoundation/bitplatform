// Scene contract: bar ids, non-overlap within a row, working-time bands,
// surface stripes, Hour12 labels. The canvas renderer's pixels need a real
// canvas, so this mostly locks the display list; the HTML and SVG renderers
// paint into a minimal stand-in DOM, enough to check the elements they make, and
// the canvas one into a context that records the texts it draws.

import test from 'node:test';
import assert from 'node:assert/strict';

import { makeBareEngine, loadDomRenderers, loadCanvasRenderer } from './helpers/engine-fixture.mjs';

const HOUR = 3600000;
const START = Date.parse('2026-05-04T00:00:00Z'); // Monday

function makeSceneEngine(allocations, overrides = {}) {
    const engine = makeBareEngine(overrides);
    engine._measureCtx = { font: '', measureText: (t) => ({ width: t.length * 7 }) };
    engine.config.timeZone = engine.config.timeZone || 'UTC';
    engine._rebuildDateFormatters();

    engine.resources = [
        { id: 'r0', name: 'Resource 0' },
        { id: 'r1', name: 'Resource 1' }
    ];
    engine._rebuildResourceStructure();

    engine.timeRange = { start: START, end: START + 48 * HOUR };
    engine.allocations = allocations.slice().sort((a, b) => a.startTime - b.startTime);
    engine._indexAllocations();

    engine._pixelsPerHour = 40;
    engine._pixelsPerMs = 40 / HOUR;
    engine._visibleWidth = 1050;
    engine.visibleTimeRange = engine.calculateVisibleTimeRange();
    return engine;
}

function bar(id, resourceId, startHour, endHour, extra = {}) {
    return {
        id, resourceId,
        startTime: START + startHour * HOUR,
        endTime: START + endHour * HOUR,
        ...extra
    };
}

function rectsOverlap(a, b) {
    return a.x < b.x + b.width && a.x + a.width > b.x
        && a.y < b.y + b.height && a.y + a.height > b.y;
}

test('buildScene bar ids match the fixture and do not overlap in a row', () => {
    const engine = makeSceneEngine([
        bar('a', 'r0', 1, 3),
        bar('b', 'r0', 1.5, 4),
        bar('c', 'r1', 2, 5)
    ]);
    const scene = engine.buildScene();
    assert.deepEqual(scene.bars.map(b => b.id).sort(), ['a', 'b', 'c']);

    const row0 = scene.bars.filter(b => b.id === 'a' || b.id === 'b');
    assert.equal(row0.length, 2);
    assert.equal(rectsOverlap(row0[0], row0[1]), false,
        'stacked bars in one row must not share the same rectangle');
});

// A stand-in for the few DOM members the HTML and SVG renderers and their node
// pools use: a tree of elements with attributes, an inline style object, a
// dataset reflected onto data-* attributes, and text.
class FakeElement {
    constructor(tag, namespace = null) {
        this.tagName = tag;
        this.namespaceURI = namespace;
        this.childNodes = [];
        this.parentNode = null;
        this.attributes = new Map();
        this.style = {};
        this.className = '';
        this._text = '';
        const attr = (key) => 'data-' + String(key).replace(/[A-Z]/g, c => '-' + c.toLowerCase());
        this.dataset = new Proxy({}, {
            get: (_, key) => this.getAttribute(attr(key)) ?? undefined,
            set: (_, key, value) => { this.setAttribute(attr(key), value); return true; },
            deleteProperty: (_, key) => { this.removeAttribute(attr(key)); return true; }
        });
    }

    get textContent() { return this._text; }
    set textContent(value) {
        for (const child of this.childNodes) child.parentNode = null;
        this.childNodes = [];
        this._text = value == null ? '' : String(value);
    }

    appendChild(child) {
        if (child.parentNode) child.parentNode.removeChild(child);
        child.parentNode = this;
        this.childNodes.push(child);
        return child;
    }

    removeChild(child) {
        const index = this.childNodes.indexOf(child);
        if (index >= 0) this.childNodes.splice(index, 1);
        child.parentNode = null;
        return child;
    }

    replaceChild(next, prev) {
        const index = this.childNodes.indexOf(prev);
        if (next.parentNode) next.parentNode.removeChild(next);
        next.parentNode = this;
        prev.parentNode = null;
        this.childNodes[index] = next;
        return prev;
    }

    remove() {
        if (this.parentNode) this.parentNode.removeChild(this);
    }

    setAttribute(key, value) { this.attributes.set(key, String(value)); }
    getAttribute(key) { return this.attributes.has(key) ? this.attributes.get(key) : null; }
    removeAttribute(key) { this.attributes.delete(key); }
}

// The ids of the bar elements a frame shows: every element carrying a
// data-bar-id that is not hidden, itself or through an ancestor.
function paintedBarIds(root) {
    const ids = [];
    const walk = (node) => {
        if (node.style.display === 'none') return;
        const id = node.getAttribute('data-bar-id');
        if (id != null) ids.push(id);
        for (const child of node.childNodes) walk(child);
    };
    walk(root);
    return ids.sort();
}

function withFakeDocument(run) {
    const hadDocument = 'document' in globalThis;
    const previous = globalThis.document;
    globalThis.document = {
        createElement: (tag) => new FakeElement(tag),
        createElementNS: (namespace, tag) => new FakeElement(tag, namespace)
    };
    try {
        return run();
    } finally {
        if (hadDocument) globalThis.document = previous;
        else delete globalThis.document;
    }
}

const renderers = await loadDomRenderers();

for (const [name, Renderer] of Object.entries(renderers)) {
    test(`the ${name} renderer paints one element per bar, carrying its data-bar-id`, () => {
        const scene = makeSceneEngine([
            bar('a', 'r0', 1, 3),
            bar('b', 'r0', 1.5, 4),
            bar('c', 'r1', 2, 5)
        ]).buildScene();
        assert.deepEqual(scene.bars.map(b => b.id).sort(), ['a', 'b', 'c']);

        withFakeDocument(() => {
            const wrapper = new FakeElement('div');
            const host = { requestRender() { }, paintNow() { }, getImage() { return null; } };
            const renderer = new Renderer(wrapper, host);
            renderer.resize(1200, 600);

            renderer.render(scene);
            assert.deepEqual(paintedBarIds(wrapper), ['a', 'b', 'c']);

            // A frame without a bar leaves no element showing its id: the pooled
            // element it had is hidden, or reused without it.
            renderer.render({ ...scene, bars: scene.bars.filter(b => b.id !== 'b') });
            assert.deepEqual(paintedBarIds(wrapper), ['a', 'c']);

            renderer.dispose();
            assert.equal(wrapper.childNodes.length, 0, 'dispose removes the surface');
        });
    });

    test(`the ${name} renderer paints a +N marker above every bar label`, () => {
        const scene = makeSceneEngine([
            bar('a', 'r0', 1, 3, { texts: { topCenter: { text: 'Label A' }, bottomCenter: { text: 'Below A' } } }),
            bar('b', 'r1', 2, 5, { texts: { topCenter: { text: 'Label B' } } })
        ]).buildScene();
        assert.ok(scene.bars.some(b => b.labels && b.labels.length), 'the fixture must carry bar labels');

        // A marker sitting where the bar labels are, as one at the trailing edge of a cluster does. Its width is one no
        // other element of the frame has, which is how its box is told apart below.
        const marker = { x: scene.bars[0].x, y: scene.bars[0].y, text: '+3', width: 23, height: 14 };

        withFakeDocument(() => {
            const wrapper = new FakeElement('div');
            const host = { requestRender() { }, paintNow() { }, getImage() { return null; } };
            const renderer = new Renderer(wrapper, host);
            renderer.resize(1200, 600);

            // Two frames: the second grows the label pool after the marker pools first held an element, which must
            // not move a label above the marker either.
            renderer.render({ ...scene, overflow: [marker] });
            const more = scene.bars.map(b => ({ ...b, labels: [...(b.labels || []), ...(b.labels || [])] }));
            renderer.render({ ...scene, bars: more, overflow: [marker] });

            // Elements without a z-index paint in document order, so the marker's box and its text come after every
            // label's text.
            const painted = [];
            const walk = (node) => {
                if (node.style.display === 'none') return;
                if (node.style.width === '23px' || node.getAttribute('width') === '23') painted.push('[marker box]');
                if (node.textContent) painted.push(node.textContent);
                for (const child of node.childNodes) walk(child);
            };
            walk(wrapper);

            const boxIndex = painted.indexOf('[marker box]');
            const textIndex = painted.indexOf('+3');
            assert.ok(boxIndex >= 0 && textIndex > boxIndex, `the marker is painted, its text over its box: ${painted}`);
            for (const label of ['Label A', 'Below A', 'Label B']) {
                assert.ok(painted.lastIndexOf(label) >= 0, `${label} is painted`);
                assert.ok(painted.lastIndexOf(label) < boxIndex, `${label} paints under the +N marker`);
            }

            renderer.dispose();
        });
    });

    test(`the ${name} renderer cuts a section text off at its box, and reuses the box for another`, () => {
        const engine = makeSceneEngine([bar('a', 'r0', 1, 3)]);
        const scene = engine.buildScene();
        const [node] = scene.bars;
        const cut = (text, x, width) => ({
            ...scene, bars: [{
                ...node, labels: [{
                    text, x: x + 2, y: 110, align: 'left', baseline: 'middle', color: '#123456',
                    clip: { x, y: 100, width, height: 20 }
                }]
            }]
        });
        // The visible boxes that cut off a text: their left, top, width, height,
        // and the text with its offset from the left of the box.
        const boxes = (root) => {
            const out = [];
            const num = (value) => parseFloat(value);
            const walk = (n) => {
                if (n.style.display === 'none') return;
                if (n.style.textIndent !== undefined) {
                    assert.equal(n.style.overflow, 'hidden');
                    assert.equal(n.style.whiteSpace, 'nowrap');
                    out.push([num(n.style.left), num(n.style.top), num(n.style.width), num(n.style.height), n.textContent, num(n.style.textIndent)]);
                } else if (n.tagName === 'svg' && n.getAttribute('overflow') === 'hidden') {
                    assert.equal(n.childNodes.length, 1);
                    const [t] = n.childNodes;
                    assert.equal(t.getAttribute('y'), '10', 'on the middle of the box');
                    out.push([...['x', 'y', 'width', 'height'].map(k => num(n.getAttribute(k))), t.textContent, num(t.getAttribute('x'))]);
                }
                for (const child of n.childNodes) walk(child);
            };
            walk(root);
            return out;
        };

        withFakeDocument(() => {
            const wrapper = new FakeElement('div');
            const host = { requestRender() { }, paintNow() { }, getImage() { return null; } };
            const renderer = new Renderer(wrapper, host);
            renderer.resize(1200, 600);

            renderer.render(cut('Deboard', 200, 30));
            assert.deepEqual(boxes(wrapper), [[200, 100, 30, 20, 'Deboard', 2]]);
            renderer.render(cut('Board', 240, 12));
            assert.deepEqual(boxes(wrapper), [[240, 100, 12, 20, 'Board', 2]]);
            renderer.render(scene);
            assert.deepEqual(boxes(wrapper), []);

            renderer.dispose();
        });
    });

    // The SVG one places the text by its attributes, which no font resets.
    if (name === 'Html') test('the Html renderer keeps a cut off text on the middle of its box when only the font changes', () => {
        const scene = makeSceneEngine([bar('a', 'r0', 1, 3)]).buildScene();
        const withFont = (barLabelFont) => ({
            ...scene, config: { ...scene.config, barLabelFont }, bars: [{
                ...scene.bars[0], labels: [{
                    text: 'Cut', x: 200, y: 110, align: 'left', baseline: 'middle', color: '#123456',
                    clip: { x: 200, y: 100, width: 12, height: 20 }
                }]
            }]
        });
        withFakeDocument(() => {
            const create = globalThis.document.createElement;
            // As in a browser, the font shorthand resets the line height.
            globalThis.document.createElement = (tag) => {
                const node = create(tag);
                let font = '';
                Object.defineProperty(node.style, 'font', {
                    get: () => font,
                    set: (value) => { font = value; node.style.lineHeight = 'normal'; }
                });
                return node;
            };
            const wrapper = new FakeElement('div');
            const host = { requestRender() { }, paintNow() { }, getImage() { return null; } };
            const renderer = new Renderer(wrapper, host);
            renderer.resize(1200, 600);
            renderer.render(withFont('11px serif'));
            renderer.render(withFont('14px serif'));

            const cut = [];
            const walk = (node) => {
                if (node.style.textIndent !== undefined) cut.push(node.style);
                for (const child of node.childNodes) walk(child);
            };
            walk(wrapper);
            assert.equal(cut.length, 1);
            assert.equal(cut[0].font, '14px serif');
            assert.equal(cut[0].lineHeight, '20px');
            assert.equal(cut[0].textAlign, 'left', 'whatever the page aligns its texts to');
            renderer.dispose();
        });
    });

    test(`the ${name} renderer paints the local and the UTC hour labels each in a color of its own`, () => {
        const engine = makeSceneEngine([bar('a', 'r0', 1, 3)]);
        engine.config.timeZone = 'Europe/Berlin';
        engine.config.showUtcTime = true;
        engine._rebuildDateFormatters();
        const built = engine.buildScene();
        assert.ok(built.hourTicks.length > 0 && built.utcTicks.length > 0, 'the fixture must show both hour rows');

        const local = '#a00001';
        const utc = '#a00002';
        const scene = { ...built, config: { ...built.config, colors: { ...built.config.colors, localHourLabel: local, utcHourLabel: utc } } };

        // The visible text elements drawn in the given color, by the inline style
        // or the fill attribute.
        const texts = (root, color) => {
            const out = [];
            const walk = (node) => {
                if (node.style.display === 'none') return;
                if (node.textContent && (node.style.color === color || node.getAttribute('fill') === color)) out.push(node.textContent);
                for (const child of node.childNodes) walk(child);
            };
            walk(root);
            return out.sort();
        };

        withFakeDocument(() => {
            const wrapper = new FakeElement('div');
            const host = { requestRender() { }, paintNow() { }, getImage() { return null; } };
            const renderer = new Renderer(wrapper, host);
            renderer.resize(scene.viewport.width, scene.viewport.height);

            renderer.render(scene);
            assert.deepEqual(texts(wrapper, local), scene.hourTicks.map(t => t.label).sort(), 'the local row in its color');
            assert.deepEqual(texts(wrapper, utc), scene.utcTicks.map(t => t.label).sort(), 'the UTC row in its color');

            renderer.dispose();
        });
    });

    test(`the ${name} renderer draws an hour label where the scene holds it, and none for a tick without one`, () => {
        const built = makeSceneEngine([bar('a', 'r0', 1, 3)]).buildScene();
        const tick = { ts: START, labelY: 40 };
        const scene = { ...built, config: { ...built.config, hourLabelFont: '12px hours' }, utcTicks: [], hourTicks: [
            { ...tick, x: 150, label: 'held', labelX: 171 },
            { ...tick, x: 400, label: null, labelX: 400 }
        ] };

        withFakeDocument(() => {
            const wrapper = new FakeElement('div');
            const host = { requestRender() { }, paintNow() { }, getImage() { return null; } };
            const renderer = new Renderer(wrapper, host);
            renderer.resize(scene.viewport.width, scene.viewport.height);
            renderer.render(scene);

            const drawn = [];
            const walk = (node) => {
                if (node.style.display === 'none') return;
                // Every element in the font of the hour labels, whatever it says.
                if (node.style.font === '12px hours') {
                    drawn.push([node.textContent, +(node.getAttribute('x') ?? parseFloat(node.style.left))]);
                }
                for (const child of node.childNodes) walk(child);
            };
            walk(wrapper);
            assert.deepEqual(drawn, [['held', 171]]);

            renderer.dispose();
        });
    });

    test(`the ${name} renderer keeps the whole of a shortened name in the page`, () => {
        const built = makeSceneEngine([]).buildScene();
        const row = { midY: 80, leftPad: 8, hasChildren: false, collapsed: false, nameWidth: 138, rightToLeft: false };
        const long = { ...row, name: 'Checkout and payment confirmation', drawnName: 'Checkout and…', shortened: true };
        const other = { ...row, name: 'Checkout and payment refunds', drawnName: 'Checkout and…', shortened: true };
        const whole = { ...row, name: 'Checkout and…', drawnName: 'Checkout and…', shortened: false };

        withFakeDocument(() => {
            const wrapper = new FakeElement('div');
            const host = { requestRender() { }, paintNow() { }, getImage() { return null; } };
            const renderer = new Renderer(wrapper, host);
            renderer.resize(built.viewport.width, built.viewport.height);

            const shown = () => {
                const out = [];
                const walk = (node) => {
                    if (node.style.display === 'none') return;
                    if (/^Checkout/.test(node.textContent) && node.tagName !== 'title') {
                        out.push([node.textContent, ...node.childNodes.map(c => c.tagName + ':' + c.textContent)]);
                    }
                    for (const child of node.childNodes) walk(child);
                };
                walk(wrapper);
                return out;
            };
            // The same element, frame after frame, as the rows scroll under it.
            for (const r of [long, other, whole, long, long]) {
                renderer.render({ ...built, resourceRows: [r] });
                const svg = r.shortened ? [r.drawnName, 'title:' + r.name] : [r.drawnName];
                assert.deepEqual(shown(), [name === 'Html' ? [r.name] : svg]);
            }
            renderer.dispose();
        });
    });

    test(`the ${name} renderer paints the group separators across the content pane and, where asked, the resource column`, () => {
        const scene = makeSceneEngine([bar('a', 'r0', 1, 3)]).buildScene();
        const v = scene.viewport;
        const solid = { y: 100, height: 4, color: '#123456', dash: 0, dashGap: 0, axis: true };
        const dashed = { y: 200, height: 2, color: '#654321', dash: 6, dashGap: 4, axis: false };

        // The visible elements painting a strip of the given color: the left and
        // width of each, as numbers, from the inline style or the attributes.
        const painted = (root, color) => {
            const out = [];
            const walk = (node) => {
                if (node.style.display === 'none') return;
                const fill = node.style.backgroundColor === color || node.getAttribute('fill') === color;
                const dashes = (node.style.backgroundImage || '').includes(color) || node.getAttribute('stroke') === color;
                if (fill || dashes) {
                    const left = node.getAttribute('x') ?? node.getAttribute('x1') ?? parseFloat(node.style.left);
                    const right = node.getAttribute('x2');
                    const width = node.getAttribute('width') ?? (right != null ? right - left : parseFloat(node.style.width));
                    out.push({ left: +left, width: +width, dash: node.getAttribute('stroke-dasharray'), image: node.style.backgroundImage || '' });
                }
                for (const child of node.childNodes) walk(child);
            };
            walk(root);
            return out.sort((a, b) => a.left - b.left);
        };

        withFakeDocument(() => {
            const wrapper = new FakeElement('div');
            const host = { requestRender() { }, paintNow() { }, getImage() { return null; } };
            const renderer = new Renderer(wrapper, host);
            renderer.resize(v.width, v.height);

            renderer.render({ ...scene, groupSeparators: [solid, dashed] });
            assert.deepEqual(painted(wrapper, '#123456').map(n => [n.left, n.width]),
                [[0, v.axisWidth], [v.axisWidth, v.width - v.axisWidth]], 'the resource column and the content pane');
            const dash = painted(wrapper, '#654321');
            assert.deepEqual(dash.map(n => [n.left, n.width]), [[v.axisWidth, v.width - v.axisWidth]],
                'the content pane alone');
            assert.ok(dash[0].dash === '6 4' || /#654321 0 6px, transparent 6px 10px/.test(dash[0].image),
                `drawn as dashes 6 long, 4 apart: ${JSON.stringify(dash[0])}`);

            renderer.render(scene);
            assert.equal(painted(wrapper, '#123456').length, 0, 'a frame without separators shows none');
            assert.equal(painted(wrapper, '#654321').length, 0);

            renderer.dispose();
        });
    });
}

test('Hour12 tick labels are 12-hour', () => {
    const engine = makeSceneEngine([bar('a', 'r0', 1, 3)], {
        config: { hour12: true, locale: 'en-US', timeZone: 'UTC' }
    });
    engine._rebuildDateFormatters();
    engine.visibleTimeRange = engine.calculateVisibleTimeRange();
    const scene = engine.buildScene();
    const labeled = scene.hourTicks.filter(t => t.label);
    assert.ok(labeled.length > 0);
    assert.ok(labeled.some(t => /AM|PM/i.test(t.label)));
});

test('UTC Sat–Sun span produces non-working weekend rects', () => {
    // 2026-05-09 is Saturday.
    const sat = Date.parse('2026-05-09T00:00:00Z');
    const engine = makeSceneEngine([bar('a', 'r0', 0, 1)], {
        config: { timeZone: 'UTC', nonWorkingDays: [0, 6] }
    });
    engine.timeRange = { start: sat, end: sat + 48 * HOUR };
    engine._rebuildDateFormatters();
    engine.visibleTimeRange = engine.calculateVisibleTimeRange();
    const scene = engine.buildScene();
    assert.ok(scene.nonWorking.length >= 1, 'weekend columns should be shaded');
});

test('09:00–17:00 working hours produce two off-hour bands per day', () => {
    const engine = makeSceneEngine([bar('a', 'r0', 0, 1)], {
        config: {
            timeZone: 'UTC',
            workingHoursStart: 9 * 60,
            workingHoursEnd: 17 * 60
        }
    });
    const scene = engine.buildScene();
    assert.ok(scene.nonWorking.length >= 2, 'morning and evening bands');
});

// 2026-05-04 is a Monday. Column colors are a function of that calendar, so the
// expected color is computed here rather than by replaying the stripe walker.
function dayOrdinal(year, month, day) {
    return Math.floor(Date.UTC(year, month - 1, day) / 86400000);
}

function surfaceEngine(surface, { pph = 4, hours = 24 * 14, firstDayOfWeek = null } = {}) {
    const engine = makeSceneEngine([bar('a', 'r0', 0, 1)], {
        config: { dateRowHeight: 22, firstDayOfWeek, surface }
    });
    engine._pixelsPerHour = pph;
    engine._pixelsPerMs = pph / HOUR;
    engine._visibleWidth = 1050;
    engine._viewportW = 1200;
    engine._viewportH = 600;
    engine.scrollX = 0;
    engine.timeRange = { start: START, end: START + hours * HOUR };
    engine.visibleTimeRange = engine.calculateVisibleTimeRange();
    return engine;
}

test('alternating day colors follow the calendar and stay full height', () => {
    const colors = ['#eef2f6', '#ffffff'];
    const scene = surfaceEngine({ columns: { colors } }).buildScene();
    const stripes = scene.surface;

    assert.ok(stripes.length >= 11 && stripes.length <= 14, 'about a dozen visible days');
    const ordinal = dayOrdinal(2026, 5, 4);
    assert.equal(stripes[0].color, colors[((ordinal % 2) + 2) % 2]);
    assert.equal(stripes[1].color, colors[((ordinal + 1) % 2 + 2) % 2]);
    assert.notEqual(stripes[0].color, stripes[1].color);
    assert.equal(stripes[0].x, 150);
    assert.equal(stripes[0].width, 24 * 4);
    assert.equal(stripes[0].y, 60);
    assert.equal(stripes[0].height, 540);
    assert.equal(scene.surfaceTimeAxis.length, 0, 'axis tint is opt-in');
});

test('a column offset swaps which day gets the first color', () => {
    const colors = ['#aaa', '#bbb'];
    const plain = surfaceEngine({ columns: { colors } }).buildScene();
    const shifted = surfaceEngine({ columns: { colors, offset: 1 } }).buildScene();
    assert.equal(shifted.surface[0].color, plain.surface[1].color);
    assert.notEqual(shifted.surface[0].color, plain.surface[0].color);
});

test('repeat day colors keep a weekday, continuous day colors do not', () => {
    const colors = ['#aaa', '#bbb'];
    // May 4 and May 11 are both Mondays. A 2-color continuous cycle flips,
    // because seven days is odd; repeat restarts each week so Monday stays put.
    const repeated = surfaceEngine({
        columns: { unit: 'day', align: 'repeat', colors }
    }, { firstDayOfWeek: 1 }).buildScene().surface;
    const continuous = surfaceEngine({
        columns: { unit: 'day', align: 'continuous', colors }
    }).buildScene().surface;

    assert.equal(repeated[0].color, repeated[7].color);
    assert.notEqual(continuous[0].color, continuous[7].color);
});

test('week stripes are one color per week', () => {
    const scene = surfaceEngine({
        columns: { unit: 'week', colors: ['#aaa', '#bbb'] }
    }, { firstDayOfWeek: 1 }).buildScene();
    const stripes = scene.surface;
    assert.ok(stripes.length >= 2);
    assert.equal(stripes[0].width, 7 * 24 * 4);
    assert.notEqual(stripes[0].color, stripes[1].color);
});

test('repeat hour span of 8 paints three shifts', () => {
    const colors = ['#111', '#222', '#333'];
    const stripes = surfaceEngine({
        columns: { unit: 'hour', align: 'repeat', span: 8, colors }
    }, { pph: 10 }).buildScene().surface;

    assert.equal(stripes[0].width, 80);
    assert.equal(stripes[1].width, 80);
    assert.deepEqual(stripes.slice(0, 3).map(s => s.color), colors);
});

test('hour stripes thinner than a pixel are not drawn', () => {
    const scene = surfaceEngine({
        columns: { unit: 'hour', colors: ['#111', '#222'] }
    }, { pph: 0.5 }).buildScene();
    assert.equal(scene.surface.length, 0);
});

test('row stripes alternate and a resource background wins', () => {
    const engine = surfaceEngine({
        rows: { colors: ['#111', '#222'] }
    });
    engine.resources[0].background = '#abc';
    const stripes = engine.buildScene().surface;

    assert.equal(stripes.length, 2);
    assert.equal(stripes[0].color, '#abc');
    assert.equal(stripes[1].color, '#222');
    assert.equal(stripes[0].height, 40);
    assert.equal(stripes[0].width, 1050);
});

test('resourceColors fills a row that has no background', () => {
    const scene = surfaceEngine({
        resourceColors: { r1: '#0f0' },
        rows: { colors: ['#111', '#222'] }
    }).buildScene();
    assert.equal(scene.surface[0].color, '#111');
    assert.equal(scene.surface[1].color, '#0f0');
});

test('row span groups consecutive rows onto one color', () => {
    const engine = surfaceEngine({
        rows: { colors: ['#111', '#222'], span: 2 }
    });
    engine.resources.push({ id: 'r2', name: 'R2' }, { id: 'r3', name: 'R3' });
    engine._rebuildResourceStructure();
    const colors = engine.buildScene().surface.map(s => s.color);
    assert.deepEqual(colors, ['#111', '#111', '#222', '#222']);
});

test('columns paint over rows unless rows are on top', () => {
    const over = surfaceEngine({
        columns: { colors: ['#aaa', '#bbb'] },
        rows: { colors: ['#111', '#222'] }
    }).buildScene().surface;
    assert.ok(over.at(-1).height > 400, 'the last pass is the full-height columns');
    assert.ok(over.some(r => r.height === 40));

    const under = surfaceEngine({
        columns: { colors: ['#aaa', '#bbb'] },
        rows: { colors: ['#111', '#222'] },
        combine: 'rowsontop'
    }).buildScene().surface;
    assert.equal(under.at(-1).height, 40);
    assert.ok(under.some(r => r.height > 400));
});

test('checker colors a cell from the day index and the row index', () => {
    const colors = ['#aaa', '#bbb'];
    const cells = surfaceEngine({
        columns: { colors },
        combine: 'checker'
    }, { pph: 20 }).buildScene().surface;

    const column = cells.filter(c => c.x === cells[0].x);
    assert.equal(column.length, 2);
    assert.notEqual(column[0].color, column[1].color);
    assert.equal(column[0].height, 40);
    assert.equal(column[0].color, cells[0].color);
    // The date-row tint is the column color, which matches row 0.
    assert.ok(cells.every(c => c.height === 40));
});

test('a resource background stays a solid row inside a checker', () => {
    const engine = surfaceEngine({
        columns: { colors: ['#aaa', '#bbb'] },
        combine: 'checker'
    }, { pph: 20 });
    engine.resources[0].background = '#abc';
    const cells = engine.buildScene().surface;
    const solid = cells.find(c => c.color === '#abc');
    assert.ok(solid);
    assert.equal(solid.width, 1050);
    assert.ok(cells.some(c => c.y > solid.y && c.width < 600));
});

test('a band with a resource id paints only that row', () => {
    const scene = surfaceEngine({
        bands: [
            { start: START, end: START + 2 * HOUR, color: '#f00' },
            { start: START, end: START + 2 * HOUR, color: '#0f0', resourceId: 'r1' },
            { start: START, end: START + HOUR, color: '#00f', resourceId: 'missing' }
        ]
    }, { pph: 40 }).buildScene();

    assert.equal(scene.surface.length, 2);
    assert.equal(scene.surface[0].color, '#f00');
    assert.equal(scene.surface[0].height, 540);
    assert.equal(scene.surface[0].width, 80);
    assert.equal(scene.surface[1].color, '#0f0');
    assert.equal(scene.surface[1].height, 40);
    assert.equal(scene.surface[1].y, 100);
});

test('shade flags tint the date row and the resource column', () => {
    const scene = surfaceEngine({
        columns: { colors: ['#aaa', '#bbb'] },
        rows: { colors: ['#111', '#222'] },
        shadeTimeAxis: true,
        shadeResourceAxis: true
    }).buildScene();

    assert.equal(scene.surfaceTimeAxis.length, scene.surface.filter(r => r.height > 400).length);
    assert.equal(scene.surfaceTimeAxis[0].y, 0);
    assert.equal(scene.surfaceTimeAxis[0].height, 22);
    assert.equal(scene.surfaceTimeAxis[0].color, scene.surface.find(r => r.height > 400).color);
    assert.equal(scene.surfaceResourceAxis.length, 2);
    assert.deepEqual(scene.surfaceResourceAxis.map(r => r.color), ['#111', '#222']);
    assert.equal(scene.surfaceResourceAxis[0].width, 150);
});

test('stripes tint the rows under the date row once its periods are coarser than them', () => {
    // At half a pixel an hour the date row marks weeks (Monday-first). Week
    // stripes starting on Monday still line up with it and tint it; day stripes
    // would split its weeks between its separators, so they tint the rows under it.
    const shaded = (unit) => {
        const engine = surfaceEngine({ columns: { unit, colors: ['#aaa', '#bbb'] }, shadeTimeAxis: true },
            { pph: 0.5, hours: 24 * 120, firstDayOfWeek: 1 });
        const scene = engine.buildScene();
        assert.ok(scene.surfaceTimeAxis.length >= 2, `${unit}: tinted`);
        return { scene, rect: scene.surfaceTimeAxis[0] };
    };

    const weeks = shaded('week');
    const weekStarts = weeks.scene.days.filter(d => d.sepTs != null);
    assert.ok(weekStarts.length >= 2);
    assert.equal(weekStarts[1].sepTs - weekStarts[0].sepTs, 7 * 24 * HOUR, 'the date row marks weeks');
    assert.equal(weeks.rect.y, 0);
    assert.equal(weeks.rect.height, 22);

    const days = shaded('day');
    assert.equal(days.rect.y, 22);
    assert.equal(days.rect.height, days.scene.viewport.axisHeight - 22);
});

test('clearing the surface drops the previous frame\'s rects', () => {
    const engine = surfaceEngine({
        columns: { colors: ['#111', '#222'] },
        shadeTimeAxis: true
    });
    assert.ok(engine.buildScene().surface.length > 0);
    engine.config.surface = null;
    const scene = engine.buildScene();
    assert.equal(scene.surface.length, 0);
    assert.equal(scene.surfaceTimeAxis.length, 0);
    assert.equal(scene.surfaceResourceAxis.length, 0);
});

test('day boundary lines are colored and the other hour lines are not', () => {
    const colors = ['#15a', '#888'];
    const engine = surfaceEngine(null, { pph: 40, hours: 48 });
    engine.config.axisLines = {
        vertical: { unit: 'day', colors },
        boundariesOnly: true
    };
    const scene = engine.buildScene();

    const midnight = scene.gridV.filter(line => line.color);
    const plain = scene.gridV.filter(line => line.color == null);
    assert.ok(midnight.length >= 1);
    assert.ok(plain.length >= 1, 'hour lines between midnights keep the grid color');
    assert.notEqual(midnight[0].color, plain[0] && plain[0].color);
    const ordinal = dayOrdinal(2026, 5, 4);
    assert.equal(midnight[0].color, colors[((ordinal % 2) + 2) % 2]);
    const seps = scene.days.filter(day => day.sepX != null);
    assert.ok(seps.every(day => day.sepColor));
    assert.equal(seps[0].sepColor, midnight[0].color);
});

test('every vertical line takes the color of the day it sits in', () => {
    const engine = surfaceEngine(null, { pph: 40, hours: 48 });
    engine.config.axisLines = { vertical: { unit: 'day', colors: ['#15a', '#888'] } };
    const scene = engine.buildScene();
    assert.ok(scene.gridV.length > 2);
    assert.ok(scene.gridV.every(line => line.color));
    assert.notEqual(scene.gridV[0].color, scene.gridV[scene.gridV.length - 1].color);
});

test('row lines alternate and a resource line color wins', () => {
    const engine = surfaceEngine(null);
    engine.config.axisLines = { horizontal: { colors: ['#111', '#222'] } };
    engine.resources[0].lineColor = '#abc';
    const scene = engine.buildScene();
    const tops = scene.gridH.filter(line => line.rowIndex === 0 || line.rowIndex === 1);
    assert.equal(tops.find(line => line.rowIndex === 0).color, '#abc');
    assert.equal(tops.find(line => line.rowIndex === 1).color, '#222');
    assert.equal(scene.resourceAxisLines.length, scene.gridH.filter(line => line.color).length);
    assert.equal(scene.resourceAxisLines[0].color, '#abc');
});

test('weekend wash still builds when a surface is set', () => {
    const engine = surfaceEngine({ columns: { colors: ['#aaa', '#bbb'] } });
    engine.config.nonWorkingDays = [0, 6];
    const scene = engine.buildScene();
    assert.ok(scene.surface.length > 0);
    assert.ok(scene.nonWorking.length >= 1);
});

const CanvasRenderer = await loadCanvasRenderer();

test('the canvas renderer draws the names and the hour labels as the scene fits them', () => {
    const built = makeSceneEngine([]).buildScene();
    const tick = { ts: START, labelY: 40 };
    const row = { leftPad: 8, collapsed: false, nameWidth: 138, rightToLeft: false, shortened: true };
    const scene = {
        ...built,
        days: [],
        hourTicks: [{ ...tick, x: 150, label: 'held', labelX: 171 }, { ...tick, x: 400, label: null, labelX: 400 }],
        utcTicks: [{ ...tick, x: 1200, label: 'utc', labelX: 1185 }, { ...tick, x: 500, label: null, labelX: 500 }],
        viewport: { ...built.viewport, utcRowY: 41 },
        resourceRows: [
            { ...row, midY: 80, hasChildren: true, name: 'A long group', drawnName: 'A long…' },
            { ...row, midY: 120, hasChildren: false, name: 'A long leaf', drawnName: 'A long l…' }
        ]
    };

    // A context that takes every call and property, and keeps the texts drawn.
    const texts = [];
    const ctx = new Proxy({ fillText: (text, x) => texts.push([text, x]) }, {
        get: (target, key) => key in target ? target[key] : () => { }
    });
    withFakeDocument(() => {
        const create = globalThis.document.createElement;
        globalThis.document.createElement = (tag) => Object.assign(create(tag), { getContext: () => ctx });
        const host = { requestRender() { }, paintNow() { }, getImage() { return null; } };
        const renderer = new CanvasRenderer(new FakeElement('div'), host);
        renderer.resize(scene.viewport.width, scene.viewport.height);
        renderer.render(scene);
        renderer.dispose();
    });
    assert.deepEqual(texts, [
        ['held', 171], ['utc', 1185],
        ['▼', 8], ['A long…', 8 + built.config.resourceChevronGap], ['A long l…', 8]
    ]);
});
