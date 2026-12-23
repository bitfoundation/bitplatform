// The texts of a bar (alloc.texts): one per position - the top and bottom ones
// at the bar's start edge, its center and its end edge, and the start and end
// ones beside it - each in its own color and font and moved by its own offset.
// These lock where each position anchors its label, what a text's style carries
// into the scene, how stickyBarLabels holds the edge-aligned ones in view, the
// room the measurement keeps for them, and which text names the bar.

import test from 'node:test';
import assert from 'node:assert/strict';

import { makeBareEngine } from './helpers/engine-fixture.mjs';

const HOUR = 3600000;
const START = Date.parse('2026-05-04T00:00:00Z');
// 7px per character, 14px in a font of 20px or more (see makeSceneEngine).
const CHAR = 7;

function at(hours) {
    return START + hours * HOUR;
}

// One row, 40px per hour over two days: the bars area is x 150-1200 (the
// fixture's resource column and viewport), the timeline 1920px wide.
function makeSceneEngine(allocations, sticky = false) {
    const engine = makeBareEngine({ config: { stickyBarLabels: sticky } });
    const ctx = {
        font: '',
        measureText: (t) => ({ width: t.length * (/\b(2\d|[3-9]\d)px/.test(ctx.font) ? 2 * CHAR : CHAR) })
    };
    engine._measureCtx = ctx;
    engine.config.timeZone = 'UTC';
    engine._rebuildDateFormatters();

    engine.resources = [{ id: 'r0', name: 'Resource 0' }];
    engine._rebuildResourceStructure();

    engine.timeRange = { start: START, end: START + 48 * HOUR };
    engine.allocations = allocations.slice();
    engine._indexAllocations();

    engine._pixelsPerHour = 40;
    engine._pixelsPerMs = 40 / HOUR;
    engine._visibleWidth = 1050;
    scrollTo(engine, 0);
    return engine;
}

function scrollTo(engine, x) {
    engine.scrollX = x;
    engine.visibleTimeRange = engine.calculateVisibleTimeRange();
}

function barNode(engine, id = 'a') {
    return engine.buildScene().bars.find(b => b.id === id);
}

function label(node, text) {
    return (node.labels || []).find(l => l.text === text);
}

// Bar 10h-20h: x 550-950, centered at 750.
function bar(texts, extra = {}) {
    return { id: 'a', resourceId: 'r0', startTime: at(10), endTime: at(20), texts, ...extra };
}

// A 1h-47h bar: 1840px wide, from x 190 to 2030 unscrolled.
function longBar(texts) {
    return { id: 'a', resourceId: 'r0', startTime: at(1), endTime: at(47), texts };
}

const ALL = {
    topStart: { text: 'TS' },
    topCenter: { text: 'TC' },
    topEnd: { text: 'TE' },
    start: { text: 'S' },
    end: { text: 'E' },
    bottomStart: { text: 'BS' },
    bottomCenter: { text: 'BC' },
    bottomEnd: { text: 'BE' }
};

test('the top and bottom texts anchor at the start edge, the center and the end edge of the bar', () => {
    const engine = makeSceneEngine([bar(ALL)]);
    const node = barNode(engine);

    const ts = label(node, 'TS'), tc = label(node, 'TC'), te = label(node, 'TE');
    const bs = label(node, 'BS'), bc = label(node, 'BC'), be = label(node, 'BE');

    assert.deepEqual([ts.x, ts.align], [550, 'left']);
    assert.deepEqual([tc.x, tc.align], [750, 'center']);
    assert.deepEqual([te.x, te.align], [950, 'right']);
    assert.deepEqual([bs.x, bs.align], [550, 'left']);
    assert.deepEqual([bc.x, bc.align], [750, 'center']);
    assert.deepEqual([be.x, be.align], [950, 'right']);

    // The top ones share one line just above the bar, the bottom ones one just below it.
    const gap = engine.config.barLabelGap;
    for (const l of [ts, tc, te]) {
        assert.equal(l.baseline, 'bottom');
        assert.equal(l.y, node.y - gap);
    }
    for (const l of [bs, bc, be]) {
        assert.equal(l.baseline, 'top');
        assert.equal(l.y, node.y + node.height + gap);
    }
});

test('the start and end texts sit beside the bar on its center line', () => {
    const engine = makeSceneEngine([bar(ALL)]);
    const node = barNode(engine);
    const gap = engine.config.barLabelGap;
    const centerY = node.y + node.height / 2;

    const s = label(node, 'S'), e = label(node, 'E');
    assert.deepEqual([s.x, s.y, s.align, s.baseline], [550 - gap, centerY, 'right', 'middle']);
    assert.deepEqual([e.x, e.y, e.align, e.baseline], [950 + gap, centerY, 'left', 'middle']);
});

