import type { ResolvedConfig } from './config';
import type { ConsentManager, ConsentMark } from './consent';
import { Features } from './features';
import { ErrorLimiter, limitRecord } from './limits';
import { debug } from './log';
import { hasException, isExceptionEvent, isSpan, type Attributes, type RecordBatch, type SpanRecord, type TelemetryRecord } from './model';
import { applyPrivacy, isBlocked } from './privacy';
import { exportRatio, isAlwaysKept, recordRatio, type Sampler } from './sampling';
import { isSessionSampled, type SessionManager } from './session';
import { countDropped } from './stats';

/**
 * Where batches go: the exporters (direct) or .NET (relay). `mark` is the consent the batch left the queue under: a
 * request built from it is withdrawn once one of its features is revoked, during a compression or a retry.
 */
export type Sink = (batch: RecordBatch, unload: boolean, mark: ConsentMark) => Promise<void>;

/**
 * The app's own processing of a record (`addProcessor`), run as the record is handed to the exporters: it may change
 * the record in place, and return `false` to drop it. It must be fast and synchronous - during unload nothing else runs.
 */
export type Processor = (record: TelemetryRecord) => boolean | void;

/**
 * session sampling -> consent check -> error limits -> privacy -> value length limit -> enrichment -> record sampling ->
 * bounded queue -> batches. Records of
 * features the user has not decided on yet are held by the consent manager; records the user (or the configuration)
 * does not allow are dropped.
 */
export class Pipeline {
    private queue: TelemetryRecord[] = [];
    private timer: ReturnType<typeof setTimeout> | null = null;
    private soon = false;
    private errors: ErrorLimiter;
    private failedProcessors: Processor[] = [];
    private failedSampler: Sampler | null = null;

    /** Null holds the queue (relay transport before .NET attached). */
    sink: Sink | null = null;

    /** The app's processors, in order (shared with the module, so they can be added before start). */
    processors: Processor[] = [];

    /** The app's sampler (`setSampler`; read from the module, so it can be set before start), or null. */
    sampler: () => Sampler | null = () => null;

    /** Attributes the app set for every record (`setAttributes`); a record's own attributes win. */
    attributes: Attributes = {};

    /** The diagnostic timeline's tap: every record accepted (after consent, error limits and privacy), sampled or not. */
    onRecord: ((record: TelemetryRecord) => void) | null = null;

    /** Told about a record an app processor dropped (the diagnostic timeline forgets it too). */
    onFiltered: ((record: TelemetryRecord) => void) | null = null;

    // Each record is processed once, whether the export or the diagnostic timeline asks first.
    private processed = new WeakMap<TelemetryRecord, boolean>();

    constructor(public config: ResolvedConfig, private consent: ConsentManager, private session: SessionManager, public resource: Attributes) {
        this.errors = new ErrorLimiter(config.errors);
    }

    get size(): number {
        return this.queue.length;
    }

