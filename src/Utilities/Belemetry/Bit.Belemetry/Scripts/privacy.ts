import type { PrivacyConfig } from './config';
import { isSpan, type Attributes, type TelemetryRecord } from './model';

// Attributes that hold URLs: their query parameters and fragment are redacted before scrubbing. "Uri" is the URL of
// HttpClient's own logs; "http.target" (the old conventions' request target) is a path with its query. The C# list.
const HTTP_TARGET = 'http.target';
const URL_ATTRIBUTES = ['url.full', 'page.referrer', 'url.original', 'http.url', HTTP_TARGET, 'Uri'];

// Attributes added by the enrichment step after privacy: ids, never scrubbed - only blocked, by the operator's choice.
const ID_ATTRIBUTES = ['session.id', 'enduser.pseudo.id', 'user.id'];

/** Whether a key is one of `blockedAttributes` (exact, case-sensitive): removed from every record, and an id is not added. */
export function isBlocked(key: string, privacy: PrivacyConfig): boolean {
    const blocked = privacy.blockedAttributes;
    return !!blocked && blocked.length > 0 && blocked.indexOf(key) >= 0;
}

const BEARER = /\bBearer\s+[A-Za-z0-9\-._~+/]+=*/gi;
// The two halves of a bearer token that a URL's end parted. The token can be on the next line, unless that is a stack's: a
// frame ("at f (", "f@" before its URL) or one of .NET's markers ("--->", "--- End of ...").
const BEARER_AT_END = /\bBearer$/i;
const TOKEN_AT_START = /^(?:[ \t]+|\s+(?!at |---|(?:[^\n@*]*\*)?[^\s@]*@(?:blob:)?$))[A-Za-z0-9\-._~+/]+=*/;
const JWT = /\beyJ[A-Za-z0-9_-]+\.[A-Za-z0-9_-]+\.[A-Za-z0-9_-]*/g;
const EMAIL = /[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}/g;
const CARD = /\b\d(?:[ -]?\d){12,18}\b/g;
// Built with the constructor because lookbehind needs ES2018 regex support that the ES2019 tsc/esbuild target
// would otherwise reject or warn about in a literal. It keeps .NET assembly versions ("Version=10.0.0.0") in stack
// traces intact, matching the C# scrubber.
const IPV4 = new RegExp('(?<!Version=)\\b(?:(?:25[0-5]|2[0-4]\\d|1?\\d?\\d)\\.){3}(?:25[0-5]|2[0-4]\\d|1?\\d?\\d)\\b', 'g');

/** The Luhn checksum used by payment card numbers. */
export function luhn(digits: string): boolean {
    let sum = 0;
    let double = false;
    for (let i = digits.length - 1; i >= 0; i--) {
        let d = digits.charCodeAt(i) - 48;
        if (d < 0 || d > 9) return false;
        if (double) {
            d *= 2;
            if (d > 9) d -= 9;
        }
        sum += d;
        double = !double;
    }
    return sum % 10 === 0;
}

/**
 * Whether digits read as a payment card number: Luhn-valid, and neither starting with 0 (no card issuer's number does)
 * nor one digit repeated - an all-zero id (a W3C parent id) passes the checksum. Matches the C# side.
 */
export function isCardNumber(digits: string): boolean {
    return luhn(digits) && digits.charAt(0) !== '0' && !/^(\d)\1*$/.test(digits);
}