test('a text carries its color and font into the scene and is moved by its offsets', () => {
    const engine = makeSceneEngine([bar({
        topStart: { text: 'TS', color: 'tomato', font: 'italic 600 12px serif', offsetX: 5, offsetY: -3 },
        bottomEnd: { text: 'BE' }
    })]);
    const node = barNode(engine);
    const gap = engine.config.barLabelGap;

    const ts = label(node, 'TS');
    assert.equal(ts.x, 555);
    assert.equal(ts.y, node.y - gap - 3);
    assert.equal(ts.color, 'tomato');
    assert.equal(ts.font, 'italic 600 12px serif');

    // A text with no style of its own leaves the renderer's defaults in force.
    const be = label(node, 'BE');
    assert.equal(be.x, 950);
    assert.equal(be.color, null);
    assert.equal(be.font, null);
});

test('an empty or missing text draws nothing at its position', () => {
    const engine = makeSceneEngine([
        bar({ topStart: { text: '' }, topEnd: null, bottomCenter: { color: 'red' } }),
        { id: 'b', resourceId: 'r0', startTime: at(22), endTime: at(24), texts: null }
    ]);

    assert.equal(barNode(engine, 'a').labels, null);
    assert.equal(barNode(engine, 'b').labels, null);
});

test('a shared end text keeps its style and offset', () => {
    const engine = makeSceneEngine([
        { id: 'a', resourceId: 'r0', startTime: at(10), endTime: at(11), texts: { end: { text: 'AMS', color: 'navy', font: '10px serif', offsetY: 2 } } },
        { id: 'b', resourceId: 'r0', startTime: at(11.75), endTime: at(13), texts: { start: { text: 'AMS' } } }
    ]);
    engine.config.collapseMatchingEdgeLabels = true;
    engine._indexAllocations();
    const node = barNode(engine, 'a');
    const shared = label(node, 'AMS');

    assert.equal(shared.align, 'center', 'the pair draws the text once, in the gap');
    assert.equal(shared.color, 'navy');
    assert.equal(shared.font, '10px serif');
    assert.equal(shared.y, node.y + node.height / 2 + 2);
    assert.equal(label(barNode(engine, 'b'), 'AMS'), undefined);
});

test('stickyBarLabels holds the start-aligned texts in from the start edge of the bars area', () => {
    const engine = makeSceneEngine([longBar({ topStart: { text: 'TS' }, bottomStart: { text: 'BS' }, topEnd: { text: 'TE' } })], true);
    scrollTo(engine, 1000);
    const node = barNode(engine);
    const gap = engine.config.barLabelGap;

    // The bar now runs from x -810 to 1030.
    assert.equal(label(node, 'TS').x, 150 + gap);
    assert.equal(label(node, 'BS').x, 150 + gap);
    assert.equal(label(node, 'TE').x, 1030, 'an end edge in view stays where it is');
});

test('stickyBarLabels holds the end-aligned texts in from the end edge of the bars area', () => {
    const engine = makeSceneEngine([longBar({ topEnd: { text: 'TE' }, bottomEnd: { text: 'BE' }, topStart: { text: 'TS' } })], true);
    const node = barNode(engine);
    const gap = engine.config.barLabelGap;

    // The bar runs from x 190 to 2030, past the 1200 the bars area ends at.
    assert.equal(label(node, 'TE').x, 1200 - gap);
    assert.equal(label(node, 'BE').x, 1200 - gap);
    assert.equal(label(node, 'TS').x, 190, 'a start edge in view stays where it is');
});

test('a held edge-aligned text leaves the view with its bar', () => {
    const text = 'Long flight'; // 77px
    const engine = makeSceneEngine([longBar({ topStart: { text } })], true);
    // The bar ends at x 180: less room in view than the text takes.
    scrollTo(engine, 1850);

    assert.equal(label(barNode(engine), text).x, 180 - text.length * CHAR);
});

test('alwaysShowBarTexts lets sticky edge texts leave with either edge of their bar', () => {
    const text = 'Long flight';
    const engine = makeSceneEngine([longBar({ topStart: { text } })], true);
    engine.config.alwaysShowBarTexts = true;
    scrollTo(engine, 1850);
    const node = barNode(engine);
    assert.equal(label(node, text).x + text.length * CHAR, node.x + node.width);

    const other = makeSceneEngine([bar({ bottomEnd: { text } }, { startTime: at(25.5), endTime: at(47) })], true);
    other.config.alwaysShowBarTexts = true;
    const entering = barNode(other);
    assert.equal(label(entering, text).x - text.length * CHAR, entering.x);
});