    /** Entry point of every record. Never throws. */
    emit(record: TelemetryRecord): void {
        try {
            if (!(this.config.features & record.feature)) return;
            const sessionId = this.session.id();
            // A session sampled out of the export still keeps its diagnostic timeline: it never leaves the page unasked.
            const sampled = isSessionSampled(sessionId, this.config.sampling.sessionRatio);
            if (!sampled && !this.onRecord) {
                countDropped('sampled_out');
                return;
            }
            if (!(this.consent.collectable() & record.feature)) {
                countDropped('not_consented');
                return;
            }
            // An error thrown in a loop would fill the queue and evict everything else.
            if (record.feature === Features.Errors && !isSpan(record) && !this.errors.allow(record)) {
                countDropped('error_limit');
                return;
            }
            // Before privacy: the app's context (a tenant, a feature flag) is scrubbed like everything else.
            for (const key of Object.keys(this.attributes)) {
                if (!(key in record.attributes)) record.attributes[key] = this.attributes[key];
            }
            // Before privacy and the length limit: a blocked or cut `web_vital.rating` or exception attribute must not
            // turn off a keep rule (the exported record still goes without what they removed or cut).
            const alwaysKept = sampled && isAlwaysKept(record, this.config.sampling.slowSpanMs);
            applyPrivacy(record, this.config.privacy);
            // After privacy, so a cut never hides an e-mail address from the scrubber.
            limitRecord(record, this.config.maxValueLength);
            this.setId(record, 'session.id', sessionId);
            // After privacy and the length limit, as the app's sampler sees the record; the keep rules, which may read
            // values those changed, were read from the record as emitted.
            const ratio = sampled ? this.sample(record, sessionId, alwaysKept) : 0;
            if (!ratio) {
                // Never exported, so never processed at export: the app's processors run now, as the timeline's records
                // must have been through them (one that drops the record keeps it off the timeline too).
                if (this.onRecord && this.process(record)) this.onRecord(record);
                countDropped('sampled_out');
                return;
            }
            if (ratio < 1) record.samplingRatio = ratio;
            if (this.onRecord) this.onRecord(record);
            if (this.consent.isGranted(record.feature)) this.enqueue(record);
            else this.consent.hold(record);
        } catch (e) {
            debug('emit failed', e);
        }
    }

    /**
     * The ratio a record of a kept session is exported at, or 0 to drop it: the built-in record decision
     * (`sampling.recordRatio` and the keep rules), which the app's sampler may override.
     */
    private sample(record: TelemetryRecord, sessionId: string, alwaysKept: boolean): number {
        const sampling = this.config.sampling;
        let decided = recordRatio(record, sessionId, sampling, alwaysKept);
        let byApp = false;
        const sampler = this.sampler();
        if (sampler) {
            try {
                const answer = sampler(record, decided);
                // An answer equal to the built-in decision (the ratio handed back) leaves it: it is not the app's own.
                if (answer === true) {
                    byApp = decided !== 1;
                    decided = 1;
                } else if (answer === false) {
                    decided = 0;
                } else if (typeof answer === 'number' && !isNaN(answer) && answer !== decided) {
                    decided = answer;
                    byApp = true;
                }
            } catch (e) {
                // The built-in decision stands; said once per sampler.
                if (this.failedSampler !== sampler) {
                    this.failedSampler = sampler;
                    debug('sampler failed', e);
                }
            }
        }
        return exportRatio(record, sampling.sessionRatio, decided, byApp);
    }

    /** Queues an allowed record (also used for the records released by a consent decision). */
    enqueue(record: TelemetryRecord): void {
        if (this.session.userTracking) {
            const pseudo = this.session.pseudoId;
            const user = this.session.userId;
            if (pseudo) this.setId(record, 'enduser.pseudo.id', pseudo);
            if (user) this.setId(record, 'user.id', user);
        }
        this.queue.push(record);
        const batch = this.config.batch;
        if (this.queue.length > batch.maxQueueSize) countDropped('queue_full', this.queue.splice(0, this.queue.length - batch.maxQueueSize).length);
        if (this.queue.length >= batch.maxBatchSize) {
            if (!this.soon) {
                this.soon = true;
                setTimeout(() => {
                    this.soon = false;
                    this.flush();
                }, 0);
            }
        } else if (!this.timer) {
            this.timer = setTimeout(() => {
                this.timer = null;
                this.flush();
            }, batch.flushIntervalMs);
        }
    }

    /** Adds an id after privacy, which leaves the ids alone - unless the operator blocked it. */
    private setId(record: TelemetryRecord, key: string, value: string): void {
        if (!isBlocked(key, this.config.privacy)) record.attributes[key] = value;
    }

    /** Drops the queued records of revoked features (and the user ids when user tracking is revoked). */
    purge(revoked: number): void {
        if (!revoked) return;
        const before = this.queue.length;
        this.queue = this.queue.filter(r => (r.feature & revoked) === 0);
        countDropped('consent_revoked', before - this.queue.length);
        if (revoked & Features.UserTracking) {
            for (const record of this.queue) {
                delete record.attributes['enduser.pseudo.id'];
                delete record.attributes['user.id'];
            }
        }
    }

