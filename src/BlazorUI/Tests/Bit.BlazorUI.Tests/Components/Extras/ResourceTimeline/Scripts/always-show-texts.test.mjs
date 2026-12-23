// What alwaysShowBarTexts asks of the rest of the engine. Its texts count at
// every zoom, so zooming out makes rows high and clusters as long as the row,
// where they used to stay one bar high: hit testing, scrolling to a bar, the
// names of the rows, the +N markers, the edit preview and the anchor of a zoom
// all have to hold up in rows higher than the view. And its texts are never
// left out, so the ones of a bar have to clear each other, the bar's icons and
// the edge of the view on their own.

import test from 'node:test';
import assert from 'node:assert/strict';

import { makeBareEngine, rng } from './helpers/engine-fixture.mjs';

const HOUR = 3600000;
const START = Date.parse('2026-05-04T00:00:00Z');
const CHAR = 7; // the fixture's width of every character
const GAP = 3;  // and its label gap

const at = (hours) => START + hours * HOUR;

function bar(id, from, to, texts = null, extra = {}) {
    const alloc = { id, resourceId: 'r0', startTime: at(from), endTime: at(to), ...extra };
    if (texts) {
        alloc.texts = {};
        for (const [key, value] of Object.entries(texts)) alloc.texts[key] = typeof value === 'string' ? { text: value } : value;
    }
    return alloc;
}

// The bars area is x 150-1200 and y 60-600 unless the view is given.
function make(allocations, { config = {}, pph = 40, hours = 48, rows = 1, width = 1200, height = 600 } = {}) {
    const engine = makeBareEngine({ config: { timeZone: 'UTC', alwaysShowBarTexts: true, ...config } });
    engine._rebuildDateFormatters();
    engine._getImage = () => ({ complete: true, naturalWidth: 16, naturalHeight: 16 });
    engine.resources = Array.from({ length: rows }, (_, i) => ({ id: 'r' + i, name: 'Resource ' + i }));
    engine._rebuildResourceStructure();
    engine.timeRange = { start: START, end: at(hours) };
    engine.allocations = allocations.slice().sort((a, b) => a.startTime - b.startTime);
    engine._viewportW = width;
    engine._viewportH = height;
    engine._visibleWidth = width - 150;
    engine._pixelsPerHour = pph;
    engine._pixelsPerMs = pph / HOUR;
    engine._virtualScrollMaxX = Math.max(0, hours * pph - (width - 150));
    engine._indexAllocations();
    engine.render = () => { };
    engine._syncAxisSplitterChrome = () => { };
    // What of _relayout these paths need: the scale, the lanes, the held row.
    engine._relayout = function () {
        if (this._userPixelsPerHour) {
            this._pixelsPerHour = this._userPixelsPerHour;
            this._pixelsPerMs = this._pixelsPerHour / HOUR;
        }
        this._syncLanesToScale();
        this._applyPendingRowAnchor?.();
    };
    scrollTo(engine, 0);
    return engine;
}

function scrollTo(engine, x) {
    engine.scrollX = x;
    engine.visibleTimeRange = engine.calculateVisibleTimeRange();
}

// Two flights a day, each with a name above it and its times beside it.
function flights(days, resourceId = 'r0', perDay = 2) {
    const out = [];
    for (let day = 0; day < days; day++) {
        for (let i = 0; i < perDay; i++) {
            const from = 24 * day + 6 + i * 16 / perDay;
            out.push(bar(`${resourceId}-${day}-${i}`, from, from + 3, { topCenter: 'LH400', start: '06:00', end: '09:00' }, { resourceId }));
        }
    }
    return out;
}

const span = (l) => {
    const width = l.text.length * CHAR;
    const left = l.x - (l.align === 'left' ? 0 : l.align === 'right' ? width : width / 2);
    return [left, left + width];
};
const label = (node, text) => node.labels.find(l => l.text === text);
const lanes = (engine) => new Map(engine.allocations.map(a => [a.id, engine._laneInfo.get(a).lane]));

// ---- sections ----

test('a section with an icon and no text is drawn at any width', () => {
    for (const pph of [1, 6, 40]) {
        const engine = make([bar('a', 10, 20, null, { height: 20, sections: [{ startTime: at(12), endTime: at(12.5), icon: 'i.png' }] })], { pph });
        const [node] = engine.buildScene().bars;
        assert.equal(node.labels, null);
    }
});