test('alwaysShowBarTexts keeps a sticky centered text aligned with its icon as it scrolls out', () => {
    const text = 'Long flight';
    const engine = makeSceneEngine([{
        ...longBar({ topCenter: { text } }), icons: [{ source: 'i.png', position: 'below' }]
    }], true);
    engine._getImage = () => ({ complete: true, naturalWidth: 16, naturalHeight: 16 });
    engine.config.alwaysShowBarTexts = true;
    scrollTo(engine, 1850);
    const node = barNode(engine);
    const [icon] = node.icons;
    assert.equal(label(node, text).x, icon.x + icon.width / 2);
    assert.equal(label(node, text).x + text.length * CHAR / 2, node.x + node.width);
});

test('a crowded sticky edge text moves out past its bar on its own line', () => {
    const engine = makeSceneEngine([bar({
        topStart: { text: 'Start' }, topCenter: { text: 'Name' }
    }, { endTime: at(11) })], true);
    engine.config.alwaysShowBarTexts = true;
    const node = barNode(engine);
    const start = label(node, 'Start'), center = label(node, 'Name');
    assert.equal(center.x, node.x + node.width / 2);
    assert.equal(start.x + 5 * CHAR + engine.config.barLabelGap, center.x - 4 * CHAR / 2);
    assert.equal(start.y, center.y);
});

test('alwaysShowBarTexts leaves sticky texts on a bar with too little of it in view for them', () => {
    // 600px long, with 98px of texts and gaps above it.
    const texts = { topStart: { text: 'Start' }, topCenter: { text: 'Name' }, topEnd: { text: 'Ends' } };
    const engine = makeSceneEngine([bar(texts, { startTime: at(0), endTime: at(15) })], true);
    engine.config.alwaysShowBarTexts = true;
    const boxes = () => barNode(engine).labels.map(l => {
        const width = l.text.length * CHAR;
        return [l.x - (l.align === 'left' ? 0 : l.align === 'right' ? width : width / 2), width];
    }).sort((a, b) => a[0] - b[0]);

    scrollTo(engine, 400);
    assert.ok(boxes().every(([x, width]) => x >= 150 && x + width <= 1200), 'held in view while they fit');

    for (let x = 400; x < 600; x += 7) {
        scrollTo(engine, x);
        const [a, b, c] = boxes();
        assert.ok(a[0] + a[1] < b[0] && b[0] + b[1] < c[0], `clear of each other at ${x}`);
        const node = barNode(engine);
        assert.ok(node.labels.every(l => l.baseline === 'bottom' && l.y === node.y - engine.config.barLabelGap));
    }
});

test('without stickyBarLabels an edge-aligned text stays at its edge, off screen', () => {
    const engine = makeSceneEngine([longBar({ topStart: { text: 'TS' } })]);
    scrollTo(engine, 1000);

    assert.equal(label(barNode(engine), 'TS').x, -810);
});

test('a text wider than its bar stays at its edge', () => {
    const engine = makeSceneEngine([{
        id: 'a', resourceId: 'r0', startTime: at(0), endTime: at(1),
        texts: { topStart: { text: 'Long flight' }, bottomEnd: { text: 'Long flight!' } }
    }], true);
    scrollTo(engine, 20);
    const node = barNode(engine);

    assert.equal(label(node, 'Long flight').x, 130);
    assert.equal(label(node, 'Long flight!').x, 170);
});

test('a text overlapping one drawn before it on its line is left out', () => {
    // Bar 10h-12h: x 550-630, centered at 590.
    const engine = makeSceneEngine([{
        id: 'a', resourceId: 'r0', startTime: at(10), endTime: at(12),
        texts: {
            topCenter: { text: 'Heavy' },     // 572.5-607.5
            topStart: { text: 'D-ABYT' },     // 550-592: over the center one
            topEnd: { text: 'Ck' },           // 616-630: clear of it
            bottomStart: { text: 'D-ABYT' },  // 550-592
            bottomEnd: { text: 'C-check' }    // 581-630: over the start one
        }
    }]);
    const node = barNode(engine);

    assert.ok(label(node, 'Heavy'), 'the center text is drawn first');
    assert.equal(label(node, 'Ck').x, 630);
    assert.equal(node.labels.filter(l => l.text === 'D-ABYT').length, 1, 'only the bottom start text is clear');
    assert.equal(label(node, 'D-ABYT').baseline, 'top');
    assert.equal(label(node, 'C-check'), undefined, 'the end text gives way to the start one');
});

