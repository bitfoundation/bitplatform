import { Features } from './features';
import type { Attributes } from './model';

// Mirrors C# BelemetryBrowserConfig (serialized camelCase). See "Browser config" in CLAUDE.md.

export interface ServiceConfig {
    name: string;
    version: string | null;
    namespace: string | null;
    instanceId: string | null;
    environment: string | null;
}

export interface OtlpExporterConfig {
    type: 'otlp';
    endpoint?: string | null;
    tracesEndpoint?: string | null;
    logsEndpoint?: string | null;
    protocol?: 'http/protobuf' | 'http/json' | null;
    headers?: Record<string, string> | null;
    compression?: 'none' | 'gzip' | null;
    /** The `Signals` bits sent to this exporter (traces 1, logs 2); null or absent means both. */
    signals?: number | null;
}

export interface AzureMonitorExporterConfig {
    type: 'azureMonitor';
    connectionString: string;
    maskIp?: boolean | null;
    compression?: 'none' | 'gzip' | null;
    /** The `Signals` bits sent to this exporter (traces 1, logs 2); null or absent means both. */
    signals?: number | null;
}

export interface SentryExporterConfig {
    type: 'sentry';
    /** The project's DSN (`https://{public key}@{host}/{project id}`); a legacy secret key is ignored. */
    dsn: string;
    /** The release of every event; absent takes `{service.name}@{service.version}` of the resource. */
    release?: string | null;
    /** The least severe record that becomes an event (an OTLP severity number); absent means ERROR (17), 0 all. */
    minimumSeverity?: number | null;
    /** Whether Sentry is told not to infer the user's IP address (`sdk.settings.infer_ip = never`). Default true. */
    maskIp?: boolean | null;
    compression?: 'none' | 'gzip' | null;
}

export interface ConsoleExporterConfig {
    type: 'console';
}

export type ExporterConfig = OtlpExporterConfig | AzureMonitorExporterConfig | SentryExporterConfig | ConsoleExporterConfig;

export interface ConsentConfig {
    default: number;
    persist: boolean;
    honorGlobalPrivacyControl: boolean;
    pendingLimit: number;
}

export interface PageViewsConfig {
    trackHashChanges: boolean;
    /** Whether the time spent on each page is recorded (`browser.page_visit_time`). */
    trackVisitTime: boolean;
    /**
     * The app's route templates (`/orders/{id:int}`, relative to the `<base href>`), which a page's path is matched
     * against for its `url.template`, as the Blazor router matches them. .NET lists the `@page` routes it finds, each as
     * its segments (`["orders", "{id:int}"]`), which `resolveConfig` joins back.
     */
    routes: string[];
}

export interface InteractionsConfig {
    events: string[];
    captureText: boolean;
    maxTextLength: number;
    /** Whether 3 clicks on one element within a second also emit a `browser.rage_click` event. */
    rageClicks: boolean;
}

export interface PerformanceConfig {
    webVitals: boolean;
    documentLoad: boolean;
    resources: boolean;
    longTasks: boolean;
}

export interface DependenciesConfig {
    fetch: boolean;
    xhr: boolean;
    propagateTraceContextTo: string[];
    ignoreUrls: string[];
}

export interface ErrorsConfig {
    ignoreMessages: string[];
    /** How long an error identical to one just recorded is suppressed; 0 records every occurrence. */
    duplicateWindowMs: number;
    /** The most error records per minute (with a burst of as many); 0 is unlimited. */
    maxPerMinute: number;
}

export interface LogsConfig {
    captureConsole: boolean;
    consoleLevels: string[];
}

export interface PrivacyConfig {
    redactQueryParameters: string[];
    stripQueryString: boolean;
    stripFragment: boolean;
    scrubPatterns: boolean;
    collectUserAgent: boolean;
    /** Attribute keys removed from every record (exact match). */
    blockedAttributes: string[];
    /** Attribute names whose values become REDACTED: the whole key or its last segment, case-insensitive; `prefix*`. */
    redactedAttributes: string[];
}

export interface SessionConfig {
    inactivityTimeoutMinutes: number;
    maxDurationMinutes: number;
}

export interface SamplingConfig {
    /** The fraction of sessions kept, whole (C# `SessionSampleRatio`). */
    sessionRatio: number;
    /**
     * The fraction of the records of a kept session kept, by trace (else by session id), besides those a keep rule
     * keeps: errors, failed spans, slow spans and poor web vitals (C# `RecordSampleRatio`).
     */
    recordRatio: number;
    /** A span lasting this long or longer is kept whatever `recordRatio` says; 0 turns the rule off (C# `SlowSpanThreshold`). */
    slowSpanMs: number;
}

export interface BatchConfig {
    maxQueueSize: number;
    maxBatchSize: number;
    flushIntervalMs: number;
}

export interface PersistenceConfig {
    enabled: boolean;
    maxBytes: number;
    maxAgeHours: number;
    /** How often the stored requests are retried while the page is open (also on start and when back online). */
    retryIntervalMs: number;
}

/** Production diagnostics (C# BelemetryDiagnosticsOptions); absent from the config unless enabled. */
export interface DiagnosticsConfig {
    enabled: boolean;
    maxEvents: number;
    /** The C# BelemetryDiagnosticCategories bits recorded. */
    categories: number;
    includeSuccessfulActivity: boolean;
    includeLogMessages: boolean;
    /** Whether the timeline survives a reload of the tab (sessionStorage, while Persistence is granted). */
    persist: boolean;
    /** Whether a JS error is offered to .NET as an automatic capture trigger. */
    triggerBrowserErrors: boolean;
    allowedQueryParameters: string[];
}