test('a cut off section text that opens right to left shows its beginning, at its right end', () => {
    const cut = (text) => {
        const engine = make([bar('a', 10, 11, null, { height: 20, sections: [{ text }] })]);
        const [l] = engine.buildScene().bars[0].labels;
        assert.ok(text.length * CHAR > l.clip.width, 'the text has to be cut off');
        return { from: l.x, clipLeft: l.clip.x, clipRight: l.clip.x + l.clip.width, align: l.align };
    };
    const persian = cut('پیاده شدن'); // 9 letters
    assert.equal(persian.align, 'left');
    assert.equal(persian.from + 9 * CHAR, persian.clipRight);
    // Digits, spaces and punctuation belong to the opening up to a Latin letter.
    const flight = cut('پرواز 123 (LH)'); // 'پرواز 123' is 9 long
    assert.equal(flight.from + 9 * CHAR, flight.clipRight);
    // An opening that fits starts at the left edge, like a text that opens left to right.
    for (const text of ['شدن Boarding', 'Deboarding شدن', '12 پیاده شدن']) assert.equal(cut(text).from, cut(text).clipLeft);
});

test('an icon inside the bar gives way to a section text drawn cut off', () => {
    const icons = [{ source: 'i.png', position: 'start', inside: true }, { source: 'j.png', position: 'end', inside: true }];
    const draw = (text) => make([bar('a', 10, 12, null, {
        height: 20, icons, sections: [{ endPercent: 50, text }]
    })]).buildScene().bars[0];
    const sources = (node) => (node.icons || []).map(i => i.source);
    assert.deepEqual(sources(draw('Deboarding')), ['j.png'], 'the one over the section is left out');
    assert.deepEqual(sources(draw('D')), ['i.png', 'j.png']);
});

// ---- texts and icons of one bar ----

test('the texts beside the center one clear the icons at the ends of the bar', () => {
    const texts = { topStart: '08:00', topCenter: 'KL1234', topEnd: '09:00', bottomStart: 'A', bottomEnd: 'B', start: 'S', end: 'E' };
    const icons = [{ source: 'i.png', position: 'start', size: 24 }, { source: 'j.png', position: 'end', size: 24 }];
    const [node] = make([bar('a', 10, 11, texts, { icons })]).buildScene().bars;
    assert.equal(node.icons.length, 2);
    for (const l of node.labels) {
        if (l.text === 'KL1234') continue; // centered on the bar, whatever is beside it
        const [left, right] = span(l);
        for (const icon of node.icons) {
            assert.ok(right <= icon.x || left >= icon.x + icon.width, `${l.text} at ${left}-${right} over the icon at ${icon.x}`);
        }
    }
});

// The box of a label less the blank leading of its line: left, right, top, bottom.
function glyphBox(engine, l) {
    const { lineHeight, fontSize } = engine._labelMetrics();
    const pad = (lineHeight - fontSize) / 2;
    const top = l.y - (l.baseline === 'top' ? 0 : l.baseline === 'middle' ? lineHeight / 2 : lineHeight);
    return [...span(l), top + pad, top + lineHeight - pad];
}

const iconBox = (i) => [i.x, i.x + i.width, i.y, i.y + i.height];
const overlap = (p, q) => p[0] < q[1] - 0.5 && q[0] < p[1] - 0.5 && p[2] < q[3] - 0.5 && q[2] < p[3] - 0.5;

test('the top and bottom texts clear the icons drawn on the bar where they are higher than it', () => {
    const texts = { topCenter: 'KL1234', bottomCenter: 'D-ABYT' };
    const cases = [
        [{ source: 'i.png', position: 'center', size: 24 }],
        [{ source: 'i.png', position: 'above', inside: true }, { source: 'j.png', position: 'above', inside: true }],
        [{ source: 'i.png', position: 'below', inside: true }],
        [{ source: 'i.png', position: 'start', inside: true, size: 24 }]
    ];
    for (const icons of cases) {
        const engine = make([bar('a', 10, 11, texts, { icons }), bar('b', 10, 11, texts, { icons })]);
        const nodes = engine.buildScene().bars;
        const boxes = nodes.flatMap(n => n.icons.map(iconBox));
        assert.equal(boxes.length, 2 * icons.length);
        for (const l of nodes.flatMap(n => n.labels)) {
            for (const box of boxes) assert.ok(!overlap(glyphBox(engine, l), box), `${l.text} over an icon of ${JSON.stringify(icons)}`);
        }
    }
    // An icon no higher than its bar moves nothing.
    const [node] = make([bar('a', 10, 11, texts, { height: 30, icons: cases[0] })]).buildScene().bars;
    assert.equal(label(node, 'KL1234').y, node.y - GAP);
    assert.equal(label(node, 'D-ABYT').y, node.y + 30 + GAP);
});