test('alwaysShowBarTexts sets the texts of a crowded line side by side and leaves clear anchors alone', () => {
    // The bar and texts of the test above, every one of them drawn.
    const engine = makeSceneEngine([{
        id: 'a', resourceId: 'r0', startTime: at(10), endTime: at(12),
        texts: {
            topCenter: { text: 'Heavy' },
            topStart: { text: 'D-ABYT' },
            topEnd: { text: 'Ck' },
            bottomStart: { text: 'D-ABYT' },
            bottomEnd: { text: 'C-check' }
        }
    }]);
    engine.config.alwaysShowBarTexts = true;
    const node = barNode(engine);

    assert.equal(node.labels.filter(l => l.text === 'D-ABYT').length, 2);
    const ts = node.labels.find(l => l.text === 'D-ABYT' && l.baseline === 'bottom');
    const gap = engine.config.barLabelGap;
    assert.equal(ts.align, 'left');
    assert.equal(ts.x + 6 * CHAR + gap, 590 - 5 * CHAR / 2);
    assert.deepEqual([label(node, 'Heavy').x, label(node, 'Heavy').align], [590, 'center']);
    assert.deepEqual([label(node, 'Ck').x, label(node, 'Ck').align], [630, 'right']);
    const bs = node.labels.find(l => l.text === 'D-ABYT' && l.baseline === 'top');
    assert.equal(bs.x, 550);
    assert.equal(label(node, 'C-check').x, bs.x + 6 * CHAR + gap + 7 * CHAR);
});

test('a bar narrower than minBarWidthForLabels draws no texts', () => {
    // Bar 10h-10.5h: x 550-570, 20px wide.
    const engine = makeSceneEngine([{ id: 'a', resourceId: 'r0', startTime: at(10), endTime: at(10.5), texts: ALL }]);

    assert.equal(barNode(engine).labels, null);
});

test('alwaysShowBarTexts draws the texts of a bar narrower than minBarWidthForLabels, without its icons', () => {
    const engine = makeSceneEngine([{
        id: 'a', resourceId: 'r0', startTime: at(10), endTime: at(10.5), texts: ALL,
        icons: [{ source: 'i.png', position: 'above' }, { source: 'i.png', position: 'start' }]
    }]);
    engine._getImage = () => ({ complete: true, naturalWidth: 16, naturalHeight: 16 });
    engine.config.alwaysShowBarTexts = true;
    const node = barNode(engine);
    const gap = engine.config.barLabelGap;

    assert.deepEqual(node.labels.map(l => l.text).sort(), ['BC', 'BE', 'BS', 'E', 'S', 'TC', 'TE', 'TS']);
    assert.equal(node.icons, null, 'the icons still follow the threshold');
    // Both lines reach outward around the center.
    assert.equal(label(node, 'TS').x, 560 - 3 * CHAR - gap);
    assert.equal(label(node, 'TC').x, 560);
    assert.equal(label(node, 'TE').x, 560 + 3 * CHAR + gap);
    assert.equal(label(node, 'BS').x, label(node, 'TS').x);
    assert.equal(label(node, 'BE').x, label(node, 'TE').x);
    assert.equal(label(node, 'TS').y, node.y - gap);
    assert.ok(label(node, 'S').x <= 550 - gap);
    assert.ok(label(node, 'E').x >= 570 + gap);
});

test('alwaysShowBarTexts draws nothing for a narrow bar with icons alone', () => {
    const engine = makeSceneEngine([{
        id: 'a', resourceId: 'r0', startTime: at(10), endTime: at(10.5),
        icons: [{ source: 'i.png', position: 'above' }]
    }]);
    engine._getImage = () => ({ complete: true, naturalWidth: 16, naturalHeight: 16 });
    engine.config.alwaysShowBarTexts = true;
    const node = barNode(engine);

    assert.equal(node.icons, null);
    assert.equal(node.labels, null);
});

// The boxes of a scene's bar texts, less the blank leading of their lines, and
// of its bars: [left, right, top, bottom] each.
function textBoxes(engine, bars) {
    const { lineHeight, fontSize } = engine._labelMetrics();
    const pad = (lineHeight - fontSize) / 2;
    return bars.flatMap(b => (b.labels || []).map(l => {
        const width = engine._labelWidth(l.text, l.font);
        const left = l.x - (l.align === 'left' ? 0 : l.align === 'right' ? width : width / 2);
        const top = l.y - (l.baseline === 'top' ? 0 : l.baseline === 'middle' ? lineHeight / 2 : lineHeight);
        return [left, left + width, top + pad, top + lineHeight - pad];
    }));
}

function collisions(engine, bars) {
    const texts = textBoxes(engine, bars);
    const boxes = bars.map(b => [b.x, b.x + b.width, b.y, b.y + b.height]);
    const hit = (p, q) => p[0] < q[1] - 0.5 && q[0] < p[1] - 0.5 && p[2] < q[3] - 0.5 && q[2] < p[3] - 0.5;
    let count = 0;
    texts.forEach((t, i) => {
        for (let j = i + 1; j < texts.length; j++) if (hit(t, texts[j])) count++;
        for (const b of boxes) if (hit(t, b)) count++;
    });
    return count;
}

function zoomTo(engine, pixelsPerHour) {
    engine._pixelsPerHour = pixelsPerHour;
    engine._pixelsPerMs = pixelsPerHour / HOUR;
    engine._syncLanesToScale();
    scrollTo(engine, 0);
}

