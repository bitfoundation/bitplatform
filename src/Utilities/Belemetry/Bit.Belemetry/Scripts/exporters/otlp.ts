import type { OtlpExporterConfig } from '../config';
import type { ConsentMark } from '../consent';
import type { Transport } from '../transport';
import { gzip } from '../transport';
import { Signals, signalsOf, type Exporter } from './exporter';
import { logsToJson, tracesToJson } from './otlp-json';
import { encodeLogs, encodeTraces } from './otlp-proto';
import { encodeUtf8 } from './protobuf';

export const DEFAULT_OTLP_ENDPOINT = 'http://localhost:4318';

/** Resolves the signal URLs: `tracesEndpoint`/`logsEndpoint` verbatim, otherwise `endpoint` + `/v1/<signal>`. */
export function otlpUrls(config: OtlpExporterConfig): { base: string; traces: string; logs: string } {
    const base = (config.endpoint || DEFAULT_OTLP_ENDPOINT).replace(/\/+$/, '');
    return { base, traces: config.tracesEndpoint || base + '/v1/traces', logs: config.logsEndpoint || base + '/v1/logs' };
}

/**
 * `sessionRatio` (`sampling.sessionRatio`) is the ratio the page keeps its sessions at; a record's own `samplingRatio`
 * (its session's and its record sampling) takes its place. Below 1, a record carries the ratio as
 * `belemetry.sampling.ratio`, so a backend can count each one for those dropped. Undefined writes none.
 */
export function createOtlpExporter(config: OtlpExporterConfig, transport: Transport, sdkVersion: string, sessionRatio?: number): Exporter {
    const urls = otlpUrls(config);
    const json = config.protocol === 'http/json';
    const contentType = json ? 'application/json' : 'application/x-protobuf';
    const compress = config.compression === 'gzip';
    const signals = signalsOf(config);

    const send = async (url: string, body: Uint8Array, unload: boolean, mark: ConsentMark | undefined): Promise<void> => {
        let payload = body;
        let encoding: string | null = null;
        // Compression is async, and nothing async survives unload, so unload batches go uncompressed.
        if (compress && !unload) {
            const zipped = await gzip(body);
            if (zipped) {
                payload = zipped;
                encoding = 'gzip';
            }
        }
        transport.send({ exporter: 'otlp', url, contentType, contentEncoding: encoding, headers: config.headers, body: payload, raw: encoding ? body : null }, unload, mark);
    };

    return {
        urls: [urls.base, urls.traces, urls.logs],
        headers: config.headers,
        export(batch, unload, mark) {
            // Both sends start synchronously (no await in between), which matters during unload.
            const sends: Promise<void>[] = [];
            if (batch.spans.length && (signals & Signals.Traces)) {
                const body = json ? encodeUtf8(JSON.stringify(tracesToJson(batch.resource, batch.spans, sdkVersion, sessionRatio))) : encodeTraces(batch.resource, batch.spans, sdkVersion, sessionRatio);
                sends.push(send(urls.traces, body, unload, mark));
            }
            if (batch.logs.length && (signals & Signals.Logs)) {
                const body = json ? encodeUtf8(JSON.stringify(logsToJson(batch.resource, batch.logs, sdkVersion, sessionRatio))) : encodeLogs(batch.resource, batch.logs, sdkVersion, sessionRatio);
                sends.push(send(urls.logs, body, unload, mark));
            }
            return Promise.all(sends).then(() => undefined);
        },
    };
}