test('switching alwaysShowBarTexts redoes the clearance for the icons on the bars', () => {
    const icons = [{ source: 'i.png', position: 'center', size: 24 }];
    const engine = make([bar('a', 10, 11, { topCenter: 'A' }, { icons }), bar('b', 10, 11, { topCenter: 'B' }, { icons })],
        { config: { stackOnLabelCollision: false } });
    const apart = () => {
        const [a, b] = engine.buildScene().bars;
        return Math.abs(b.y - a.y);
    };
    const on = apart();
    engine.setOptions({ alwaysShowBarTexts: false });
    assert.ok(apart() < on);
    engine.setOptions({ alwaysShowBarTexts: true });
    assert.equal(apart(), on);
});

test('the texts of a bar clear each other and its icons whatever the shape of the images', () => {
    const texts = { topStart: '08:00', topCenter: 'KL1234', topEnd: '09:00', bottomStart: 'Crew', bottomCenter: 'D-ABYT', bottomEnd: 'Ready', start: 'LAX', end: 'JFK' };
    const icons = ['start', 'end', 'above', 'below', 'center'].map(position => ({ source: position, position, size: position === 'start' || position === 'end' ? 40 : 24 }));
    const images = {
        wide: { complete: true, naturalWidth: 80, naturalHeight: 10 },
        tall: { complete: true, naturalWidth: 10, naturalHeight: 80 },
        square: { complete: true, naturalWidth: 16, naturalHeight: 16 },
        loading: { complete: false, naturalWidth: 0, naturalHeight: 0 }
    };
    for (const beside of Object.keys(images)) {
        for (const over of Object.keys(images)) {
            const engine = make([bar('a', 10, 11, texts, { icons })]);
            engine._getImage = (source) => images[source === 'start' || source === 'end' ? beside : over];
            const [node] = engine.buildScene().bars;
            const what = `${beside} images beside the bar, ${over} ones over it`;
            const boxes = node.labels.map(l => glyphBox(engine, l));
            const sides = (node.icons || []).filter(i => i.source === 'start' || i.source === 'end').map(iconBox);
            const others = (node.icons || []).filter(i => i.source !== 'start' && i.source !== 'end').map(iconBox);
            node.labels.forEach((l, i) => {
                for (let j = i + 1; j < boxes.length; j++) assert.ok(!overlap(boxes[i], boxes[j]), `${l.text} over ${node.labels[j].text}: ${what}`);
                for (const box of others) assert.ok(!overlap(boxes[i], box), `${l.text} over an icon: ${what}`);
                if (l.align === 'center') return; // centered on the bar, whatever is beside it
                for (const box of sides) assert.ok(!overlap(boxes[i], box), `${l.text} over an icon beside the bar: ${what}`);
            });
            // The lanes have claimed all of it, whatever the images turn out to be.
            const [alloc] = engine.allocations;
            const claim = engine._paintedSpan(alloc, engine._pixelsPerMs, { lead: 0, trail: 0 }, engine._edgeLabelState(alloc));
            assert.ok(Math.min(...boxes.map(b => b[0])) >= node.x - claim.lead * engine._pixelsPerMs - 0.01, `lead: ${what}`);
            assert.ok(Math.max(...boxes.map(b => b[1])) <= node.x + node.width + claim.trail * engine._pixelsPerMs + 0.01, `trail: ${what}`);
        }
    }
});

test('the End text starts past a bar widened by minBarWidth, and the lanes count it from there', () => {
    const engine = make([bar('a', 10, 10.1, { end: 'AMS' }), bar('b', 10.9, 11, null)], { config: { minBarWidth: 20 } });
    const [a] = engine.buildScene().bars;
    assert.equal(a.width, 20);
    assert.equal(span(label(a, 'AMS'))[0], a.x + 20 + GAP);
    assert.notEqual(engine._laneInfo.get(engine.allocations[0]).lane, engine._laneInfo.get(engine.allocations[1]).lane);
});

