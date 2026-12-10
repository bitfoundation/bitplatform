import { describe, expect, it } from 'vitest';
import { exportRatio, isAlwaysKept, recordRatio, shouldSample } from '../../Bit.Belemetry/Scripts/sampling.ts';
import { isSessionSampled } from '../../Bit.Belemetry/Scripts/session.ts';
import { log, span } from './helpers.js';

// C# BelemetrySampler.ShouldSample, in BigInt: abs((long)first 8 bytes) < (long)(ratio * long.MaxValue).
function reference(traceId, ratio) {
    if (!(ratio < 1)) return true;
    if (!(ratio > 0)) return false;
    const value = BigInt.asIntN(64, BigInt('0x' + traceId.slice(0, 16)));
    const abs = value < 0n ? (value === -(2n ** 63n) ? 2n ** 63n - 1n : -value) : value;
    return abs < BigInt(Math.trunc(ratio * 9223372036854775807));
}

function randomTraceId() {
    let id = '';
    for (let i = 0; i < 32; i++) id += Math.floor(Math.random() * 16).toString(16);
    return id;
}

const sampling = (recordRatio, slowSpanMs = 3000) => ({ sessionRatio: 1, recordRatio, slowSpanMs });

describe('shouldSample', () => {
    // The same cases as ShouldSample_MatchesTheScript in Bit.Belemetry.Tests/Pipeline/BelemetrySamplerTests.cs.
    it.each([
        ['00000000000000010000000000000000', 1e-18, true],
        ['ffffffffffffffff0000000000000000', 0.5, true],
        ['7fffffffffffffff0000000000000000', 0.999999, false],
        ['80000000000000000000000000000000', 0.999999, false],
        ['3fffffffffffffff0000000000000000', 0.5, true],
        ['40000000000000000000000000000000', 0.5, false],
        ['c0000000000000010000000000000000', 0.5, true],
        ['c0000000000000000000000000000000', 0.5, false],
        ['bfffffffffffffff0000000000000000', 0.5, false],
        ['C0000000000000010000000000000000', 0.5, true],
        ['0123456789abcdef0123456789abcdef', 0.0089, true],
        ['0123456789abcdef0123456789abcdef', 0.0088, false],
        ['not-a-trace-id', 0.01, true],
        ['7fffffffffffffff0000000000000000', NaN, true],
    ])('decides %s at %s as C# does', (traceId, ratio, expected) => {
        expect(shouldSample(traceId, ratio)).toBe(expected);
    });

    it('keeps everything at 1 or more (or not a number) and nothing at 0 or less', () => {
        const id = randomTraceId();
        for (const ratio of [1, 2, NaN]) expect(shouldSample(id, ratio)).toBe(true);
        for (const ratio of [0, -1]) expect(shouldSample(id, ratio)).toBe(false);
    });

    it('agrees with a 64-bit reference over random ids and ratios', () => {
        for (let i = 0; i < 5000; i++) {
            const id = randomTraceId();
            const ratio = Math.random();
            expect(shouldSample(id, ratio), id + ' at ' + ratio).toBe(reference(id, ratio));
        }
    });

    it('nests: what a ratio keeps, every larger one keeps', () => {
        for (let i = 0; i < 2000; i++) {
            const id = randomTraceId();
            if (shouldSample(id, 0.05)) expect(shouldSample(id, 0.25)).toBe(true);
        }
    });
});

describe('isAlwaysKept', () => {
    it('keeps errors, failed and slow spans, and poor web vitals', () => {
        expect(isAlwaysKept(log({ feature: 1, severityNumber: 17 }), 3000), 'An Errors record.').toBe(true);
        expect(isAlwaysKept(log({ severityNumber: 17, feature: 128 }), 3000), 'A console error.').toBe(true);
        expect(isAlwaysKept(span({ status: { code: 2 } }), 3000), 'A failed call.').toBe(true);
        expect(isAlwaysKept(span({ events: [{ name: 'exception', time: 1, attributes: { 'exception.type': 'E' } }] }), 3000)).toBe(true);
        expect(isAlwaysKept(span({ startTime: 0, endTime: 3000 }), 3000), 'A slow call.').toBe(true);
        expect(isAlwaysKept(log({ eventName: 'browser.web_vital', attributes: { 'web_vital.rating': 'poor' } }), 3000)).toBe(true);
    });

    it('leaves the rest to the ratio', () => {
        expect(isAlwaysKept(span(), 3000), 'A quick, successful call.').toBe(false);
        expect(isAlwaysKept(span({ startTime: 0, endTime: 2999 }), 3000)).toBe(false);
        expect(isAlwaysKept(span({ startTime: 0, endTime: 60000 }), 0), 'No slow rule at 0.').toBe(false);
        expect(isAlwaysKept(log({ eventName: 'browser.web_vital', attributes: { 'web_vital.rating': 'needs-improvement' } }), 3000)).toBe(false);
        expect(isAlwaysKept(log({ eventName: 'browser.page_view' }), 3000)).toBe(false);
        expect(isAlwaysKept(log({ severityNumber: 13, feature: 128 }), 3000), 'A console warning.').toBe(false);
    });
});

