// The texts of a bar besides its eight fixed ones: at its four corners
// (topBefore, topAfter, bottomBefore, bottomAfter), placed along it by a percentage
// or a time (alloc.placedTexts), and both kinds around its sections. These lock
// where each is anchored, which line it is on under stackOnLabelCollision and
// without it, the room it takes on the lane and in the row, what gives way when two
// are in each other's way, and that alwaysShowBarTexts leaves none out.

import test from 'node:test';
import assert from 'node:assert/strict';

import { makeBareEngine, rng } from './helpers/engine-fixture.mjs';

const HOUR = 3600000;
const START = Date.parse('2026-05-04T00:00:00Z');
const CHAR = 7;
const GAP = 3;
// The line height of the 11px bar-label font.
const LINE = 14;

function at(hours) {
    return START + hours * HOUR;
}

// One row, 40px per hour over two days, like bar-texts.test.mjs: a bar at 10h
// starts at x 550.
function makeSceneEngine(allocations, config = {}, pixelsPerHour = 40) {
    const engine = makeBareEngine({ config });
    engine.config.timeZone = 'UTC';
    engine._rebuildDateFormatters();
    engine.resources = [{ id: 'r0', name: 'Resource 0' }];
    engine._rebuildResourceStructure();
    engine.timeRange = { start: START, end: START + 48 * HOUR };
    engine.allocations = allocations.slice();
    engine._visibleWidth = 1050;
    engine._pixelsPerHour = pixelsPerHour;
    engine._pixelsPerMs = pixelsPerHour / HOUR;
    engine._indexAllocations();
    engine._laneScale = engine._pixelsPerMs;
    const loaded = { complete: true, naturalWidth: 16, naturalHeight: 16 };
    engine._getImage = () => loaded;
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

// Bar 10h-20h, 20px high: x 550-950.
function bar(extra) {
    return { id: 'a', resourceId: 'r0', startTime: at(10), endTime: at(20), height: 20, ...extra };
}

function box(l) {
    const width = l.text.length * CHAR;
    const left = l.x - (l.align === 'left' ? 0 : l.align === 'right' ? width : width / 2);
    const top = l.y - (l.baseline === 'top' ? 0 : l.baseline === 'bottom' ? LINE : LINE / 2);
    return { left, right: left + width, top, bottom: top + LINE };
}

// Texts of neighbouring lines may share the blank leading between them.
function overlaps(a, b) {
    const p = box(a), q = box(b);
    const leading = LINE - 11;
    return p.left < q.right - 0.01 && q.left < p.right - 0.01 && p.top + leading < q.bottom && q.top + leading < p.bottom;
}

function assertNoOverlap(labels, message) {
    for (let i = 0; i < labels.length; i++) {
        for (let j = i + 1; j < labels.length; j++) {
            assert.ok(!overlaps(labels[i], labels[j]), `${message}: ${labels[i].text} over ${labels[j].text}`);
        }
    }
}

test('the corner texts sit past the ends of the bar on the lines of the top and bottom ones', () => {
    const node = barNode(makeSceneEngine([bar({
        texts: { topStart: { text: 'TS' }, topBefore: { text: 'TB' }, topAfter: { text: 'TA' }, bottomBefore: { text: 'BB' }, bottomAfter: { text: 'BA', color: 'tomato', offsetY: 2 } }
    })]));

    const above = label(node, 'TS').y;
    const below = node.y + node.height + GAP;
    const of = (l) => [l.x, l.y, l.align, l.baseline];
    assert.deepEqual(of(label(node, 'TB')), [550 - GAP, above, 'right', 'bottom']);
    assert.deepEqual(of(label(node, 'TA')), [950 + GAP, above, 'left', 'bottom']);
    assert.deepEqual(of(label(node, 'BB')), [550 - GAP, below, 'right', 'top']);
    assert.deepEqual(of(label(node, 'BA')), [950 + GAP, below + 2, 'left', 'top']);
    assert.equal(label(node, 'BA').color, 'tomato');
});

test('a placed text is anchored at its percentage or its time, which wins, and at the center without either', () => {
    const node = barNode(makeSceneEngine([bar({
        placedTexts: [
            { text: 'P', side: 'Top', percent: 25 },
            { text: 'T', side: 'Bottom', time: at(18), percent: 10 },
            { text: 'C' },
            { text: 'LO', side: 'Bottom', percent: -50, align: 'Start' },
            { text: 'HI', side: 'Top', time: at(40), align: 'End' }
        ]
    })]));

    assert.deepEqual([label(node, 'P').x, label(node, 'P').align, label(node, 'P').baseline], [650, 'center', 'bottom']);
    assert.deepEqual([label(node, 'T').x, label(node, 'T').baseline], [870, 'top']);
    assert.deepEqual([label(node, 'C').x, label(node, 'C').baseline], [750, 'bottom']);
    assert.deepEqual([label(node, 'LO').x, label(node, 'LO').align], [550, 'left']);
    assert.deepEqual([label(node, 'HI').x, label(node, 'HI').align], [950, 'right']);
});

test('the placed texts beside a bar follow its fixed one, away from the bar', () => {
    const node = barNode(makeSceneEngine([bar({
        texts: { start: { text: 'S' }, end: { text: 'E' } },
        placedTexts: [{ text: 'S1', side: 'Start' }, { text: 'S2', side: 'Start' }, { text: 'E1', side: 'End' }]
    })]));

    assert.equal(label(node, 'S').x, 550 - GAP);
    assert.equal(label(node, 'S1').x, 550 - GAP - CHAR - GAP);
    assert.equal(label(node, 'S2').x, 550 - GAP - CHAR - GAP - 2 * CHAR - GAP);
    assert.equal(label(node, 'E1').x, 950 + GAP + CHAR + GAP);
    assert.equal(label(node, 'S1').y, node.y + node.height / 2);
});

test('the texts of a section are positioned by the edges and the center of the section', () => {
    // The section is 12h-16h: x 630-790.
    const node = barNode(makeSceneEngine([bar({
        sections: [{
            startPercent: 20, endPercent: 60,
            texts: {
                topStart: { text: 'TS' }, topCenter: { text: 'TC' }, topEnd: { text: 'TE' }, topBefore: { text: 'TB' }, topAfter: { text: 'TA' },
                start: { text: 'S' }, end: { text: 'E' }, bottomCenter: { text: 'BC' }
            },
            placedTexts: [{ text: 'Q', side: 'Bottom', percent: 25 }, { text: 'T', side: 'Bottom', time: at(15.5) }]
        }]
    })]));

    const of = (text) => [label(node, text).x, label(node, text).align];
    assert.deepEqual(of('TS'), [630, 'left']);
    assert.deepEqual(of('TC'), [710, 'center']);
    assert.deepEqual(of('TE'), [790, 'right']);
    assert.deepEqual(of('TB'), [630 - GAP, 'right']);
    assert.deepEqual(of('TA'), [790 + GAP, 'left']);
    assert.deepEqual(of('S'), [630 - GAP, 'right']);
    assert.deepEqual(of('E'), [790 + GAP, 'left']);
    assert.deepEqual(of('BC'), [710, 'center']);
    assert.deepEqual(of('Q'), [670, 'center']);
    assert.deepEqual(of('T'), [770, 'center']);
});

const BOTH = {
    texts: { topCenter: { text: 'BAR' }, bottomCenter: { text: 'LOW' } },
    sections: [{ texts: { topCenter: { text: 'SEC' } } }]
};

test('stackOnLabelCollision gives the texts of the sections the line nearest the bar, and the bar\'s own the next', () => {
    const engine = makeSceneEngine([bar(BOTH)]);
    const node = barNode(engine);

    assert.equal(label(node, 'SEC').y, node.y - GAP);
    assert.equal(label(node, 'BAR').y, node.y - GAP - LINE);
    // Nothing is around the section below the bar, so that line stays where it was.
    assert.equal(label(node, 'LOW').y, node.y + node.height + GAP);

    const measured = engine._decorationBox(engine.allocations[0]);
    assert.equal(measured.above, GAP + 2 * LINE);
    assert.equal(measured.below, GAP + LINE);
});

test('without stackLabelClearance, which would keep room for a second line, they share one', () => {
    const node = barNode(makeSceneEngine([bar(BOTH)], { stackLabelClearance: false }));
    assert.equal(label(node, 'BAR').y, node.y - GAP);
});

test('without stackOnLabelCollision they share one line, and the one in the way is left out', () => {
    const engine = makeSceneEngine([bar(BOTH)], { stackOnLabelCollision: false });
    const node = barNode(engine);

    assert.equal(label(node, 'BAR').y, node.y - GAP);
    assert.equal(label(node, 'SEC'), undefined);
    assert.equal(engine._decorationBox(engine.allocations[0]).above, GAP + LINE);

    const clear = barNode(makeSceneEngine([bar({
        ...BOTH, sections: [{ endPercent: 30, texts: { topCenter: { text: 'SEC' } } }]
    })], { stackOnLabelCollision: false }));
    assert.equal(label(clear, 'SEC').y, label(clear, 'BAR').y);
});

test('switching stackOnLabelCollision moves the lines', () => {
    const engine = makeSceneEngine([bar(BOTH)]);
    engine.render = () => {};
    engine._relayout = () => {};
    assert.equal(engine._decorationBox(engine.allocations[0]).above, GAP + 2 * LINE);
    engine.setOptions({ stackOnLabelCollision: false });
    assert.equal(engine._decorationBox(engine.allocations[0]).above, GAP + LINE);
    engine.setOptions({ stackOnLabelCollision: true, stackLabelClearance: false });
    assert.equal(engine._decorationBox(engine.allocations[0]).above, GAP + LINE);
    engine.setOptions({ stackLabelClearance: true });
    assert.equal(engine._decorationBox(engine.allocations[0]).above, GAP + 2 * LINE);
});

test('a row makes room for both lines, between its lanes and around them', () => {
    const height = (extra, count, config) => makeSceneEngine(
        Array.from({ length: count }, (_, i) => ({ ...bar(extra), id: 'b' + i })), config)._rowHeight(0);
    const own = { texts: BOTH.texts };
    // The padding of a row is 18px on each side of its bars. Centered on its row, a
    // stack takes what the two lines are short of on both.
    const short = GAP + 2 * LINE - 18;
    assert.equal(height(BOTH, 1) - height(own, 1), 2 * short);
    assert.equal(height(BOTH, 2) - height(own, 2), 2 * short + LINE);
    // A row whose padding holds both lines stays as it is.
    assert.equal(height(BOTH, 1, { resourceHeight: 120 }), height(own, 1, { resourceHeight: 120 }));
    // So does one whose second line is between its lanes.
    const inner = makeSceneEngine([{ ...bar(own), id: 'x' }, bar({ texts: { topCenter: BOTH.texts.topCenter }, sections: BOTH.sections })]);
    assert.equal(inner._rowHeight(0) - height(own, 2), LINE);
    // One line around a bar, whoever's it is, sits in the padding of its row.
    assert.equal(height({ sections: BOTH.sections }, 1), height(own, 1));
    // The two are on different sides.
    assert.equal(height({ texts: { bottomCenter: { text: 'LOW' } }, sections: BOTH.sections }, 1), height(own, 1));
    assert.equal(height(BOTH, 1, { stackOnLabelCollision: false }), height(own, 1));
    assert.equal(height(BOTH, 1, { stackLabelClearance: false }), height(own, 1));
});

test('both lines are inside the row, so neither goes under the time axis or into the next row', () => {
    for (const side of ['topCenter', 'bottomCenter']) {
        const engine = makeSceneEngine([bar({ texts: { [side]: { text: 'BAR' } }, sections: [{ texts: { [side]: { text: 'SEC' } } }] })]);
        const top = engine.getResourceToY(0);
        for (const l of barNode(engine).labels) {
            assert.ok(box(l).top >= top && box(l).bottom <= top + engine._rowHeight(0), `${side} ${l.text}`);
        }
    }
});

test('a bar without any of these texts is drawn as before', () => {
    const texts = { topStart: { text: 'TS' }, topCenter: { text: 'TC' }, start: { text: 'S' } };
    const sections = [{ endPercent: 50, backgroundColor: '#f00', text: 'in' }];
    const one = barNode(makeSceneEngine([bar({ texts, sections })]));
    const two = barNode(makeSceneEngine([bar({ texts: { ...texts, topBefore: null }, placedTexts: [{ text: '' }, null], sections: [{ ...sections[0], texts: {}, placedTexts: [] }] })]));
    assert.deepEqual(two.labels, one.labels);
});

test('texts of neighbouring sections in each other\'s way: the later one is left out', () => {
    const node = barNode(makeSceneEngine([bar({
        sections: [
            { endPercent: 10, texts: { topCenter: { text: 'Taxi out' } } },
            { startPercent: 10, endPercent: 20, texts: { topCenter: { text: 'Take off' } } },
            { startPercent: 20, texts: { topCenter: { text: 'Cruise' } } }
        ]
    })]));
    assert.ok(label(node, 'Taxi out'));
    assert.equal(label(node, 'Take off'), undefined);
    assert.ok(label(node, 'Cruise'));
});

test('a section text over a bar shorter than its font is left out, one past the bar is not', () => {
    const sections = [{ startPercent: 50, texts: { start: { text: 'S' }, end: { text: 'E' } } }];
    const node = barNode(makeSceneEngine([bar({ height: 4, sections })]));
    assert.equal(label(node, 'S'), undefined);
    assert.ok(label(node, 'E'));
});

test('an empty section draws no text', () => {
    const node = barNode(makeSceneEngine([bar({ sections: [{ startPercent: 60, endPercent: 40, texts: { topCenter: { text: 'X' } } }] })]));
    assert.equal(label(node, 'X'), undefined);
});

test('these texts are left out of a bar too narrow for labels, unless alwaysShowBarTexts is on', () => {
    // 10px wide.
    const narrow = bar({
        endTime: at(10.25),
        texts: { topAfter: { text: 'corner' } },
        placedTexts: [{ text: 'placed' }],
        sections: [{ texts: { bottomCenter: { text: 'section' } } }]
    });
    assert.equal(barNode(makeSceneEngine([narrow])).labels, null);
    const node = barNode(makeSceneEngine([narrow], { alwaysShowBarTexts: true }));
    for (const text of ['corner', 'placed', 'section']) assert.ok(label(node, text), text);
    assertNoOverlap(node.labels, 'narrow');
});

test('the lane pass keeps room for these texts', () => {
    // 5px apart: the corner text of the first reaches over the second.
    const pair = (texts) => makeSceneEngine([
        { ...bar({ texts }), endTime: at(15) }, { ...bar({}), id: 'b', startTime: at(15.125) }]);
    const lanes = (engine) => engine.allocations.map(a => engine._laneInfo.get(a).lane);
    assert.deepEqual(lanes(pair(null)), [0, 0]);
    assert.deepEqual(lanes(pair({ topAfter: { text: 'corner' } })), [0, 1]);
});

test('a matching edge label is not merged where another text is in the gap', () => {
    const pair = (extra) => {
        const engine = makeSceneEngine([
            { ...bar({ texts: { end: { text: 'FRA' } }, ...extra }), endTime: at(14) },
            { ...bar({ texts: { start: { text: 'FRA' } } }), id: 'b', startTime: at(15) }
        ], { collapseMatchingEdgeLabels: true });
        return engine._edgeLabelState(engine.allocations[0]).shareEnd;
    };
    assert.equal(pair({}), true);
    assert.equal(pair({ placedTexts: [{ text: 'X', side: 'End' }] }), false);
    assert.equal(pair({ sections: [{ texts: { end: { text: 'X' } } }] }), false);
});

test('the placed texts name a bar without fixed ones, those of a section do not', () => {
    const engine = makeSceneEngine([]);
    assert.equal(engine._barLabel(bar({ placedTexts: [null, { text: '' }, { text: 'placed' }] })), 'placed');
    assert.equal(engine._barLabel(bar({ texts: { topBefore: { text: 'corner' } }, placedTexts: [{ text: 'placed' }] })), 'corner');
    assert.equal(engine._barLabel(bar({ texts: { topAfter: { text: 'corner' }, bottomEnd: { text: 'BE' } } })), 'BE');
    assert.equal(engine._barLabel(bar({ sections: [{ texts: { topCenter: { text: 'section' } }, placedTexts: [{ text: 'section' }] }] })), '');
});

test('stickyBarLabels holds the top and bottom texts of a section in view within it, and moves no placed one', () => {
    const engine = makeSceneEngine([{
        id: 'a', resourceId: 'r0', startTime: at(1), endTime: at(47), height: 20,
        placedTexts: [{ text: 'P', side: 'Bottom', percent: 50 }],
        sections: [{ endPercent: 50, texts: { topStart: { text: 'TS' }, topCenter: { text: 'TC' } } }]
    }], { stickyBarLabels: true });
    scrollTo(engine, 400);
    const node = barNode(engine);
    assert.equal(label(node, 'TS').x, 150 + GAP);
    // The section ends at x 710: its text is at its center while that is in view.
    assert.equal(label(node, 'P').x, 710);

    scrollTo(engine, 900);
    const later = barNode(engine);
    const ts = box(label(later, 'TS')), end = 210;
    assert.ok(ts.left >= 150 && ts.right <= end, 'in view, within the section');
    const tc = label(later, 'TC');
    if (tc) assert.ok(box(tc).right <= end + 0.01 && !overlaps(tc, label(later, 'TS')));
});

test('alwaysShowBarTexts gives an icon on the bar up for a section text drawn over it', () => {
    const extra = { icons: [{ source: 'x', position: 'Center' }], sections: [{ startPercent: 52, texts: { start: { text: 'before' } } }] };
    const shown = barNode(makeSceneEngine([bar(extra)]));
    assert.equal(shown.icons.length, 1);
    assert.equal(label(shown, 'before'), undefined);
    const always = barNode(makeSceneEngine([bar(extra)], { alwaysShowBarTexts: true }));
    assert.equal(always.icons, null);
    assert.ok(label(always, 'before'));
});

// The labels of all the bars drawn, asserted clear of each other in their own fonts.
function clearLabels(engine, message) {
    const metrics = engine._labelMetrics();
    const leading = metrics.lineHeight - metrics.fontSize;
    const all = engine.buildScene().bars.flatMap(n => n.labels || []);
    const boxes = all.map(l => engine._labelBox(l));
    for (let i = 0; i < all.length; i++) {
        for (let j = i + 1; j < all.length; j++) {
            const p = boxes[i], q = boxes[j];
            assert.ok(p.left >= q.right - 0.01 || q.left >= p.right - 0.01 || p.top + leading >= q.bottom - 0.01 || q.top + leading >= p.bottom - 0.01,
                `${message}: ${all[i].text} over ${all[j].text}`);
        }
    }
    return all;
}

test('the corner texts of a thin bar clear its start and end texts, whatever the font', () => {
    const texts = Object.fromEntries(['start', 'end', 'topCenter', 'topBefore', 'topAfter', 'bottomBefore', 'bottomAfter'].map(k => [k, { text: k }]));
    for (const size of [11, 13, 14, 16, 20, 28]) {
        for (const config of [{}, { stackOnLabelCollision: false }, { alwaysShowBarTexts: true }]) {
            const engine = makeSceneEngine([bar({ height: 4, texts })], { barLabelFont: `${size}px sans-serif`, ...config });
            const labels = clearLabels(engine, `${size}px`);
            assert.equal(labels.length, 7, `${size}px ${JSON.stringify(config)}`);
            const of = (text) => labels.find(l => l.text === text);
            // At their own places, on the line of the top one.
            assert.deepEqual([of('topBefore').x, of('topAfter').x], [550 - GAP, 950 + GAP]);
            assert.equal(of('topBefore').y, of('topCenter').y);
        }
    }
    // Without any of them, the lines stay the gap from the bar.
    const plain = barNode(makeSceneEngine([bar({ height: 4, texts: { start: texts.start, topCenter: texts.topCenter } })], { barLabelFont: '20px sans-serif' }));
    assert.equal(label(plain, 'topCenter').y, plain.y - GAP);
});

test('a row grows for the lines moved out past the start and end texts of a thin bar', () => {
    const engine = makeSceneEngine([bar({ height: 4, texts: { start: { text: 'S' }, topBefore: { text: 'TB' }, bottomBefore: { text: 'BB' } } })], { barLabelFont: '28px sans-serif' });
    const top = engine.getResourceToY(0);
    for (const l of barNode(engine).labels.map(l => engine._labelBox(l))) {
        assert.ok(l.top >= top - 0.01 && l.bottom <= top + engine._rowHeight(0) + 0.01);
    }
});

test('under alwaysShowBarTexts a placed text stops stickyBarLabels on its own side of the bar alone', () => {
    const scene = (placedTexts) => {
        const engine = makeSceneEngine([{
            id: 'a', resourceId: 'r0', startTime: at(1), endTime: at(47), height: 20, placedTexts,
            icons: [{ source: 'x', position: 'Above' }, { source: 'y', position: 'Below' }],
            texts: { topStart: { text: 'TS' }, topCenter: { text: 'TC' }, bottomStart: { text: 'BS' }, bottomCenter: { text: 'BC' } }
        }], { stickyBarLabels: true, alwaysShowBarTexts: true });
        scrollTo(engine, 1000);
        const node = barNode(engine);
        return { of: (...names) => names.map(n => label(node, n).x), icon: (s) => node.icons.find(i => i.source === s).x };
    };
    const held = scene([]);
    const bottom = scene([{ text: 'P', side: 'Bottom', percent: 90 }]);
    assert.deepEqual(bottom.of('TS', 'TC'), held.of('TS', 'TC'));
    assert.equal(bottom.icon('x'), held.icon('x'));
    // The bar is at x -810 to 1030.
    assert.deepEqual(bottom.of('BS', 'BC'), [-810, 110]);
    assert.equal(bottom.icon('y'), 110 - 8);

    const top = scene([{ text: 'P', side: 'Top', percent: 90 }]);
    assert.deepEqual(top.of('BS', 'BC'), held.of('BS', 'BC'));
    assert.deepEqual(top.of('TS', 'TC'), [-810, 110]);
    // A placed text beside the bar is on neither line.
    assert.deepEqual(scene([{ text: 'P', side: 'End' }]).of('TS', 'BS'), held.of('TS', 'BS'));
});

test('a matching edge label is merged past a section text that stays within its bar', () => {
    const pair = (sections, config = {}, right = {}) => {
        const engine = makeSceneEngine([
            { ...bar({ texts: { end: { text: 'FRA' } }, sections }), endTime: at(14) },
            { ...bar({ texts: { start: { text: 'FRA' } } }), id: 'b', startTime: at(15), ...right }
        ], { collapseMatchingEdgeLabels: true, ...config });
        clearLabels(engine, 'pair');
        return engine._edgeLabelState(engine.allocations[0]).shareEnd;
    };
    // The first bar is 160px wide, x 550-710.
    for (const config of [{}, { alwaysShowBarTexts: true }]) {
        assert.equal(pair([{ endPercent: 20, texts: { end: { text: 'x' } } }], config), true);
        assert.equal(pair([], config, { sections: [{ startPercent: 80, placedTexts: [{ text: 'x', side: 'Start' }] }] }), true);
        // One that draws nothing.
        assert.equal(pair([{ startPercent: 60, endPercent: 40, texts: { end: { text: 'x' } } }], config), true);
        // 8px from the end of the bar: it reaches into the gap.
        assert.equal(pair([{ endPercent: 95, texts: { end: { text: 'xx' } } }], config), false);
        assert.equal(pair([{ startPercent: 50, texts: { end: { text: 'x' } } }], config), false);
    }
});

test('the texts beside a section at the end of its bar follow what is beside the bar there', () => {
    // An icon takes the gap and its 16px, the end text the gap and its width.
    const icons = [{ source: 'x', position: 'End' }, { source: 'x', position: 'Start' }];
    const sections = [
        { endPercent: 50, texts: { start: { text: 'before' } } },
        { startPercent: 50, texts: { end: { text: 'sec' } } },
        { startPercent: 75, texts: { end: { text: 'next' } } }
    ];
    for (const config of [{}, { alwaysShowBarTexts: true }]) {
        const engine = makeSceneEngine([bar({ icons, sections, texts: { end: { text: 'E' } } })], config);
        const node = barNode(engine);
        assert.equal(node.icons.length, 2);
        assert.equal(label(node, 'before').x, 550 - GAP - 16 - GAP);
        const end = 950 + GAP + 16 + GAP;
        assert.equal(label(node, 'E').x, end);
        assert.equal(label(node, 'sec').x, end + CHAR + GAP);
        assert.equal(label(node, 'next').x, end + CHAR + GAP + 3 * CHAR + GAP);
        // The lane keeps the room for all of them.
        const { trail } = engine._paintedSpan(engine.allocations[0], engine._pixelsPerMs, { lead: 0, trail: 0 }, engine._edgeLabelState(engine.allocations[0]));
        assert.ok(trail * engine._pixelsPerMs >= box(label(node, 'next')).right - 950);
    }
});

test('the texts beside a section keep off the delay bars of a bar shorter than its font', () => {
    const delays = { startBar: { duration: HOUR }, endBar: { duration: HOUR } };
    for (const height of [4, 20]) {
        const node = barNode(makeSceneEngine([bar({
            height, ...delays, sections: [{ texts: { start: { text: 'S' }, end: { text: 'E' } } }]
        })]));
        // The delay bars are at x 510-550 and 950-990.
        assert.deepEqual([label(node, 'S').x, label(node, 'E').x], [510 - GAP, 990 + GAP]);
    }
    // One of a section that ends before its bar does, 2px in, would be on the delay bar.
    const inner = { ...delays, sections: [{ endPercent: 99.5, texts: { end: { text: 'E' } } }] };
    assert.equal(label(barNode(makeSceneEngine([bar({ height: 4, ...inner })])), 'E'), undefined);
    assert.ok(label(barNode(makeSceneEngine([bar({ height: 20, ...inner })])), 'E'));
});

test('a section left outside its bar by an edit takes no room for its texts', () => {
    const texts = { topCenter: { text: 'BAR' } };
    const engine = makeSceneEngine([bar({ texts, sections: [{ startTime: at(10), endTime: at(12), texts: { topCenter: { text: 'SEC' } } }] })]);
    engine._reportResourceRows = () => {};
    const plain = makeSceneEngine([bar({ texts })]);
    assert.ok(engine._rowHeight(0) > plain._rowHeight(0));
    assert.equal(label(barNode(engine), 'BAR').y, barNode(engine).y - GAP - LINE);

    const alloc = engine.allocations[0];
    const move = (hours) => {
        const from = alloc.startTime;
        alloc.startTime += hours * HOUR;
        alloc.endTime += hours * HOUR;
        engine._reindexAllocation(alloc, 'r0', from);
    };
    move(4);
    assert.equal(label(barNode(engine), 'SEC'), undefined);
    assert.equal(label(barNode(engine), 'BAR').y, barNode(engine).y - GAP);
    assert.equal(engine._rowHeight(0), plain._rowHeight(0));
    move(-4);
    assert.ok(label(barNode(engine), 'SEC'));
    assert.equal(label(barNode(engine), 'BAR').y, barNode(engine).y - GAP - LINE);
});

test('no corner text is drawn over a merged edge label, on either bar', () => {
    const big = '30px sans-serif';
    const corners = { topBefore: { text: 'before' }, topAfter: { text: 'after' }, bottomBefore: { text: 'under' }, bottomAfter: { text: 'below' } };
    for (const always of [false, true]) {
        for (const stack of [false, true]) {
            const engine = makeSceneEngine([
                { ...bar({ height: 4, texts: { ...corners, end: { text: 'FRA', font: big } } }), endTime: at(14) },
                { ...bar({ height: 4, texts: { ...corners, start: { text: 'FRA' } } }), id: 'b', startTime: at(15) }
            ], { collapseMatchingEdgeLabels: true, alwaysShowBarTexts: always, stackOnLabelCollision: stack });
            const all = engine.buildScene().bars.flatMap(n => n.labels);
            const merged = all.filter(l => l.text === 'FRA' && l.align === 'center').map(l => engine._labelBox(l));
            for (const l of all) {
                if (l.text === 'FRA') continue;
                const b = engine._labelBox(l);
                for (const m of merged) {
                    assert.ok(b.left >= m.right || b.right <= m.left || b.top + 3 >= m.bottom || m.top + 3 >= b.bottom, `always ${always}, stack ${stack}: ${l.text}`);
                }
            }
            if (always) assert.equal(all.length, merged.length ? 9 : 10);
        }
    }
    // The scenario of the same font on both: merged, and every corner text drawn.
    const same = makeSceneEngine([
        { ...bar({ height: 4, texts: { end: { text: 'FRA' } } }), endTime: at(14) },
        { ...bar({ height: 4, texts: { start: { text: 'FRA' }, topBefore: { text: 'cd' } } }), id: 'b', startTime: at(15) }
    ], { collapseMatchingEdgeLabels: true, barLabelFont: '20px sans-serif' });
    assert.deepEqual(clearLabels(same, 'same font').map(l => l.text), ['FRA', 'cd']);
});

// Random bars with every kind of text, at every zoom.
function randomBars(rand, count) {
    const word = () => 'abcdefgh'.slice(0, 1 + Math.floor(rand() * 8));
    const positions = ['topStart', 'topCenter', 'topEnd', 'start', 'end', 'bottomStart', 'bottomCenter', 'bottomEnd', 'topBefore', 'topAfter', 'bottomBefore', 'bottomAfter'];
    const texts = (p) => Object.fromEntries(positions.filter(() => rand() < p).map(k => [k, { text: word() }]));
    const placed = (n) => Array.from({ length: Math.floor(rand() * n) }, () => ({
        text: word(), percent: rand() * 100,
        side: ['Top', 'Bottom', 'Start', 'End'][Math.floor(rand() * 4)], align: ['Start', 'Center', 'End'][Math.floor(rand() * 3)]
    }));
    const out = [];
    let hour = 1;
    for (let i = 0; i < count; i++) {
        const length = 0.5 + rand() * 6;
        out.push({
            id: 'b' + i, resourceId: 'r0', startTime: at(hour), endTime: at(hour + length), height: 20,
            texts: texts(0.3), placedTexts: placed(3),
            sections: [
                { endPercent: 40, text: rand() < 0.5 ? word() : null, texts: texts(0.2), placedTexts: placed(2) },
                { startPercent: 60, texts: texts(0.2), placedTexts: placed(2) }
            ]
        });
        hour += length * (0.3 + rand());
    }
    return out;
}

for (const always of [false, true]) {
    for (const sticky of [false, true]) {
        test(`no text is drawn over another${always ? ', and none is left out, under alwaysShowBarTexts' : ''}${sticky ? ' with stickyBarLabels' : ''}`, () => {
            const rand = rng(7);
            for (let round = 0; round < 40; round++) {
                const bars = randomBars(rand, 6);
                for (const scale of [6, 20, 60]) {
                    const engine = makeSceneEngine(bars, { alwaysShowBarTexts: always, stickyBarLabels: sticky }, scale);
                    for (const x of [0, 170]) {
                        scrollTo(engine, x);
                        const nodes = engine.buildScene().bars;
                        const where = `round ${round}, ${scale}px/h, scrolled ${x}`;
                        // A text cut off within its section is clipped there.
                        const all = nodes.flatMap(n => (n.labels || []).filter(l => !l.clip));
                        assertNoOverlap(all, where);
                        if (!always || x > 0) continue;
                        for (const node of nodes) {
                            const a = bars.find(b => b.id === node.id);
                            const owners = [a, ...a.sections];
                            const wanted = owners.reduce((n, o) => n + Object.keys(o.texts).length + o.placedTexts.length + (o !== a && o.text ? 1 : 0), 0);
                            assert.equal((node.labels || []).length, wanted, `${where}, ${node.id}`);
                        }
                    }
                }
            }
        });
    }
}