test('the offsets of a text move no bar', () => {
    const build = (offset) => make([
        bar('a', 10, 12, { end: { text: 'AMS', ...offset }, topStart: { text: 'KL1', ...offset } }),
        bar('b', 13.1, 14, { topCenter: 'KL2' })
    ]);
    const plain = build({});
    assert.deepEqual([...lanes(plain).values()], [0, 0]);
    for (const offset of [{ offsetX: 8 }, { offsetX: 200 }, { offsetX: -60 }, { offsetY: 30 }]) {
        const engine = build(offset);
        assert.deepEqual([...lanes(engine).values()], [0, 0], JSON.stringify(offset));
        assert.equal(engine._rowHeight(0), plain._rowHeight(0));
        assert.equal(label(engine.buildScene().bars[0], 'AMS').x, label(plain.buildScene().bars[0], 'AMS').x + (offset.offsetX || 0));
    }
});

test('a lane is as high as its default bars when a shorter one shares it', () => {
    const engine = make([
        bar('low', 1, 3, null, { height: 4 }), bar('plain', 4, 8), bar('other', 5, 7)
    ], { config: { barHeight: 20, stackOnLabelCollision: false } });
    // One cluster: a long bar over all three holds a lane of its own.
    engine.allocations.unshift(bar('long', 0, 10));
    engine._indexAllocations();
    const nodes = engine.buildScene().bars;
    for (const a of nodes) {
        for (const b of nodes) {
            if (a === b || a.x >= b.x + b.width || b.x >= a.x + a.width) continue;
            assert.ok(a.y >= b.y + b.height || b.y >= a.y + a.height, `${a.id} over ${b.id}`);
        }
    }
});

// ---- stickyBarLabels ----

test('stickyBarLabels keeps every text of a bar in view and apart as far as the visible part allows', () => {
    const cases = [
        { topStart: 'D-ABYT', topCenter: 'Heavy maintenance' },
        { topStart: 'D-ABYT', topCenter: 'Heavy maintenance', topEnd: '16:00' },
        { topStart: 'Amsterdam Schiphol', bottomEnd: 'Boarding 10:45' },
        { topStart: 'TS', topCenter: 'Name', bottomStart: 'Bottom start', bottomCenter: 'Below', bottomEnd: 'BE' }
    ];
    for (const texts of cases) {
        const engine = make([bar('a', 30, 82, texts)], { hours: 120, config: { stickyBarLabels: true } });
        const lineWidth = (prefix) => {
            const line = Object.entries(texts).filter(([key]) => key.startsWith(prefix));
            return line.reduce((sum, [, t]) => sum + t.length * CHAR + GAP, -GAP);
        };
        for (let x = 0; x <= 3400; x += 7) {
            scrollTo(engine, x);
            const node = engine.buildScene().bars[0];
            if (!node) continue;
            const visible = Math.min(1200, node.x + node.width) - Math.max(150, node.x);
            for (const [prefix, baseline] of [['top', 'bottom'], ['bottom', 'top']]) {
                const spans = node.labels.filter(l => l.baseline === baseline).map(l => [...span(l), l.text]).sort((p, q) => p[0] - q[0]);
                for (let i = 1; i < spans.length; i++) {
                    assert.ok(spans[i][0] >= spans[i - 1][1] - 0.5, `${spans[i - 1][2]} over ${spans[i][2]} at ${x}`);
                }
                if (visible < lineWidth(prefix) + 2 * GAP) continue;
                for (const [left, right, text] of spans) {
                    assert.ok(left >= 149.5 && right <= 1200.5, `${text} at ${left}-${right}, ${visible}px of the bar in view`);
                }
            }
        }
    }
});

test('stickyBarLabels holds the center icons in view whatever the texts', () => {
    const icons = [{ source: 'i.png', position: 'center' }];
    const texts = { topStart: 'Amsterdam', topCenter: 'Heavy maintenance', topEnd: 'Frankfurt' };
    const draw = (x, t) => {
        const engine = make([bar('a', 5, 20, t, { icons })], { config: { stickyBarLabels: true } });
        scrollTo(engine, x);
        return engine.buildScene().bars[0].icons[0].x;
    };
    for (let x = 0; x < 780; x += 20) assert.equal(draw(x, texts), draw(x, null), `at ${x}`);
});