// Two 20px bars 10px apart at 40px per hour, whose facing texts collide.
const FACING = { start: { text: 'Start' }, end: { text: 'End' } };
const NARROW_PAIR = [
    { id: 'a', resourceId: 'r0', startTime: at(10), endTime: at(10.5), texts: FACING },
    { id: 'b', resourceId: 'r0', startTime: at(10.75), endTime: at(11.25), texts: FACING }
];

test('alwaysShowBarTexts stacks narrow bars whose texts collide', () => {
    const engine = makeSceneEngine(NARROW_PAIR);
    engine._syncLanesToScale();
    let bars = engine.buildScene().bars;
    assert.equal(bars[0].y, bars[1].y, 'texts that are not drawn claim no room');

    engine.config.alwaysShowBarTexts = true;
    engine._reassignAllLanes();
    engine._recomputeRowMetrics();
    bars = engine.buildScene().bars;
    assert.ok(bars[0].y < bars[1].y);
    // Each text stays at its anchor, on the center line of its own bar.
    for (const b of bars) {
        assert.deepEqual([label(b, 'Start').x, label(b, 'Start').y], [b.x - 3, b.y + 2]);
        assert.deepEqual([label(b, 'End').x, label(b, 'End').y], [b.x + b.width + 3, b.y + 2]);
    }
});

test('alwaysShowBarTexts leaves the stacking to its own options, and every text at its own bar', () => {
    const texts = { ...FACING, topCenter: { text: 'Flight' }, bottomCenter: { text: 'D-ABYT' } };
    const layout = (config, always = true) => {
        const engine = makeSceneEngine(NARROW_PAIR.map(a => ({ ...a, texts })));
        engine.render = () => {};
        engine._relayout = () => {};
        engine._syncAxisSplitterChrome = () => {};
        engine.setOptions({ alwaysShowBarTexts: always, ...config });
        const bars = engine.buildScene().bars;
        if (always) {
            for (const b of bars) {
                const center = b.x + b.width / 2;
                assert.deepEqual(b.labels.map(l => [l.text, l.x, l.y]), [
                    ['Flight', center, b.y - 3], ['D-ABYT', center, b.y + b.height + 3],
                    ['Start', b.x - 3, b.y + b.height / 2], ['End', b.x + b.width + 3, b.y + b.height / 2]
                ]);
            }
        }
        return { apart: bars[1].y - bars[0].y, hits: collisions(engine, bars), height: engine._rowHeight(0), engine };
    };
    const { barHeight, barMargin } = makeSceneEngine([]).config;

    const both = layout({});
    assert.ok(both.apart > barHeight + barMargin);
    assert.equal(both.hits, 0);

    // Stacked by time alone, the two bars share a lane, as without the option.
    const byTime = layout({ stackOnLabelCollision: false });
    assert.equal(byTime.apart, 0);
    assert.ok(byTime.hits > 0, 'their texts may overlap');
    assert.equal(byTime.height, layout({ stackOnLabelCollision: false }, false).height);

    // Without the clearance the lanes are only barMargin apart.
    assert.equal(layout({ stackLabelClearance: false }).apart, barHeight + barMargin);

    // Switching the stacking on later moves the bars.
    byTime.engine.setOptions({ stackOnLabelCollision: true });
    const [a, b] = byTime.engine.buildScene().bars;
    assert.equal(b.y - a.y, both.apart);
});

test('alwaysShowBarTexts keeps the texts of two bars on a lane further apart than a text and its bar', () => {
    const lanes = (hours) => {
        const engine = makeSceneEngine([
            bar({ end: { text: 'End' } }, { endTime: at(10.5) }),
            bar({ start: { text: 'Start' } }, { id: 'b', startTime: at(10.5 + hours), endTime: at(11 + hours) })
        ]);
        engine.config.alwaysShowBarTexts = true;
        engine._reassignAllLanes();
        const { gap, fontSize } = engine._labelMetrics();
        assert.ok(fontSize > 2 * gap);
        // The room between the two texts, both on one line.
        const room = hours * 40 - 2 * gap - 8 * CHAR;
        return [room >= fontSize, engine.allocations.map(a => engine._laneInfo.get(a).lane)];
    };
    assert.deepEqual(lanes(1.75), [false, [0, 1]]);
    assert.deepEqual(lanes(1.9), [true, [0, 0]]);
});

test('switching alwaysShowBarTexts redoes the lanes and the row heights', () => {
    const engine = makeSceneEngine(NARROW_PAIR);
    engine.render = () => {};
    engine._relayout = () => {};
    engine._syncAxisSplitterChrome = () => {};
    engine._syncLanesToScale();
    const lanes = () => engine.allocations.map(a => engine._laneInfo.get(a).lane);
    const height = engine._rowHeight(0);
    assert.deepEqual(lanes(), [0, 0]);

    engine.setOptions({ alwaysShowBarTexts: true });
    assert.deepEqual(lanes(), [0, 1]);
    assert.ok(engine._rowHeight(0) > height);

    engine.setOptions({ alwaysShowBarTexts: false });
    assert.deepEqual(lanes(), [0, 0]);
    assert.equal(engine._rowHeight(0), height);
});

