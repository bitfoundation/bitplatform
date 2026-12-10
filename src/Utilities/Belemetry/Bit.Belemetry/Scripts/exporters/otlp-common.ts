import type { Attributes, TelemetryRecord } from '../model';

/** Groups records by instrumentation scope, keeping the first-seen order. */
export function groupByScope<T extends TelemetryRecord>(records: T[]): [string, T[]][] {
    const groups: Record<string, T[]> = {};
    const order: string[] = [];
    for (const record of records) {
        const scope = record.scope || 'bit.belemetry';
        if (!groups[scope]) {
            groups[scope] = [];
            order.push(scope);
        }
        groups[scope].push(record);
    }
    return order.map(scope => [scope, groups[scope]]);
}

/**
 * The attribute carrying the ratio a record was kept at, as the .NET OTLP exporter writes it (`BelemetryOtlpSampling`).
 * The page keeps whole sessions, a decision the trace id does not make, and decides on a trace id's first 8 bytes, not
 * the randomness a threshold assumes, so its spans get no tracestate threshold either.
 */
export const SAMPLING_RATIO_ATTRIBUTE = 'belemetry.sampling.ratio';

/** The ratio to add to a record as `SAMPLING_RATIO_ATTRIBUTE`: one above 0 and below 1 its attributes do not set already. */
export function samplingRatioOf(attributes: Attributes | undefined, ratio: number | undefined): number | undefined {
    return ratio != null && ratio > 0 && ratio < 1 && (attributes == null || attributes[SAMPLING_RATIO_ATTRIBUTE] == null) ? ratio : undefined;
}

/**
 * The ratio a record was kept at: its own (`samplingRatio`, which the pipeline sets below 1) over `sessionRatio`, the
 * exporter's. An undefined `sessionRatio` gives none: the exporter writes no ratio (privacy blocks the attribute).
 */
export function ratioOf(record: TelemetryRecord, sessionRatio: number | undefined): number | undefined {
    return sessionRatio === undefined ? undefined : record.samplingRatio ?? sessionRatio;
}

/** Whether a number is sent as int_value (a safe integer) rather than double_value. */
export function isInt(value: number): boolean {
    return Number.isSafeInteger(value) && !Object.is(value, -0);
}

/** Epoch milliseconds to unix nanoseconds as a decimal string (microsecond precision, exact). */
export function msToNanosString(ms: number): string {
    const micros = Math.max(0, Math.round(ms * 1000));
    return micros === 0 ? '0' : micros + '000';
}
