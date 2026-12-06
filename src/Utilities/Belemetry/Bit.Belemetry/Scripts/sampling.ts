import type { SamplingConfig } from './config';
import { Features } from './features';
import { isExceptionEvent, isSpan, Severity, StatusCode, type TelemetryRecord } from './model';
import { isSessionSampled } from './session';

/**
 * The app's sampler (`setSampler`): run on every record of a kept session after privacy, with the ratio the built-in
 * decision keeps it at (0: dropped). It returns `true` to keep the record whole, `false` (or a number of 0 or less) to
 * drop it, a number up to 1 to keep it counted at that ratio (it sampled the record itself, ideally with
 * `shouldSample` on its trace id), and anything else - `undefined`, or the ratio it was given - to leave the built-in
 * decision.
 */
export type Sampler = (record: TelemetryRecord, ratio: number) => boolean | number | null | undefined | void;

const TWO_POW_32 = 4294967296;

/**
 * Whether a trace is sampled at `ratio`, as C# `BelemetrySampler.ShouldSample` (and OpenTelemetry .NET's
 * `TraceIdRatioBased` sampler) decides: the absolute value of the first 8 bytes, big-endian and signed, below
 * `ratio * long.MaxValue`. So the page and every .NET service of a trace that sample at the same ratio keep the same
 * traces. An id that is not 32 hex digits is kept, and so is any id at a NaN ratio (as in C#). In 32-bit halves: the ES2019 target has no BigInt literals.
 */
export function shouldSample(traceId: string, ratio: number): boolean {
    if (!(ratio < 1)) return true;
    if (!(ratio > 0)) return false;
    if (typeof traceId !== 'string' || !/^[0-9a-fA-F]{32}$/.test(traceId)) return true;

    let hi = parseInt(traceId.slice(0, 8), 16);
    let lo = parseInt(traceId.slice(8, 16), 16);
    if (hi >= 0x80000000) {
        if (hi === 0x80000000 && lo === 0) {
            // Math.Abs(long.MinValue) overflows; C# takes long.MaxValue.
            hi = 0x7fffffff;
            lo = 0xffffffff;
        } else {
            // The two's complement negation of the 64-bit value.
            lo = (~lo >>> 0) + 1;
            hi = ~hi >>> 0;
            if (lo === TWO_POW_32) {
                lo = 0;
                hi++;
            }
        }
    }
    // (long)(ratio * long.MaxValue): long.MaxValue is 2^63 as a double, and the product is a whole number below 2^63
    // once truncated, split exactly into its halves.
    const threshold = Math.floor(ratio * 9223372036854775807);
    const thresholdHi = Math.floor(threshold / TWO_POW_32);
    const thresholdLo = threshold - thresholdHi * TWO_POW_32;
    return hi < thresholdHi || (hi === thresholdHi && lo < thresholdLo);
}

/**
 * Whether a record is kept whatever `sampling.recordRatio` says: an error (an Errors record, a log at ERROR or above),
 * a failed span (error status, or an exception on it), a span lasting `slowSpanMs` or more (when above 0), and a poor
 * web vital.
 */
export function isAlwaysKept(record: TelemetryRecord, slowSpanMs: number): boolean {
    if (record.feature === Features.Errors) return true;
    if (isSpan(record)) {
        if (record.status && record.status.code === StatusCode.Error) return true;
        if (record.events && record.events.some(isExceptionEvent)) return true;
        return slowSpanMs > 0 && record.endTime - record.startTime >= slowSpanMs;
    }
    if (record.severityNumber >= Severity.Error) return true;
    return record.eventName === 'browser.web_vital' && record.attributes['web_vital.rating'] === 'poor';
}

/**
 * The built-in record decision: the ratio `sampling.recordRatio` keeps a record of a kept session at, on top of its
 * session's, or 0 to drop it. A record a keep rule keeps (`isAlwaysKept`) takes 1. One with a trace id is decided on
 * it (`shouldSample`), so the page keeps the whole trace and a .NET service sampling at the same ratio keeps its part;
 * one without (page views, clicks, vitals, events) is decided on its session id, so a session keeps all of them or none.
 * `alwaysKept` is `isAlwaysKept` read before privacy (`Pipeline.emit`), which may block the attributes it reads.
 */
export function recordRatio(record: TelemetryRecord, sessionId: string, sampling: SamplingConfig, alwaysKept = isAlwaysKept(record, sampling.slowSpanMs)): number {
    const ratio = sampling.recordRatio;
    if (!(ratio < 1) || alwaysKept) return 1;
    const kept = record.traceId ? shouldSample(record.traceId, ratio) : isSessionSampled(sessionId, ratio);
    return kept ? ratio : 0;
}

/**
 * The ratio a record of a kept session is exported at (its `samplingRatio`, what each one counts for), or 0 to drop it.
 * `decided` is the record decision (`recordRatio`, or what the app's sampler returned). The session decision and a
 * trace's are independent (random ids), so their ratios multiply; a record decided on its session id at
 * `recordRatio` is kept by the same bits the session ratio reads, so the decisions nest and the smaller ratio holds.
 */
export function exportRatio(record: TelemetryRecord, sessionRatio: number, decided: number, byApp: boolean): number {
    if (!(decided > 0)) return 0;
    const session = sessionRatio > 0 && sessionRatio < 1 ? sessionRatio : 1;
    const ratio = Math.min(decided, 1);
    if (ratio >= 1) return session;
    return !byApp && !record.traceId ? Math.min(session, ratio) : session * ratio;
}