test('stickyBarLabels leaves a text on its bar when the center one has slid aside for it', () => {
    const engine = make([bar('a', 10, 14, { topStart: 'Amsterdam Schiphol', topCenter: 'KL' })], { config: { stickyBarLabels: true } });
    const [node] = engine.buildScene().bars;
    assert.equal(label(node, 'Amsterdam Schiphol').x, node.x);
    assert.ok(span(label(node, 'KL'))[0] >= node.x + 18 * CHAR + GAP - 0.5);
});

// ---- the edge of the view ----

test('the texts and icons beside a bar stay while they are in view, and go with it after', () => {
    const texts = { start: 'Frankfurt', end: 'Amsterdam' }; // 63px each
    for (const config of [{}, { alwaysShowBarTexts: false }, { stackOnLabelCollision: false }]) {
        // From x 550 to 630.
        const engine = make([bar('a', 10, 12, texts)], { config, hours: 96, width: 350 });
        const drawn = (x) => {
            scrollTo(engine, x);
            return engine.buildScene().bars.length;
        };
        assert.equal(drawn(480 + 60), 1, 'the End text is still in view');
        assert.equal(drawn(480 + 70), 0);
        assert.equal(drawn(400 - 200 - 60), 1, 'the Start text already is');
        assert.equal(drawn(400 - 200 - 70), 0);
    }
});

// ---- high rows ----

test('empty space of a high row hits no bar', () => {
    const engine = make(flights(14), { pph: 3, hours: 14 * 24 });
    assert.ok(engine._rowHeight(0) > 80);
    let hits = 0;
    for (let y = 61; y < 60 + engine._rowHeight(0); y += 4) {
        for (let x = 151; x < 1150; x += 5) {
            const hit = engine._barAt(x, y);
            if (!hit) continue;
            hits++;
            const band = engine._barContentBand(hit.alloc, 0);
            const away = Math.max(60 + band.top - y, y - 60 - band.bottom, 0);
            assert.ok(away <= engine.config.resourceHeight / 2, `${away}px away`);
        }
    }
    assert.ok(hits > 0);
    // An ordinary row is hit over its whole height.
    const plain = make([bar('a', 10, 12)]);
    for (const y of [61, 80, 99]) assert.equal(plain._barAt(590, y).alloc.id, 'a');
});

test('the name of a row stays in view as long as the row does', () => {
    const engine = make([...flights(30, 'r0', 6), ...flights(30, 'r1')], { pph: 1, hours: 30 * 24, rows: 3 });
    const height = engine._rowHeight(0);
    assert.ok(height > 540, 'higher than the view');
    for (let y = 0; y < height; y += 9) {
        engine.scrollY = y;
        const row = engine.buildScene().resourceRows.find(r => r.name === 'Resource 0');
        const bottom = 60 + height - y;
        assert.ok(row, `at ${y}`);
        assert.ok(row.midY <= 600 - 10 && row.midY >= Math.min(60 + 10, bottom - 10), `${row.midY} at ${y}`);
    }
    engine.scrollY = height;
    assert.ok(!engine.buildScene().resourceRows.some(r => r.name === 'Resource 0'));
    // A row wholly in view keeps its name at its middle.
    engine.scrollY = 0;
    const small = make([], { rows: 2 }).buildScene().resourceRows;
    assert.deepEqual(small.map(r => r.midY), [80, 120]);
});

test('scrolling to a bar of a row higher than the view shows the bar', () => {
    const engine = make(flights(28, 'r0', 7), { pph: 1.5, hours: 28 * 24, height: 352 });
    engine.wrapper = { scrollLeft: 0, scrollTop: 0, scrollHeight: 60 + engine._totalRowsHeight(), clientHeight: 352 };
    engine._notifyViewIfChanged = () => { };
    assert.ok(engine._rowHeight(0) > 292);
    const inView = (alloc) => {
        const band = engine._barContentBand(alloc, 0);
        return band.top >= engine.scrollY && band.bottom <= engine.scrollY + 292;
    };
    for (const alloc of engine.allocations) {
        assert.equal(engine.scrollToAllocation(alloc.id), true);
        assert.ok(inView(alloc), alloc.id);
        // Already in view: asking again moves nothing.
        const y = engine.scrollY;
        engine.scrollToAllocation(alloc.id);
        assert.equal(engine.scrollY, y);
    }
    engine._focusResource = 0;
    for (const alloc of engine.allocations) {
        engine._focusAlloc = alloc;
        engine._scrollFocusIntoView();
        assert.ok(inView(alloc), alloc.id);
    }
});