describe('recordRatio', () => {
    const kept = '3fffffffffffffff0000000000000000';
    const dropped = '40000000000000000000000000000000';

    it('keeps everything at a ratio of 1', () => {
        expect(recordRatio(span({ traceId: dropped }), '0'.repeat(32), sampling(1))).toBe(1);
        expect(recordRatio(span({ traceId: dropped }), '0'.repeat(32), sampling(NaN))).toBe(1);
    });

    it('decides a record with a trace id on it, at the ratio', () => {
        expect(recordRatio(span({ traceId: kept }), 'f'.repeat(32), sampling(0.5))).toBe(0.5);
        expect(recordRatio(span({ traceId: dropped }), '0'.repeat(32), sampling(0.5))).toBe(0);
        expect(recordRatio(log({ traceId: kept }), 'f'.repeat(32), sampling(0.5)), 'A log in a trace goes with it.').toBe(0.5);
    });

    it('decides a record without a trace id on its session id', () => {
        expect(recordRatio(log(), '3fffffff' + 'a'.repeat(24), sampling(0.25))).toBe(0.25);
        expect(recordRatio(log(), '40000000' + 'a'.repeat(24), sampling(0.25))).toBe(0);
    });

    it('keeps what a keep rule keeps whole, even at 0', () => {
        expect(recordRatio(span({ traceId: dropped, status: { code: 2 } }), '0'.repeat(32), sampling(0))).toBe(1);
        expect(recordRatio(span({ traceId: dropped }), '0'.repeat(32), sampling(0))).toBe(0);
        expect(recordRatio(log({ feature: 1, severityNumber: 17 }), 'f'.repeat(32), sampling(0))).toBe(1);
    });

    it('takes the keep rules as read before privacy when given', () => {
        const vital = log({ eventName: 'browser.web_vital', attributes: {} });
        expect(recordRatio(vital, '4'.repeat(32), sampling(0.25)), 'The rating blocked: no rule keeps it.').toBe(0);
        expect(recordRatio(vital, '4'.repeat(32), sampling(0.25), true)).toBe(1);
    });
});

describe('exportRatio', () => {
    it('is the session ratio for a record kept whole', () => {
        expect(exportRatio(span(), 0.5, 1, false)).toBe(0.5);
        expect(exportRatio(span(), 1, 1, false)).toBe(1);
        expect(exportRatio(span(), NaN, 1, false), 'A session ratio that samples nothing out.').toBe(1);
    });

    it('multiplies independent decisions: the session and the trace', () => {
        expect(exportRatio(span(), 0.5, 0.1, false)).toBeCloseTo(0.05, 15);
        expect(exportRatio(log(), 0.5, 0.1, true), 'The app sampler decided on its own.').toBeCloseTo(0.05, 15);
    });

    it('takes the smaller ratio for decisions on the same session id, which nest', () => {
        expect(exportRatio(log(), 0.5, 0.1, false)).toBe(0.1);
        expect(exportRatio(log(), 0.1, 0.5, false)).toBe(0.1);
        // What both keep: the session ids below the smaller ratio.
        for (let i = 0; i < 2000; i++) {
            const id = randomTraceId();
            expect(isSessionSampled(id, 0.5) && isSessionSampled(id, 0.1)).toBe(isSessionSampled(id, 0.1));
        }
    });

    it('drops a record its decision drops', () => {
        expect(exportRatio(span(), 1, 0, false)).toBe(0);
        expect(exportRatio(span(), 1, -1, true)).toBe(0);
        expect(exportRatio(span(), 0.5, 2, true), 'Above 1 is whole.').toBe(0.5);
    });
});