for (const sticky of [false, true]) {
    test(`alwaysShowBarTexts draws no text over another however far out the zoom${sticky ? ', with stickyBarLabels' : ''}`, () => {
        // Two days of one-hour bars with a text at every position.
        const texts = {
            topStart: { text: '08:00' }, topCenter: { text: 'Flight' }, topEnd: { text: '09:00' },
            start: { text: 'LAX' }, end: { text: 'JFK' },
            bottomStart: { text: 'Crew' }, bottomCenter: { text: 'D-ABYT' }, bottomEnd: { text: 'Ready' }
        };
        const allocations = Array.from({ length: 24 }, (_, i) => bar(texts, {
            id: 'a' + i, startTime: at(2 * i), endTime: at(2 * i + 1)
        }));
        const engine = makeSceneEngine(allocations, sticky);
        engine.config.alwaysShowBarTexts = true;
        engine._viewportH = 5000;
        let height = 0;
        for (const pixelsPerHour of [20, 10, 4, 1]) {
            zoomTo(engine, pixelsPerHour);
            // Away from the edges of the view, where a text may be clipped - unless the whole two days are.
            const all = engine.buildScene().bars;
            const bars = pixelsPerHour > 4 ? all.filter(b => b.x > 250 && b.x + b.width < 1100) : all;
            assert.ok(bars.length > 5);
            assert.ok(bars.every(b => b.labels.length === 8));
            assert.equal(collisions(engine, bars), 0, `${pixelsPerHour}px per hour`);
            assert.ok(engine._rowHeight(0) > height, 'the row grows as the zoom drops');
            height = engine._rowHeight(0);
        }
    });
}

test('alwaysShowBarTexts sets the texts of a bar side by side in their own fonts, and resets on the next frame', () => {
    // 'Wide' is 14px per character in its font, 'Name' 7px in the default one.
    const engine = makeSceneEngine([
        bar({ topStart: { text: 'Wide', font: '20px Arial' }, topCenter: { text: 'Name' } }, { endTime: at(10.5) })
    ]);
    engine.config.alwaysShowBarTexts = true;
    const node = barNode(engine);
    assert.equal(label(node, 'Name').x, 560);
    assert.equal(label(node, 'Wide').x, 560 - 2 * CHAR - engine.config.barLabelGap - 4 * 2 * CHAR);
    engine.config.alwaysShowBarTexts = false;
    assert.equal(barNode(engine).labels, null);
});

test('alwaysShowBarTexts keeps section captions in their sections', () => {
    const engine = makeSceneEngine([bar({ topCenter: { text: 'Outside' } }, {
        height: 20, sections: [{ text: 'Inside' }]
    })]);
    engine.config.alwaysShowBarTexts = true;
    const node = barNode(engine);
    const caption = label(node, 'Inside');
    assert.deepEqual([caption.x, caption.y], [750, node.y + node.height / 2]);
});

test('alwaysShowBarTexts restores the preferred anchors when zooming in', () => {
    const engine = makeSceneEngine([bar({
        topStart: { text: 'Start' }, topCenter: { text: 'Name' }, topEnd: { text: 'End' }
    }, { startTime: at(1), endTime: at(2) })]);
    engine.config.alwaysShowBarTexts = true;
    assert.ok(label(barNode(engine), 'Start').x < 190);
    engine._pixelsPerHour = 160;
    engine._pixelsPerMs = 160 / HOUR;
    scrollTo(engine, 0);
    const node = barNode(engine);
    assert.deepEqual(node.labels.map(l => l.x), [390, 310, 470]);
});

test('alwaysShowBarTexts leaves a text at its bar where the edge of the view cuts it off', () => {
    const huge = 'W'.repeat(200);
    const engine = makeSceneEngine([
        bar({ topCenter: { text: 'Left' }, bottomCenter: { text: huge } }, { startTime: at(0), endTime: at(0.25) }),
        bar({ topCenter: { text: 'Right' } }, { id: 'b', startTime: at(26), endTime: at(26.25) })
    ]);
    engine.config.alwaysShowBarTexts = true;
    const bars = engine.buildScene().bars;
    for (const [node, text] of [[bars[0], 'Left'], [bars[0], huge], [bars[1], 'Right']]) {
        assert.equal(label(node, text).x, node.x + node.width / 2);
    }
    assert.equal(label(bars[0], 'Left').y, bars[0].y - engine.config.barLabelGap);
});