test('a zoom and an options change keep the row at the top of the view', () => {
    const rows = 60;
    const allocations = Array.from({ length: rows }, (_, r) => flights(28, 'r' + r)).flat();
    const top = (engine) => engine._rowIndexAtContentY(engine.scrollY);
    const engine = make(allocations, { pph: 1.5, hours: 28 * 24, rows });
    engine._notifyViewIfChanged = () => { };
    const high = engine._rowHeight(20);
    engine.scrollY = engine._rowContentTop(20) + high * 0.6;

    engine.setPixelsPerHour(45);
    assert.ok(engine._rowHeight(20) < high * 0.6, 'the row is lower than the old offset into it');
    assert.equal(top(engine), 20);
    engine.setPixelsPerHour(1.5);
    assert.equal(top(engine), 20);

    engine.setOptions({ alwaysShowBarTexts: false });
    assert.equal(top(engine), 20);
    engine.setOptions({ alwaysShowBarTexts: true });
    assert.equal(top(engine), 20);

    // A change that leaves the rows alone does not write the scroll position.
    let writes = 0;
    engine._setScrollY = () => { writes++; };
    engine.setOptions({ showTooltips: false });
    assert.equal(writes, 0);
});

test('a row held for a hidden timeline does not undo a scroll made before it is shown', () => {
    const rows = 60;
    const engine = make(Array.from({ length: rows }, (_, r) => flights(28, 'r' + r)).flat(), { pph: 1.5, hours: 28 * 24, rows });
    const layout = engine._relayout;
    const show = (scroll) => {
        engine.config.alwaysShowBarTexts = true;
        engine._reassignAllLanes();
        engine._recomputeRowMetrics();
        engine.scrollY = engine._rowContentTop(20) + 10;
        engine._relayout = () => { }; // hidden: no layout happens
        engine.setOptions({ alwaysShowBarTexts: false });
        if (scroll) engine._setScrollY(engine._rowContentTop(40));
        engine._relayout = layout;
        engine._relayout();
        return engine._rowIndexAtContentY(engine.scrollY);
    };
    assert.equal(show(false), 20);
    assert.equal(show(true), 40);
});

test('the preview of a bar drawn or moved to another row follows the pointer in a high row', () => {
    const engine = make([...flights(14), bar('x', 5, 9, null, { resourceId: 'r1' })], { pph: 3, hours: 14 * 24, rows: 2 });
    const height = engine._rowHeight(0);
    assert.ok(height > 80);
    const alloc = engine.allocations.find(a => a.id === 'x');
    const preview = (mode, y) => {
        engine.edit = {
            mode, alloc, origStart: alloc.startTime, origEnd: alloc.endTime, origResourceIndex: mode === 'create' ? 0 : 1,
            previewResourceIndex: mode === 'create' ? 0 : 1, previewStart: alloc.startTime, previewEnd: alloc.endTime, grabX: 0
        };
        engine.config.allowResourceChange = true;
        engine._applyEditPreview({ x: 60, y }, y + 60);
        const { ghost } = engine.buildScene();
        return ghost.y + ghost.height / 2 - 60;
    };
    for (const mode of ['create', 'move']) {
        for (let y = 2; y < height; y += 11) {
            const center = preview(mode, y);
            assert.ok(center >= 20 && center <= height - 20, 'inside the row, clear of its edges');
            assert.ok(Math.abs(center - y) <= 20, `${mode}: ${center} for a pointer at ${y}`);
        }
    }
    // A row of one bar keeps it at its middle.
    const plain = make([bar('x', 5, 9)], { rows: 2 });
    plain.config.allowResourceChange = true;
    const [x] = plain.allocations;
    plain.edit = {
        mode: 'move', alloc: x, origStart: x.startTime, origEnd: x.endTime, origResourceIndex: 0,
        previewResourceIndex: 0, previewStart: x.startTime, previewEnd: x.endTime, grabX: 0
    };
    plain._applyEditPreview({ x: 0, y: 77 }, 137);
    const { ghost } = plain.buildScene();
    assert.equal(ghost.y + ghost.height / 2, 60 + 40 + 20);
});

// ---- maxStackLanes ----