export interface ResolvedConfig {
    service: ServiceConfig;
    resource: Attributes;
    sdkVersion: string;
    transport: 'direct' | 'relay';
    exporters: ExporterConfig[];
    features: number;
    consent: ConsentConfig;
    pageViews: PageViewsConfig;
    interactions: InteractionsConfig;
    performance: PerformanceConfig;
    dependencies: DependenciesConfig;
    errors: ErrorsConfig;
    logs: LogsConfig;
    privacy: PrivacyConfig;
    session: SessionConfig;
    sampling: SamplingConfig;
    batch: BatchConfig;
    persistence: PersistenceConfig;
    /** The longest string kept in an attribute, a body or a status message; 0 keeps strings whole. */
    maxValueLength: number;
    debug: boolean;
    diagnostics: DiagnosticsConfig;
}

type Section<T> = T extends unknown[] ? T : T extends object ? { [P in keyof T]?: T[P] | null } : T;

/** The config as it arrives from .NET or the page: every field optional, nulls mean "use the default". */
export type BelemetryConfig = { [K in keyof ResolvedConfig]?: Section<ResolvedConfig[K]> | null };

export function createDefaults(): ResolvedConfig {
    return {
        service: { name: 'unknown_service:webjs', version: null, namespace: null, instanceId: null, environment: null },
        resource: {},
        sdkVersion: '0.0.0',
        transport: 'direct',
        exporters: [],
        features: Features.All,
        consent: { default: Features.None, persist: true, honorGlobalPrivacyControl: true, pendingLimit: 500 },
        pageViews: { trackHashChanges: false, trackVisitTime: false, routes: [] },
        interactions: { events: ['click'], captureText: false, maxTextLength: 64, rageClicks: true },
        performance: { webVitals: true, documentLoad: true, resources: false, longTasks: false },
        dependencies: { fetch: true, xhr: true, propagateTraceContextTo: ['same-origin'], ignoreUrls: ['/_framework/', '/_blazor', '/_content/'] },
        errors: { ignoreMessages: ['ResizeObserver loop', '^Script error\\.?$'], duplicateWindowMs: 5000, maxPerMinute: 100 },
        logs: { captureConsole: false, consoleLevels: ['error', 'warn'] },
        privacy: {
            redactQueryParameters: ['token', 'code', 'password', 'pwd', 'secret', 'key', 'apikey', 'api_key', 'auth', 'authorization', 'session', 'sid', 'sig',
                'signature', 'email', 'access_token', 'id_token', 'refresh_token', 'x-amz-signature', 'x-amz-credential', 'x-amz-security-token',
                'x-goog-signature', 'x-goog-credential'],
            stripQueryString: false,
            stripFragment: true,
            scrubPatterns: true,
            collectUserAgent: true,
            blockedAttributes: [],
            redactedAttributes: ['password', 'passwd', 'pwd', 'secret', 'client_secret', 'token', 'access_token', 'refresh_token', 'id_token',
                'apikey', 'api_key', 'x-api-key', 'authorization', 'proxy-authorization', 'cookie', 'set-cookie'],
        },
        session: { inactivityTimeoutMinutes: 30, maxDurationMinutes: 1440 },
        sampling: { sessionRatio: 1, recordRatio: 1, slowSpanMs: 3000 },
        batch: { maxQueueSize: 1024, maxBatchSize: 100, flushIntervalMs: 5000 },
        persistence: { enabled: true, maxBytes: 1048576, maxAgeHours: 48, retryIntervalMs: 60000 },
        maxValueLength: 32768,
        debug: false,
        diagnostics: {
            enabled: false, maxEvents: 200, categories: 1023, includeSuccessfulActivity: true, includeLogMessages: false, persist: false,
            triggerBrowserErrors: false, allowedQueryParameters: [],
        },
    };
}

/** Merges a (partial) config over the defaults, one level deep. Null and undefined values keep the default. */
export function resolveConfig(input?: BelemetryConfig | null): ResolvedConfig {
    const target = createDefaults() as unknown as Record<string, unknown>;
    const source = (input || {}) as Record<string, unknown>;
    for (const key of Object.keys(source)) {
        const value = source[key];
        if (value == null) continue;
        const current = target[key];
        if (isPlainObject(current) && isPlainObject(value)) {
            for (const prop of Object.keys(value)) {
                if (value[prop] != null) current[prop] = value[prop];
            }
        } else {
            target[key] = value;
        }
    }
    const config = target as unknown as ResolvedConfig;
    // Numbers, as isSessionSampled and shouldSample compare them and the Azure Monitor sampleRate reads them ('0.25'
    // samples a quarter).
    if (isPlainObject(config.sampling)) {
        config.sampling.sessionRatio = Number(config.sampling.sessionRatio);
        config.sampling.recordRatio = Number(config.sampling.recordRatio);
        config.sampling.slowSpanMs = Number(config.sampling.slowSpanMs);
    }
    // .NET writes each route as its segments: a path in the page's config is a link to a search engine, which would
    // request `/orders/{id:int}` as it is.
    if (isPlainObject(config.pageViews) && Array.isArray(config.pageViews.routes)) {
        config.pageViews.routes = (config.pageViews.routes as unknown[]).map(route =>
            Array.isArray(route) ? '/' + route.join('/') : route) as string[];
    }
    return config;
}

function isPlainObject(value: unknown): value is Record<string, unknown> {
    return typeof value === 'object' && value !== null && !Array.isArray(value);
}