test('alwaysShowBarTexts keeps the overflow marker off the texts, which stay at their bar', () => {
    // One lane: the two shorter bars overflow into a '+2' at the cluster's end,
    // past the End text of the long bar, which ends at x 630.
    const engine = makeSceneEngine([
        bar({ end: { text: 'EndA' } }, { endTime: at(12) }),
        bar({}, { id: 'b', startTime: at(10.5), endTime: at(11) }),
        bar({}, { id: 'c', startTime: at(10.5), endTime: at(11.5) })
    ]);
    engine.config.maxStackLanes = 1;
    engine.config.alwaysShowBarTexts = true;
    engine._indexAllocations();
    const scene = engine.buildScene();
    const [marker] = scene.overflow;
    const end = label(scene.bars[0], 'EndA');
    assert.equal(end.x, 630 + engine.config.barLabelGap);
    assert.ok(marker.x >= end.x + 4 * CHAR);
});

test('alwaysShowBarTexts keeps a bar\'s texts on their line when that line is hidden under the time axis', () => {
    // The row is scrolled half under the axis, as above: the texts scroll out
    // of view where they are, rather than change sides on the way.
    const engine = makeSceneEngine([bar({ topCenter: { text: 'Name' }, topStart: { text: 'Start' } }, { endTime: at(10.5) })]);
    engine.config.alwaysShowBarTexts = true;
    engine.scrollY = 20;
    const node = barNode(engine);
    const name = label(node, 'Name'), start = label(node, 'Start');
    assert.deepEqual([name.x, name.y], [560, node.y - engine.config.barLabelGap]);
    assert.deepEqual([start.x + 5 * CHAR + engine.config.barLabelGap, start.y], [560 - 4 * CHAR / 2, name.y]);
});

test('a text moved off its line by its offset is not in the way of the others', () => {
    const engine = makeSceneEngine([{
        id: 'a', resourceId: 'r0', startTime: at(10), endTime: at(12),
        texts: { topCenter: { text: 'Heavy' }, topStart: { text: 'D-ABYT', offsetY: -30 } }
    }]);
    const node = barNode(engine);

    assert.ok(label(node, 'Heavy'));
    assert.ok(label(node, 'D-ABYT'));
});

test('stickyBarLabels keeps the centered text clear of an end-aligned one held at the end of the bars area', () => {
    const center = 'Heavy maintenance'; // 119px
    const engine = makeSceneEngine([longBar({ topStart: { text: 'TS' }, topCenter: { text: center }, topEnd: { text: 'C-check' } })], true);
    const node = barNode(engine);
    const gap = engine.config.barLabelGap;

    // The bar runs from x 190 to 2030: the end text is held at 1200 - gap, 49px wide.
    const te = label(node, 'C-check');
    const tc = label(node, center);
    assert.equal(te.x, 1200 - gap);
    assert.ok(tc, 'the centered text is still drawn');
    assert.equal(tc.x + 119 / 2, te.x - 49 - gap, 'it ends the label gap before the end text');
});

test('stickyBarLabels keeps the centered text clear of a start-aligned one held at the start of the bars area', () => {
    const center = 'Heavy maintenance'; // 119px
    const engine = makeSceneEngine([longBar({ topStart: { text: 'TS' }, topCenter: { text: center }, topEnd: { text: 'C-check' } })], true);
    // The bar now runs from x -710 to 1130, centered at 210.
    scrollTo(engine, 900);
    const node = barNode(engine);
    const gap = engine.config.barLabelGap;

    const ts = label(node, 'TS');
    const tc = label(node, center);
    assert.equal(ts.x, 150 + gap);
    assert.ok(tc);
    assert.equal(tc.x - 119 / 2, ts.x + 2 * CHAR + gap, 'it starts the label gap after the start text');
});

test('a font the canvas cannot parse falls back to the bar-label font', () => {
    const engine = makeSceneEngine([{
        id: 'a', resourceId: 'r0', startTime: at(10), endTime: at(20),
        texts: { topStart: { text: 'abcd', font: 'bold 24px serif' }, topEnd: { text: 'abcd', font: '12 px Arial' } }
    }]);
    // A canvas ignores the assignment of a font it cannot parse, keeping the last one.
    let current = '11px sans-serif';
    engine._measureCtx = {
        get font() { return current; },
        set font(v) { if (/\dpx/.test(v)) current = v; },
        measureText: (t) => ({ width: t.length * (/\b(2\d|[3-9]\d)px/.test(current) ? 2 * CHAR : CHAR) })
    };
    // Drop what indexing measured with the fixture's context, which takes any font.
    engine._decorGen++;
    const node = barNode(engine);

    const te = node.labels.find(l => l.text === 'abcd' && l.align === 'right');
    assert.equal(te.font, null, 'the scene draws it in the bar-label font');
    assert.equal(engine._textWidth(engine.allocations[0].texts.topEnd), 4 * CHAR, 'and it is measured in it, not in the last font set');
    assert.equal(engine._textLineHeight(engine.allocations[0].texts.topEnd, engine._labelMetrics()), engine._labelMetrics().lineHeight);
});