    /** Hands every queued record to the sink in batches of `maxBatchSize`. */
    flush(unload = false): Promise<void> {
        if (this.timer) {
            clearTimeout(this.timer);
            this.timer = null;
        }
        const sink = this.sink;
        if (!sink || !this.queue.length) return Promise.resolve();
        const sends: Promise<void>[] = [];
        const size = Math.max(1, this.config.batch.maxBatchSize);
        while (this.queue.length) {
            const batch: RecordBatch = { resource: this.resource, spans: [], logs: [] };
            // With UserTracking while the ids are added: a revoke of it withdraws the batch too.
            let features = this.session.userTracking ? Features.UserTracking : 0;
            for (const record of this.queue.splice(0, size)) {
                if (!this.process(record)) continue;
                features |= record.feature;
                if (isSpan(record)) {
                    if (this.prepareExceptionEvents(record)) features |= Features.Errors;
                    batch.spans.push(record);
                } else {
                    batch.logs.push(record);
                }
            }
            if (!batch.spans.length && !batch.logs.length) continue;
            try {
                // As it leaves the queue, which a revoke purges: a revoke from here on is one the batch escaped.
                sends.push(Promise.resolve(sink(batch, unload, this.consent.mark(features))).catch(e => debug('export failed', e)));
            } catch (e) {
                debug('export failed', e);
            }
        }
        return Promise.all(sends).then(() => undefined);
    }

    /**
     * The exceptions on a span (`isExceptionEvent`) are Errors records, as in C# (`PrepareExceptionEvents`). The script's
     * instrumentations record none, but an app processor may add one, so this runs after the processors: without Errors
     * they come off the span, and the error limits apply to the rest (`limited`: still on the span, but no Azure Monitor
     * item; relayed to .NET with the flag). True when any stays, for the batch's mark: a revoke of Errors withdraws it.
     */
    private prepareExceptionEvents(span: SpanRecord): boolean {
        const events = span.events;
        if (!events || !events.some(isExceptionEvent)) return false;
        if (!this.consent.isGranted(Features.Errors)) {
            span.events = events.filter(event => !isExceptionEvent(event));
            return false;
        }
        for (const event of events) {
            // A stack trace alone is Errors data, but no error record of its own.
            if (isExceptionEvent(event) && hasException(event.attributes) && !this.errors.allowException(span.scope, event.attributes)) event.limited = true;
        }
        return true;
    }

    /**
     * Runs the app's processors on a record; false drops it. Run here, at export, rather than when the record is
     * emitted, so a processor added right after the script started still sees the initial page view.
     */
    private process(record: TelemetryRecord): boolean {
        const known = this.processed.get(record);
        if (known !== undefined) return known;
        const kept = this.runProcessors(record);
        this.processed.set(record, kept);
        if (!kept && this.onFiltered) this.onFiltered(record);
        return kept;
    }

    /**
     * Runs the app's processors on one record now (memoized: the export gets the same answer); false when one dropped
     * it. What depends on the processors' verdict before the export (a diagnostic trigger) asks here.
     */
    keeps(record: TelemetryRecord): boolean {
        try {
            return this.process(record);
        } catch (e) {
            debug('processing failed', e);
            return false;
        }
    }

    /** Runs the processors on the queued records now (memoized), so the diagnostic timeline reflects them before export. */
    processQueued(): void {
        for (const record of this.queue) this.process(record);
    }

    private runProcessors(record: TelemetryRecord): boolean {
        for (const processor of this.processors) {
            try {
                if (processor(record) === false) {
                    countDropped('filtered');
                    return false;
                }
            } catch (e) {
                // Skipped for this record, as in .NET; said once per processor.
                if (this.failedProcessors.indexOf(processor) < 0) {
                    this.failedProcessors.push(processor);
                    debug('processor failed', e);
                }
            }
        }
        return true;
    }
}