const BEARER_WORD = /bearer/i;
const ABSOLUTE = /^https?:\/\//i;
const QUERY_FRAGMENT_OR_CREDENTIALS = /[?#@]/;

/**
 * Replaces bearer tokens, JWTs, emails, card numbers (Luhn-valid, 13-19 digits) and IPv4 addresses, in that order
 * (the C# scrubber's order too, so both sides give the same text).
 */
export function scrub(text: string, addresses = true): string {
    if (!text) return text;
    // Every string attribute goes through here and most match no pattern at all: a scan per pattern is far cheaper
    // than running its regex.
    if (BEARER_WORD.test(text)) text = text.replace(BEARER, 'Bearer [token]');
    if (text.indexOf('eyJ') >= 0) text = text.replace(JWT, '[jwt]');
    if (text.indexOf('@') >= 0) text = text.replace(EMAIL, '[email]');
    // A card number needs 13 digits and an IPv4 address 3 dots: most values with a number in them have neither, and
    // one pass over them is cheaper than the two regexes (as in the C# scrubber).
    let digits = 0;
    let dots = 0;
    for (let i = 0; i < text.length; i++) {
        const c = text.charCodeAt(i);
        if (c >= 48 && c <= 57) digits++;
        else if (c === 46) dots++;
    }
    if (digits >= 13) {
        text = text.replace(CARD, match => {
            const cardDigits = match.replace(/[ -]/g, '');
            return cardDigits.length >= 13 && cardDigits.length <= 19 && isCardNumber(cardDigits) ? '[card]' : match;
        });
    }
    if (addresses && digits >= 4 && dots >= 3) text = text.replace(IPV4, '[ip]');
    return text;
}

/**
 * Whether a key names a version (`version` as its last segment, or ending in `_version` or a PascalCase `Version`):
 * its four-part values are versions, not addresses. Matches the C# side.
 */
export function isVersionKey(key: string): boolean {
    const last = key.slice(key.lastIndexOf('.') + 1);
    return last.toLowerCase() === 'version' || /_version$/i.test(key) || /Version$/.test(key);
}

let names: { source: string[] | undefined; map: Record<string, true> } | null = null;

// Built once per configured list, not once per URL. Without a prototype, so a parameter named like one of its members
// ("constructor", "__proto__") is not found in every map.
function redactionNames(privacy: PrivacyConfig): Record<string, true> {
    if (names && names.source === privacy.redactQueryParameters) return names.map;
    const map: Record<string, true> = Object.create(null);
    for (const name of privacy.redactQueryParameters || []) map[String(name).toLowerCase()] = true;
    names = { source: privacy.redactQueryParameters, map };
    return map;
}

// What a parameter starts after, and what ends its name: as given, or percent-encoded, more than once too ("%253F").
const QUERY_SEPARATOR = /[?&#]|%(?:25)*(?:3F|26|23)/gi;
const QUERY_EQUALS = /=|%(?:25)*3D/i;
const QUERY_NAME_END = /[?&#=]|%(?:25)*(?:3F|26|23|3D)/gi;
// Where the parameters of a URL that a path holds start.
const QUERY_START = /[?#]|%(?:25)*(?:3F|23)/i;
// The "://" of a URL within one. Encoders differ in what they leave as it is: "https:%2F%2F" and "https%3A//" are both sent.
const HELD_SCHEME = /(:|%(?:25)*3A)(\/|%(?:25)*2F)(\/|%(?:25)*2F)/gi;
// What ends the credentials of a URL within one, or its authority.
const HELD_AUTHORITY = /[@/?#&+ \t\r\n]|%(?:25)*(?:40|2F|3F|23|26|20|09|0A|0D)/gi;

/** A parameter's name, decoded once and once more per encoding of the URL it is in. */
function decodeName(name: string, level: number): string {
    name = name.replace(/\+/g, ' ');
    try {
        for (let i = 0; i <= Math.min(level, 4) && name.indexOf('%') >= 0; i++) name = decodeURIComponent(name);
    } catch {
        // Keep what it is.
    }
    return name;
}

/**
 * Replaces the value of every configured parameter in a query string or fragment (`?a=1&b=2`, `#a=1`, `a=1`), and in the
 * URLs its other parameters hold, as given (`next=https://host/a?token=...`) or percent-encoded, more than once too
 * (`returnUrl=%2Fcallback%3Fcode%3D...`). Matches the C# side.
 */
export function redactQuery(query: string, names: Record<string, true>): string {
    let result = '';
    let copied = 0; // What precedes it is in the result already.
    let hidden = -1; // How often the redacted parameter whose value is being passed over is encoded; -1 for none.
    let separator = 0;
    let start = 0;
    let level = 0;
    let isParameter = false;

    // Redacts the parameter if what precedes its '=' is a configured name.
    const redact = (equals: number, length: number): boolean => {
        if (names[decodeName(query.slice(start, equals), level).toLowerCase()] !== true) return false;
        result += query.slice(copied, equals + length) + 'REDACTED';
        hidden = level;
        return true;
    };

    // What is between two separators: a parameter, or a path.
    const part = (end: number) => {
        if (hidden >= 0) {
            // A value ends at the next parameter of its own URL, or of one that holds it: a '?', a '#' ("password=pa#ss") or a
            // separator encoded once more is part of it.
            if (!isParameter || level > hidden) return;
            hidden = -1;
            copied = separator;
        }
        const equals = QUERY_EQUALS.exec(query.slice(start, end));
        if (equals && (redact(start + equals.index, equals[0].length) || (equals[0].length - 1) / 2 <= level)) return;
        // What is encoded once more than the parameter can be part of its name ("a%26b=" is that of "a&b"): it ends at the
        // parameter's own '='.
        QUERY_NAME_END.lastIndex = start;
        for (let next = QUERY_NAME_END.exec(query); next; next = QUERY_NAME_END.exec(query)) {
            if ((next[0].length - 1) / 2 > level) continue;
            if (/[=D]$/i.test(next[0])) redact(next.index, next[0].length);
            return;
        }
    };

    QUERY_SEPARATOR.lastIndex = 0;
    for (let next = QUERY_SEPARATOR.exec(query); next; next = QUERY_SEPARATOR.exec(query)) {
        part(next.index);
        separator = next.index;
        start = next.index + next[0].length;
        level = (next[0].length - 1) / 2;
        isParameter = /[&6]$/.test(next[0]);
    }
    part(query.length);
    return hidden >= 0 ? result : result + query.slice(copied);
}

/**
 * Redacts the parameters of a URL that a path holds (`/login/%2Fcallback%3Fcode%3D...`): they start at its question mark or
 * its number sign, before which nothing is a parameter. A decoded path has them as given. Matches the C# side.
 */
function redactPath(path: string, privacy: PrivacyConfig): string {
    const start = path.search(QUERY_START);
    return start < 0 ? path : path.slice(0, start) + redactQuery(path.slice(start), redactionNames(privacy));
}

/**
 * Redacts the configured query parameters (case-insensitive, value replaced by `REDACTED`), removes credentials,
 * and strips the query string and the fragment when configured. Parameters in a kept fragment are redacted too
 * (OAuth implicit flows put tokens there). Relative URLs are resolved against the page.
 */
export function redactUrl(url: string, privacy: PrivacyConfig): string {
    if (!url) return url;
    url = withoutCredentials(url);
    // An absolute URL without a query, a fragment or credentials has nothing to redact but its path, and parsing it costs
    // more than the rest of the record's privacy rules together.
    if (ABSOLUTE.test(url) && !QUERY_FRAGMENT_OR_CREDENTIALS.test(url)) return redactGiven(url, privacy);
    let parsed: URL;
    try {
        parsed = new URL(url, typeof location !== 'undefined' ? location.href : undefined);
    } catch {
        return redactGiven(url, privacy);
    }
    if (parsed.username || parsed.password) {
        parsed.username = '';
        parsed.password = '';
    }
    const href = parsed.href;
    const search = parsed.search;
    const hash = parsed.hash;
    const base = mapAfterHost(href.slice(0, href.length - search.length - hash.length), path => redactPath(path, privacy));
    const names = redactionNames(privacy);
    return base + (privacy.stripQueryString ? '' : redactQuery(search, names)) + (privacy.stripFragment ? '' : redactQuery(hash, names));
}

// Kept verbatim, as the C# scrubber keeps them: the server that was called, not the user (an IP literal here is kept,
// as in the host of a URL); and the user agent, whose four-part versions ("Chrome/120.0.0.0") read as IPv4 addresses.
const HOST_ATTRIBUTES = ['server.address', 'user_agent.original'];

// A bare query string (without the `?`, per the conventions): its parameters are redacted like a URL's. ASP.NET
// Core's request logs call theirs QueryString (with the `?`), as C# knows.
const URL_QUERY = 'url.query';
const QUERY_ATTRIBUTES = [URL_QUERY, 'QueryString'];

// Attributes that hold a URL's path alone, which can hold a URL of its own: the page's path, its template (the path's when no
// route matches), and the paths of ASP.NET Core's request logs and scope. The C# list.
const PATH_ATTRIBUTES = ['url.path', 'url.template', 'Path', 'RequestPath'];

// A URL in free text: an absolute one (a scheme and "://"), or a relative path with a query (an encoded one too) after a space, a quote, a
// bracket, '=', ',' or ';' ("/callback?code=..."), up to whitespace, a double quote or an angle bracket. A comma before
// another absolute URL ends it ("https://a?x=1,https://b?token=2" is two). An apostrophe ends it only when one opened it
// ('https://x/a?token=1'): elsewhere it is part of the URL (https://x/O'Reilly?token=1). Built with the constructor for
// its lookbehinds, as IPV4 is. A scheme's length is bounded: without it, a long run of dotted text is scanned to its end
// from each of its words. It needs no word boundary before it, so a URL right after a long word or a digit is still one.
// A relative path without a query is matched too, up to an absolute URL in it, and passed over: left out, a long run of paths
// ("=/=/=/") is scanned to its end from each of its slashes. The C# UrlInTextRegex.
const SCHEME = '[A-Za-z][A-Za-z0-9+.-]{0,30}://';
const NEXT_URL = `,(?!${SCHEME})`;
const QUERY_START_IN_TEXT = '(?:\\?|%(?:25)*(?:3[Ff]|23))';
const QUOTED_URL = `(?<=')(?:${SCHEME}(?:[^\\s"'<>,]|${NEXT_URL})+|/[^\\s"'<>?#,]*${QUERY_START_IN_TEXT}(?:[^\\s"'<>,]|${NEXT_URL})+)`;
const BARE_URL = `(?<!')(?:${SCHEME}(?:[^\\s"<>,]|${NEXT_URL})+|(?<![^\\s"(\\[=,;])/[^\\s"<>?#,]*${QUERY_START_IN_TEXT}(?:[^\\s"<>,]|${NEXT_URL})+)`;
const QUOTED_PATH = `(?<=')/(?:(?!${SCHEME})[^\\s"'<>?#,])*`;
const BARE_PATH = `(?<!')(?<![^\\s"(\\[=,;])/(?:(?!${SCHEME})[^\\s"<>?#,])*`;
const URL_IN_TEXT = new RegExp(`${QUOTED_URL}|${BARE_URL}|${QUOTED_PATH}|${BARE_PATH}`, 'g');

// Attributes that hold free text, which gets a log body's rules. The C# KeyRule.Text.
const TEXT_ATTRIBUTES = ['exception.message', 'exception.stacktrace'];

// The line, and mostly a column, that end a stack frame's URL, with what closes the frame
// ("https://host/path?token=...:12:34)"): no part of the URL's last parameter. Too few digits for a card number, which is
// scrubbed.
const FRAME_POSITION = /:\d{1,9}(?::\d{1,9})?[),]*$/;
// A V8 frame up to its URL ("    at async Object.f [as g] (", "at eval (eval at f ("): a sentence can start with "at " too. The
// position of one without a function ("at https://...") has to have a column, as nothing else tells it from one.
const FRAME_START = /^\s*at (?:\S+ \(eval at )*(?:async )?(?:(?:(?:new|get|set) )?[^\s(]+(?: \[as [^\]\n]+\])? \()?$/;
const LINE_AND_COLUMN = /:\d{1,9}:\d{1,9}[),]*$/;
// What is right before the URL of a SpiderMonkey or JavaScriptCore frame.
const FRAME_AT = /@(?:blob:)?$/;

/**
 * Applies the privacy rules to a log body, a span's status message or an exception's text in one pass: the absolute URLs
 * in it, and the relative paths with a query ("Redirecting to /callback?code=..."), get a URL attribute's rules
 * (parameter redaction, then scrubbing after the host, which names the server called), and the text around them is
 * scrubbed when `scrubPatterns` is on. A log body: "GET https://host/path?token=...". The URL of a stack frame keeps its
 * line and column. Matches the C# side (`CleanBody`).
 */
export function cleanBody(text: string, privacy: PrivacyConfig): string {
    if (!text) return text;
    // A URL ends at the space inside "?note=Bearer ...", which parts the word from its token: the text after it starts with one.
    let afterBearer = false;
    const clean = (part: string) => (privacy.scrubPatterns ? scrub(afterBearer ? part.replace(TOKEN_AT_START, ' [token]') : part) : part);
    if (text.indexOf('://') < 0 && text.indexOf('?') < 0 && text.indexOf('%') < 0) return clean(text);
    let result = '';
    let last = 0;
    URL_IN_TEXT.lastIndex = 0;
    for (let match = URL_IN_TEXT.exec(text); match; match = URL_IN_TEXT.exec(text)) {
        // A path without a query is text, and matched only to be passed over once.
        if (match[0].charAt(0) === '/' && !QUERY_START.test(match[0])) continue;
        const before = text.slice(last, match.index);
        // Digits after a colon are a position in a frame only: elsewhere they can end a parameter's value.
        const lineStart = before.lastIndexOf('\n') + 1;
        const isFrame = FRAME_AT.test(before) || ((last === 0 || lineStart > 0) && FRAME_START.test(before.slice(lineStart)));
        const position = isFrame ? (before.charAt(before.length - 1) === ' ' ? LINE_AND_COLUMN : FRAME_POSITION).exec(match[0]) : null;
        // Kept as given, as the C# side keeps it: the URL parser would normalize it, and refuse one it cannot parse.
        const url = redactGiven(position ? match[0].slice(0, position.index) : match[0], privacy);
        result += clean(before) + (privacy.scrubPatterns ? scrubUrl(url) : url) + (position ? position[0] : '');
        afterBearer = BEARER_AT_END.test(match[0]);
        last = match.index + match[0].length;
    }
    return result + clean(text.slice(last));
}

/**
 * Scrubs a URL after its origin: the host (an IP literal included) names the server that was called, not the user,
 * and "http://[ip]:5000/" would hide which backend failed. Matches the C# scrubber.
 */
export function scrubUrl(url: string): string {
    return mapAfterHost(url, scrub);
}

/**
 * Drops the credentials of the URLs that a path or a query holds, as given or percent-encoded, each character of its own
 * accord too (`https:%2F%2Fjane:pw%40host`). Before the parameters are redacted: a password can read as one. Matches the C# side.
 */
function dropHeldCredentials(text: string): string {
    if (text.indexOf('@') < 0 && text.indexOf('%') < 0) return text;
    let result = '';
    let copied = 0;
    HELD_SCHEME.lastIndex = 0;
    for (let scheme = HELD_SCHEME.exec(text); scheme; scheme = HELD_SCHEME.exec(text)) {
        if (scheme.index < copied) continue;
        const start = scheme.index + scheme[0].length;
        const end = heldCredentialsEnd(text, start, (Math.max(scheme[1].length, scheme[2].length, scheme[3].length) - 1) / 2);
        if (end < 0) continue;
        result += text.slice(copied, start);
        copied = end;
    }
    return result + text.slice(copied);
}

/**
 * Where the credentials that start at `start` end: after the last '@' of the authority; -1 without any. What ends the
 * authority - a slash, a question mark, a number sign, white space - does so when it is encoded as often as the URL (`level`)
 * or less: encoded once more, it is part of the password ("p%252Fw" in a URL encoded once).
 */
function heldCredentialsEnd(text: string, start: number, level: number): number {
    let end = -1;
    let authorityEnd = Infinity; // The least encoded character so far that ends the authority.
    HELD_AUTHORITY.lastIndex = start;
    for (let next = HELD_AUTHORITY.exec(text); next; next = HELD_AUTHORITY.exec(text)) {
        let encoded = (next[0].length - 1) / 2;
        const code = next[0].slice(-2);
        if (code === '@' || code === '40') {
            if (authorityEnd > Math.max(level, encoded)) end = next.index + next[0].length;
            continue;
        }
        // An '&' ends the parameter that holds the URL, and a '+' is a space in an encoded one; at the URL's own level both can
        // be part of a password.
        if (code === '26') encoded++;
        else if (code === '+') encoded = 1;
        authorityEnd = Math.min(authorityEnd, encoded);
        if (authorityEnd <= level) break;
    }
    return end;
}

/** Removes the credentials of a URL, and of those it holds, and changes nothing else. */
function withoutCredentials(url: string): string {
    return url.indexOf('@') < 0 && url.indexOf('%') < 0 ? url : mapAfterHost(url, dropHeldCredentials);
}

/** A URL without credentials, its part after the host (all of a relative one) mapped. */
function mapAfterHost(url: string, map: (rest: string) => string): string {
    const schemeEnd = url.indexOf('://');
    // A "://" after the path or the query began is that of a URL in a parameter ("/login?returnUrl=https://..."): no host here.
    if (schemeEnd < 0 || /[/?#]/.test(url.slice(0, schemeEnd))) return map(url);
    const authorityStart = schemeEnd + 3;
    let pathStart = url.length;
    for (const c of ['/', '?', '#']) {
        const index = url.indexOf(c, authorityStart);
        if (index >= 0 && index < pathStart) pathStart = index;
    }
    let authority = url.slice(authorityStart, pathStart);
    const at = authority.lastIndexOf('@');
    if (at >= 0) authority = authority.slice(at + 1);
    return url.slice(0, authorityStart) + authority + map(url.slice(pathStart));
}

interface RedactionRules {
    source: string[] | undefined;
    names: Record<string, true>;
    prefixes: string[];
    verdicts: Map<string, boolean>;
}

// Attribute names are few and repeat in every record: the verdict per key is cached (bounded), and rebuilt when the
// configured list changes. A Map and a prototype-less object: a key named like an Object member ("constructor",
// "toString") must not find that member.
const MAX_CACHED_KEYS = 1024;
let rules: RedactionRules | null = null;

function redactionRules(privacy: PrivacyConfig): RedactionRules {
    if (rules && rules.source === privacy.redactedAttributes) return rules;
    const names: Record<string, true> = Object.create(null);
    const prefixes: string[] = [];
    for (const entry of privacy.redactedAttributes || []) {
        const name = String(entry).toLowerCase();
        if (name.charAt(name.length - 1) === '*') prefixes.push(name.slice(0, -1));
        else names[name] = true;
    }
    return (rules = { source: privacy.redactedAttributes, names, prefixes, verdicts: new Map() });
}

/**
 * Whether an attribute key is one of `redactedAttributes`: the key whole or its last dot-separated segment equals a
 * name (case-insensitively), or the key starts with a prefix pattern (`http.request.header.*`). Matches the C# side.
 */
export function isRedacted(key: string, privacy: PrivacyConfig): boolean {
    const r = redactionRules(privacy);
    const cached = r.verdicts.get(key);
    if (cached !== undefined) return cached;
    const lower = key.toLowerCase();
    const dot = lower.lastIndexOf('.');
    let redacted = r.names[lower] === true || (dot >= 0 && dot < lower.length - 1 && r.names[lower.slice(dot + 1)] === true);
    for (const prefix of r.prefixes) redacted = redacted || lower.indexOf(prefix) === 0;
    if (r.verdicts.size < MAX_CACHED_KEYS) r.verdicts.set(key, redacted);
    return redacted;
}

/**
 * Redacts a request target (`http.target`: "/orders?token=..."): as a URL, but kept as given - not resolved against the
 * page, which would put the page's origin into a path. Matches the C# side, which never resolves a URL.
 */
export function redactTarget(target: string, privacy: PrivacyConfig): string {
    return ABSOLUTE.test(target) ? redactUrl(target, privacy) : redactGiven(target, privacy);
}

/** Redacts the query and the fragment of a URL, absolute or relative, and of one its path holds, and keeps the rest as given. */
function redactGiven(target: string, privacy: PrivacyConfig): string {
    if (!target || !(QUERY_FRAGMENT_OR_CREDENTIALS.test(target) || target.indexOf('%') >= 0)) return target;
    target = withoutCredentials(target);
    const hashAt = target.indexOf('#');
    const withoutHash = hashAt >= 0 ? target.slice(0, hashAt) : target;
    const queryAt = withoutHash.indexOf('?');
    const path = mapAfterHost(queryAt >= 0 ? withoutHash.slice(0, queryAt) : withoutHash, text => redactPath(text, privacy));
    const names = redactionNames(privacy);
    const query = queryAt >= 0 && !privacy.stripQueryString ? redactQuery(withoutHash.slice(queryAt), names) : '';
    const hash = hashAt >= 0 && !privacy.stripFragment ? redactQuery(target.slice(hashAt), names) : '';
    return path + query + hash;
}

function cleanText(key: string, value: string, privacy: PrivacyConfig): string {
    if (!value || typeof value !== 'string') return value; // An array can hold something else than its first item.
    if (TEXT_ATTRIBUTES.indexOf(key) >= 0) return cleanBody(value, privacy);
    if (URL_ATTRIBUTES.indexOf(key) >= 0) {
        const url = key === HTTP_TARGET ? redactTarget(value, privacy) : redactUrl(value, privacy);
        return privacy.scrubPatterns ? scrubUrl(url) : url;
    }
    let next = value;
    if (PATH_ATTRIBUTES.indexOf(key) >= 0) next = redactPath(dropHeldCredentials(value), privacy);
    else if (QUERY_ATTRIBUTES.indexOf(key) >= 0) next = redactQuery(dropHeldCredentials(value), redactionNames(privacy));
    return privacy.scrubPatterns ? scrub(next, !isVersionKey(key)) : next;
}

function clean(attributes: Attributes, privacy: PrivacyConfig): void {
    for (const key of Object.keys(attributes)) {
        if (isBlocked(key, privacy)) {
            delete attributes[key];
            continue;
        }
        if (ID_ATTRIBUTES.indexOf(key) >= 0) continue;
        if (QUERY_ATTRIBUTES.indexOf(key) >= 0 && privacy.stripQueryString) {
            delete attributes[key];
            continue;
        }
        if (isRedacted(key, privacy)) {
            attributes[key] = 'REDACTED';
            continue;
        }
        const value = attributes[key];
        if (typeof value === 'string') {
            if (HOST_ATTRIBUTES.indexOf(key) >= 0) continue;
            attributes[key] = cleanText(key, value, privacy);
        } else if (Array.isArray(value) && typeof value[0] === 'string' && (URL_ATTRIBUTES.indexOf(key) >= 0 || QUERY_ATTRIBUTES.indexOf(key) >= 0 || PATH_ATTRIBUTES.indexOf(key) >= 0 || TEXT_ATTRIBUTES.indexOf(key) >= 0)) {
            attributes[key] = (value as string[]).map(item => cleanText(key, item, privacy));
        } else if (privacy.scrubPatterns && Array.isArray(value) && typeof value[0] === 'string') {
            // Not .map(scrub): map passes the index as the second argument.
            const addresses = !isVersionKey(key);
            attributes[key] = (value as string[]).map(item => scrub(item, addresses));
        }
    }
}

/** Removes the blocked attributes, and applies URL redaction and pattern scrubbing to a record in place. */
export function applyPrivacy(record: TelemetryRecord, privacy: PrivacyConfig): void {
    clean(record.attributes, privacy);
    if (isSpan(record)) {
        if (record.status.message) record.status.message = cleanBody(record.status.message, privacy);
        for (const event of record.events) clean(event.attributes, privacy);
    } else {
        record.body = cleanBody(record.body, privacy);
    }
}