test('the line height of a text is read off its font size, not off a line height in px', () => {
    const engine = makeSceneEngine([]);
    const metrics = engine._labelMetrics();
    const height = (font) => engine._textLineHeight({ text: 'x', font }, metrics);

    assert.equal(height('600 0.75rem/24px sans-serif'), metrics.lineHeight, 'a size the canvas does not resolve keeps the bar-label line');
    assert.equal(height('bold 20px/40px serif'), 24);
    assert.equal(height('italic 10px serif'), 12);
});

test('the line height of a text is read off its effective size in any unit', () => {
    const engine = makeSceneEngine([]);
    // A canvas serializes the font it is handed with its size computed to px and
    // no line height: 1rem is 16px here, 1pt 4/3px.
    let current = '11px sans-serif';
    engine._measureCtx = {
        get font() { return current; },
        set font(v) {
            current = v.replace(/(\d*\.?\d+)(rem|pt)(\/\S+)?/, (_, n, unit) => `${unit === 'rem' ? n * 16 : n * 4 / 3}px`);
        },
        measureText: (t) => ({ width: t.length * CHAR })
    };
    engine._decorGen++;
    const metrics = engine._labelMetrics();
    const height = (font) => engine._textLineHeight({ text: 'x', font }, metrics);

    assert.equal(height('600 1.25rem/40px sans-serif'), 24, '1.25rem is 20px');
    assert.equal(height('15pt serif'), 24, '15pt is 20px');
    assert.equal(height('bold 20px/40px serif'), 24, 'a px size is as it was');
    assert.equal(height('italic 10px serif'), 12);
});

test('the measurement keeps room past the other edge for an edge-aligned text wider than its bar', () => {
    const engine = makeSceneEngine([
        { id: 'a', resourceId: 'r0', startTime: at(10), endTime: at(11), texts: { topStart: { text: 'Twelve chars' } } },
        { id: 'b', resourceId: 'r0', startTime: at(20), endTime: at(21), texts: { bottomEnd: { text: 'Eight ch' } } }
    ]);
    const scale = engine._pixelsPerMs;
    const a = engine.allocations[0];
    const b = engine.allocations[1];

    const boxA = engine._decorationBox(a);
    const boxB = engine._decorationBox(b);
    assert.equal(boxA.startAligned, 12 * CHAR);
    assert.equal(boxA.endAligned, 0);
    assert.equal(boxB.endAligned, 8 * CHAR);

    // The 40px bar: the 84px start-aligned text reaches 44px past its end, the
    // 56px end-aligned one 16px before its start.
    const spanA = engine._paintedSpan(a, scale, { lead: 0, trail: 0 }, engine._edgeLabelState(a));
    const spanB = engine._paintedSpan(b, scale, { lead: 0, trail: 0 }, engine._edgeLabelState(b));
    assert.equal(Math.round(spanA.trail * scale), 44);
    assert.equal(spanA.lead, 0);
    assert.equal(Math.round(spanB.lead * scale), 16);
    assert.equal(spanB.trail, 0);
});

test('a text is measured in its own font, for its width and for the room above or below the bar', () => {
    const engine = makeSceneEngine([
        { id: 'a', resourceId: 'r0', startTime: at(10), endTime: at(11), texts: { topCenter: { text: 'abcd' } } },
        { id: 'b', resourceId: 'r0', startTime: at(20), endTime: at(21), texts: { topCenter: { text: 'abcd', font: 'bold 24px serif' } } }
    ]);
    const plain = engine._decorationBox(engine.allocations[0]);
    const large = engine._decorationBox(engine.allocations[1]);

    assert.equal(plain.width, 4 * CHAR);
    assert.equal(large.width, 8 * CHAR, 'the width cache keeps the two fonts apart');
    assert.ok(large.above > plain.above, 'a larger font takes a taller line above the bar');
    assert.equal(large.below, plain.below);
});

test('the first text in label order names the bar', () => {
    const engine = makeSceneEngine([]);
    const named = (texts) => engine._barLabel({ id: 'x', resourceId: 'r0', startTime: 0, endTime: 1, texts });

    assert.equal(named(ALL), 'TC');
    assert.equal(named({ bottomEnd: { text: 'BE' }, topStart: { text: 'TS' } }), 'TS');
    assert.equal(named({ end: { text: 'E' }, start: { text: 'S' }, bottomCenter: { text: 'BC' } }), 'S');
    assert.equal(named({ bottomEnd: { text: 'BE' }, bottomStart: { text: 'BS' } }), 'BS');
    assert.equal(named({ topCenter: { text: '' }, bottomEnd: { text: 'BE' } }), 'BE');
    assert.equal(named(null), '');
});
