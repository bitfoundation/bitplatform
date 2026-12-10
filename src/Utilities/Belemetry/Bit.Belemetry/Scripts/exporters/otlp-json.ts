// OTLP/JSON per the OTLP specification: lowerCamelCase names, trace and span ids as hex strings (not base64),
// enums as integers, 64-bit integers as decimal strings.

import type { AttributeValue, Attributes, LogRecord, SpanRecord } from '../model';
import { groupByScope, isInt, msToNanosString, ratioOf, SAMPLING_RATIO_ATTRIBUTE, samplingRatioOf } from './otlp-common';

type Json = Record<string, unknown>;

export function toAnyValue(value: AttributeValue): Json {
    if (typeof value === 'string') return { stringValue: value };
    if (typeof value === 'boolean') return { boolValue: value };
    if (typeof value === 'number') {
        if (isInt(value)) return { intValue: String(value) };
        // JSON has no NaN/Infinity; the protobuf JSON mapping spells them as strings.
        return { doubleValue: isFinite(value) ? value : String(value) };
    }
    if (Array.isArray(value)) return { arrayValue: { values: (value as (string | number | boolean)[]).map(toAnyValue) } };
    return {};
}

export function toKeyValues(attributes: Attributes, samplingRatio?: number): Json[] {
    const list: Json[] = [];
    for (const key of Object.keys(attributes || {})) {
        const value = attributes[key];
        if (value != null) list.push({ key, value: toAnyValue(value) });
    }
    const ratio = samplingRatioOf(attributes, samplingRatio);
    if (ratio !== undefined) list.push({ key: SAMPLING_RATIO_ATTRIBUTE, value: { doubleValue: ratio } });
    return list;
}

function scopeJson(name: string, version?: string): Json {
    return version ? { name, version } : { name };
}

function spanJson(span: SpanRecord, samplingRatio?: number): Json {
    const json: Json = {
        traceId: span.traceId,
        spanId: span.spanId,
    };
    if (span.parentSpanId) json.parentSpanId = span.parentSpanId;
    json.flags = 1;
    json.name = span.name;
    json.kind = span.kind;
    json.startTimeUnixNano = msToNanosString(span.startTime);
    json.endTimeUnixNano = msToNanosString(span.endTime);
    json.attributes = toKeyValues(span.attributes, ratioOf(span, samplingRatio));
    if (span.events && span.events.length) {
        json.events = span.events.map(e => ({ timeUnixNano: msToNanosString(e.time), name: e.name, attributes: toKeyValues(e.attributes) }));
    }
    const status: Json = {};
    if (span.status && span.status.message) status.message = span.status.message;
    if (span.status && span.status.code) status.code = span.status.code;
    json.status = status;
    return json;
}

function logJson(log: LogRecord, samplingRatio?: number): Json {
    const json: Json = {
        timeUnixNano: msToNanosString(log.time),
        observedTimeUnixNano: msToNanosString(log.time),
        severityNumber: log.severityNumber,
        severityText: log.severityText,
        body: toAnyValue(log.body),
        attributes: toKeyValues(log.attributes, ratioOf(log, samplingRatio)),
    };
    if (log.traceId) {
        json.flags = 1;
        json.traceId = log.traceId;
    }
    if (log.spanId) json.spanId = log.spanId;
    if (log.eventName) json.eventName = log.eventName;
    return json;
}

/** Builds an ExportTraceServiceRequest JSON object; `samplingRatio` is the ratio the page keeps its sessions at, under a record's own. */
export function tracesToJson(resource: Attributes, spans: SpanRecord[], scopeVersion?: string, samplingRatio?: number): Json {
    return {
        resourceSpans: [{
            resource: { attributes: toKeyValues(resource) },
            scopeSpans: groupByScope(spans).map(([scope, records]) => ({ scope: scopeJson(scope, scopeVersion), spans: records.map(span => spanJson(span, samplingRatio)) })),
        }],
    };
}

/** Builds an ExportLogsServiceRequest JSON object; `samplingRatio` is the ratio the page keeps its sessions at, under a record's own. */
export function logsToJson(resource: Attributes, logs: LogRecord[], scopeVersion?: string, samplingRatio?: number): Json {
    return {
        resourceLogs: [{
            resource: { attributes: toKeyValues(resource) },
            scopeLogs: groupByScope(logs).map(([scope, records]) => ({ scope: scopeJson(scope, scopeVersion), logRecords: records.map(log => logJson(log, samplingRatio)) })),
        }],
    };
}