test('a cluster wider than the view shows its +N marker wherever it is scrolled to', () => {
    const engine = make(flights(14), { pph: 3, hours: 14 * 24, width: 900, config: { maxStackLanes: 1 } });
    const hidden = engine.allocations.filter(a => engine._isOverflow(a));
    assert.ok(hidden.length > 5);
    for (let x = 0; x <= engine._virtualScrollMaxX; x += 3) {
        scrollTo(engine, x);
        const { overflow } = engine.buildScene();
        assert.ok(overflow.length > 0, `at ${x}`);
        for (const m of overflow) {
            assert.ok(m.x >= 150);
            assert.ok(m.width >= m.text.length * CHAR + 6);
        }
    }
});

test('the +N marker covers no bar or text of the clusters around it', () => {
    const rand = rng(7);
    for (let round = 0; round < 60; round++) {
        const allocations = Array.from({ length: 40 }, (_, i) => {
            const from = rand() * 90;
            return bar('b' + i, from, from + 0.5 + rand() * 3, rand() < 0.5 ? { topCenter: 'LH1' } : { start: '13:30', end: '15:30' });
        });
        const engine = make(allocations, { hours: 100, pph: 10 + rand() * 60, config: { maxStackLanes: 1 + Math.floor(rand() * 2) } });
        // The whole range in view, so that every marker is at the end of its cluster.
        engine._viewportW = 150 + 100 * engine._pixelsPerHour + 200;
        engine._visibleWidth = engine._viewportW - 150;
        scrollTo(engine, 0);
        const scene = engine.buildScene();
        assert.equal(scene.overflow.reduce((n, m) => n + +m.text.slice(1), 0), engine.allocations.filter(a => engine._isOverflow(a)).length);
        for (const m of scene.overflow) {
            for (const node of scene.bars) {
                const boxes = [[node.x, node.x + node.width, node.id], ...(node.labels || []).filter(l => l.baseline === 'middle').map(l => [...span(l), l.text])];
                for (const [left, right, what] of boxes) {
                    assert.ok(right <= m.x + 0.01 || left >= m.x + m.width - 0.01, `${m.text} at ${m.x} over ${what} at ${left}-${right}`);
                }
            }
        }
    }
});

test('a bar hidden behind a +N marker is drawn, and hit, while it has the focus', () => {
    const engine = make(flights(14), { pph: 3, hours: 14 * 24, config: { maxStackLanes: 2 } });
    const hidden = engine.allocations.find(a => engine._isOverflow(a));
    const node = () => engine.buildScene().bars.find(b => b.id === hidden.id);
    assert.equal(node(), undefined);
    engine._focusAlloc = hidden;
    assert.equal(node(), undefined, 'the timeline does not have the focus');
    engine._hasFocus = true;
    assert.ok(node().focusRing);
    assert.equal(node().labels, null);
    assert.equal(engine._barAt(node().x + 1, node().y + 1).alloc, hidden);
});

// ---- on-demand loading ----

test('a newly loaded window leaves the bars already loaded on their lanes', () => {
    for (const maxStackLanes of [0, 3]) {
        const all = flights(60, 'r0', 3);
        const engine = make([], { pph: 3, hours: 60 * 24, config: { maxStackLanes } });
        Object.assign(engine, { _windowed: true, _windowSession: 1, _windowAppliedId: -1, _windowRequestId: 0, _hideTooltip() { }, _notifySelection() { } });
        const load = (id, from, to) => engine.applyAllocationWindow(id,
            all.filter(a => a.endTime > at(from * 24) && a.startTime < at(to * 24)).map(a => ({ ...a })), at(from * 24), at(to * 24), 1);
        load(1, 20, 40);
        for (const [id, from, to] of [[2, 13, 33], [3, 5, 25], [4, 17, 37], [5, 30, 50]]) {
            const before = lanes(engine);
            load(id, from, to);
            const after = lanes(engine);
            let kept = 0;
            for (const [bar, lane] of before) {
                if (lane < 0 || !after.has(bar)) continue;
                kept++;
                assert.equal(after.get(bar), lane, `${bar} in window ${id}`);
            }
            assert.ok(kept > 10);
            // The lanes still hold: no bar claims one another bar is on.
            const ends = [];
            for (const a of engine.allocations) {
                const { lane, overflow, cluster } = engine._laneInfo.get(a);
                if (overflow) continue;
                assert.ok(lane < cluster.laneHeights.length);
                const span = engine._paintedSpan(a, engine._pixelsPerMs, { lead: 0, trail: 0 }, engine._edgeLabelState(a));
                assert.ok(!(ends[lane] > a.startTime - span.lead + 1), `${a.id} on lane ${lane}`);
                ends[lane] = a.endTime + span.trail;
            }
        }
    }
});
