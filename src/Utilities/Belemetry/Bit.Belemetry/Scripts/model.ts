// The browser record model. It is also the relay payload (C# BelemetryRelayBatch), so the property names are a
// wire contract. Times are milliseconds since the Unix epoch (fractional).

export type AttributeValue = string | number | boolean | string[] | number[] | boolean[];

export type Attributes = Record<string, AttributeValue>;

export interface SpanEvent {
    name: string;
    time: number;
    attributes: Attributes;
    /** For an exception event: the error limits dropped it as a record of its own - it stays on the span, but is no Azure Monitor item (C# `Limited`). */
    limited?: boolean;
}

export interface SpanStatus {
    code: number;
    message?: string | null;
}

export interface SpanRecord {
    traceId: string;
    spanId: string;
    parentSpanId: string | null;
    name: string;
    kind: number;
    startTime: number;
    endTime: number;
    attributes: Attributes;
    status: SpanStatus;
    events: SpanEvent[];
    scope: string;
    feature: number;
    /**
     * The ratio the page kept the record at (its session's and its own sampling decision): it counts for `1 / ratio`
     * records. Set by the pipeline only below 1 (C# `SamplingRatio`).
     */
    samplingRatio?: number;
}

export interface LogRecord {
    time: number;
    severityNumber: number;
    severityText: string;
    body: string;
    eventName: string | null;
    attributes: Attributes;
    traceId: string | null;
    spanId: string | null;
    scope: string;
    feature: number;
    /**
     * The ratio the page kept the record at (its session's and its own sampling decision): it counts for `1 / ratio`
     * records. Set by the pipeline only below 1 (C# `SamplingRatio`).
     */
    samplingRatio?: number;
}

export type TelemetryRecord = SpanRecord | LogRecord;

export interface RecordBatch {
    resource: Attributes;
    spans: SpanRecord[];
    logs: LogRecord[];
}

export function isSpan(record: TelemetryRecord): record is SpanRecord {
    return 'startTime' in record;
}

/** Whether attributes describe an exception (`exception.type` or `exception.message`), as in C#: an error record of its own. */
export function hasException(attributes: Attributes): boolean {
    return attributes['exception.type'] != null || attributes['exception.message'] != null;
}

/**
 * Whether a span event records an exception, as in C# (`BelemetrySpanEvent.IsException`): `exception` with
 * `exception.type`, `exception.message` or `exception.stacktrace` - Errors data, even a stack trace alone.
 */
export function isExceptionEvent(event: SpanEvent): boolean {
    return event.name === 'exception' && (hasException(event.attributes) || event.attributes['exception.stacktrace'] != null);
}

// OTLP SpanKind numbers.
export const SpanKind = { Internal: 1, Server: 2, Client: 3, Producer: 4, Consumer: 5 } as const;

// OTLP Status.code numbers.
export const StatusCode = { Unset: 0, Ok: 1, Error: 2 } as const;

// OTLP SeverityNumber (the first number of each range).
export const Severity = { Trace: 1, Debug: 5, Info: 9, Warn: 13, Error: 17, Fatal: 21 } as const;

export function severityText(severityNumber: number): string {
    return severityNumber >= 21 ? 'FATAL'
        : severityNumber >= 17 ? 'ERROR'
            : severityNumber >= 13 ? 'WARN'
                : severityNumber >= 9 ? 'INFO'
                    : severityNumber >= 5 ? 'DEBUG'
                        : 'TRACE';
}
