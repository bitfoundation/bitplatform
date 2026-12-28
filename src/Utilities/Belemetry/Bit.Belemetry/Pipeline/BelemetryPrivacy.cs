using System.Text;
using System.Text.RegularExpressions;

namespace Bit.Belemetry;

/// <summary>
/// The data-minimization rules of <see cref="BelemetryPrivacyOptions"/>: blocked attributes, URL redaction, and
/// pattern scrubbing of every string attribute, span status and log body. The same rules are implemented in
/// <c>Scripts/privacy.ts</c>; keep both in step (a relayed browser record goes through both).
/// </summary>
internal sealed partial class BelemetryPrivacy(BelemetryPrivacyOptions options)
{
    internal const string Redacted = "REDACTED";

    // Attributes that hold URLs: their query parameters and fragment are redacted before scrubbing. "Uri" is the URL of
    // HttpClient's own logs ("Sending HTTP request {HttpMethod} {Uri}").
    private static readonly HashSet<string> _urlAttributes = new([BelemetrySemanticConventions.UrlFull, "url.original", "page.referrer", "http.url", "http.target", "Uri"], StringComparer.Ordinal);

    // Attributes that hold a query string alone: url.query, and the QueryString of ASP.NET Core's request logs.
    private static readonly HashSet<string> _queryAttributes = new([BelemetrySemanticConventions.UrlQuery, "QueryString"], StringComparer.Ordinal);

    // Attributes that hold a URL's path alone, which can hold a URL of its own ("/login/%2Fcallback%3Fcode%3D..."): the page's
    // path, its template (the path's when no route matches), and the paths of ASP.NET Core's request logs and scope.
    private static readonly HashSet<string> _pathAttributes = new([BelemetrySemanticConventions.UrlPath, BelemetrySemanticConventions.UrlTemplate, "Path", "RequestPath"], StringComparer.Ordinal);

    // Untouched by every rule but BlockedAttributes, as in the script: the ids the enrichment step adds (and the browser
    // adds before relaying) are governed by consent - an app that sets an e-mail address as the user id with
    // UserTracking consent meant to. Blocking one is the operator's explicit choice, and wins.
    private static readonly HashSet<string> _idAttributes = new(
        [BelemetrySemanticConventions.SessionId, BelemetrySemanticConventions.EndUserPseudoId, BelemetrySemanticConventions.UserId], StringComparer.Ordinal);

    // Not pattern-scrubbed (an explicit RedactedAttributes name still applies): the server that was called, not the
    // user; and the user agent, whose four-part versions ("Chrome/120.0.0.0") read as IPv4 addresses.
    private static readonly HashSet<string> _hostAttributes = new(
        [BelemetrySemanticConventions.ServerAddress, BelemetrySemanticConventions.UserAgentOriginal], StringComparer.Ordinal);

    // Attribute names are few and repeat in every record: the verdict per key is cached, up to a bound past which a
    // misbehaving app (a key per user, say) costs a lookup instead of memory.
    private const int MaxCachedKeys = 1024;
    private int _cachedKeys;

    private readonly HashSet<string> _redactKeys = new(options.RedactQueryParameters, StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _blocked = new(options.BlockedAttributes, StringComparer.Ordinal);
    private readonly HashSet<string> _redactedNames = new(options.RedactedAttributes.Where(n => n.EndsWith('*') is false), StringComparer.OrdinalIgnoreCase);
    private readonly string[] _redactedPrefixes = [.. options.RedactedAttributes.Where(n => n.EndsWith('*')).Select(n => n[..^1])];
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, KeyRule> _rules = new(StringComparer.Ordinal);

    public void Apply(BelemetrySpan span)
    {
        ApplyToAttributes(span.Attributes);
        if (span.StatusMessage is not null) span.StatusMessage = CleanBody(span.StatusMessage);
        span.Name = CleanName(span.Name);
        foreach (var e in span.Events) ApplyToAttributes(e.Attributes);
        foreach (var link in span.Links) ApplyToAttributes(link.Attributes);
    }

    public void Apply(BelemetryLogRecord log)
    {
        ApplyToAttributes(log.Attributes);
        if (log.Body is not null) log.Body = CleanBody(log.Body);
    }

    /// <summary>
    /// Applies the privacy rules to a span's name: one that holds a URL or a query gets a URL attribute's rules. A '#' alone
    /// makes no URL of it ("Process order #42", "OrderService#Process"): it is kept, and only a parameter after it is redacted.
    /// </summary>
    private string CleanName(string name)
    {
        if (name.Contains("://", StringComparison.Ordinal) || name.Contains('?', StringComparison.Ordinal)) return RedactUrl(name);
        if (name.AsSpan().IndexOfAny('#', '%') < 0) return name;

        foreach (var match in QueryStartRegex().EnumerateMatches(name)) return name[match.Index] == '%' ? RedactPathValue(name) : RedactPath(name);
        return name;
    }

    /// <summary>
    /// Applies the privacy rules to a log body, a span's status message or an exception's text in one pass: the absolute
    /// URLs in it, and the relative paths with a query ("Redirecting to /callback?code=..."), get a URL attribute's rules
    /// (<see cref="RedactUrl"/>: parameter redaction, then scrubbing after the host, which names the server called), and
    /// the text around them is scrubbed. The URL of a JavaScript stack frame keeps its line and column. ASP.NET
    /// Core's "Request starting HTTP/1.1 GET https://host/path?token=..." and HttpClient's "Sending HTTP request GET
    /// https://..." put the query string the span's <c>url.query</c> redacts into the message. Returns the same instance
    /// when nothing changed. Matches the script.
    /// </summary>
    public string CleanBody(string body)
    {
        if (body.Contains("://", StringComparison.Ordinal) is false && body.AsSpan().IndexOfAny('?', '%') < 0) return Scrub(body);

        StringBuilder? builder = null;
        var last = 0;
        var afterBearer = false;
        foreach (var match in UrlInTextRegex().EnumerateMatches(body))
        {
            // A path without a query is text, and matched only to be passed over once.
            if (body[match.Index] == '/' && QueryStartRegex().IsMatch(body.AsSpan(match.Index, match.Length)) is false) continue;

            builder ??= new StringBuilder(body.Length);
            var url = body.Substring(match.Index, match.Length);
            var before = body[last..match.Index];

            // Digits after a colon are a position in a frame only: elsewhere they can end a parameter's value.
            var lineStart = before.LastIndexOf('\n') + 1;
            var isFrame = before.EndsWith('@') || before.EndsWith("@blob:", StringComparison.Ordinal)
                          || ((last == 0 || lineStart > 0) && FrameStartRegex().IsMatch(before.AsSpan(lineStart)));
            var position = isFrame is false ? string.Empty
                         : before.EndsWith(' ') ? LineAndColumnRegex().Match(url).Value
                         : FramePositionRegex().Match(url).Value;

            builder.Append(ScrubBetweenUrls(before, afterBearer)).Append(RedactUrl(url[..^position.Length])).Append(position);
            afterBearer = BearerAtEndRegex().IsMatch(url);
            last = match.Index + match.Length;
        }

        if (builder is null) return Scrub(body);

        var cleaned = builder.Append(ScrubBetweenUrls(body[last..], afterBearer)).ToString();
        return string.Equals(cleaned, body, StringComparison.Ordinal) ? body : cleaned;
    }

    /// <summary>
    /// Scrubs the text around the URLs. A URL ends at the space inside <c>?note=Bearer ...</c>, which parts the word from its
    /// token: after such a URL (<paramref name="afterBearer"/>) the text starts with the token.
    /// </summary>
    private string ScrubBetweenUrls(string text, bool afterBearer) =>
        Scrub(afterBearer && options.ScrubPatterns ? TokenAtStartRegex().Replace(text, " [token]") : text);

    /// <summary>Whether <paramref name="key"/> is one of <see cref="BelemetryPrivacyOptions.BlockedAttributes"/>: the enrichment step does not add a blocked id.</summary>
    public bool IsBlocked(string key) => _blocked.Count > 0 && _blocked.Contains(key);

    /// <summary>Whether the value of <paramref name="key"/> never reaches the backend: the key is blocked or redacted.</summary>
    public bool HidesValue(string key) => IsBlocked(key) || Rule(key) == KeyRule.Redacted;

    /// <summary>
    /// Removes the blocked attributes, replaces the values of the redacted names, redacts the URL attributes and
    /// scrubs every other string value - a structured log value or an event attribute can carry the same e-mail
    /// address the message does. In the script's order: a blocked key goes, an id included; the ids are left alone by
    /// every other rule, <c>server.address</c> and <c>user_agent.original</c> are not pattern-scrubbed, and a key
    /// named like a version keeps its IPv4-looking values (<c>{AppVersion} = "1.2.0.0"</c>).
    /// </summary>
    public void ApplyToAttributes(BelemetryAttributes attributes)
    {
        if (_blocked.Count > 0) attributes.RemoveWhere((key, _) => _blocked.Contains(key));

        if (options.StripQueryString)
        {
            foreach (var key in _queryAttributes) attributes.Remove(key);
        }

        List<KeyValuePair<string, object>>? changed = null;
        foreach (var (key, value) in attributes)
        {
            var rule = Rule(key);
            object next;
            switch (rule)
            {
                case KeyRule.Id or KeyRule.Host:
                    continue;
                case KeyRule.Redacted:
                    next = Redacted;
                    break;
                case KeyRule.Url when value is string url:
                    next = RedactUrl(url);
                    break;
                case KeyRule.Query when value is string query:
                    // The convention leaves the '?' out, but not every instrumentation does.
                    next = RedactQueryValue(query);
                    break;
                case KeyRule.Path when value is string path:
                    next = RedactPathValue(path);
                    break;
                case KeyRule.Text when value is string message:
                    next = CleanBody(message);
                    break;
                case KeyRule.Url or KeyRule.Query or KeyRule.Path or KeyRule.Text when value is string[] values:
                    next = RedactAll(values, rule);
                    break;
                default:
                    if (value is string text) next = Scrub(text, addresses: rule != KeyRule.Version);
                    else if (value is string[] texts && options.ScrubPatterns) next = ScrubAll(texts, addresses: rule != KeyRule.Version);
                    else continue;
                    break;
            }

            // Collected and set afterwards: the attributes cannot change while they are being enumerated. A URL is
            // rebuilt even when nothing in it was redacted, so strings compare by value.
            var same = next is string s ? string.Equals(s, value as string, StringComparison.Ordinal) : ReferenceEquals(next, value);
            if (same is false) (changed ??= []).Add(new(key, next));
        }

        if (changed is null) return;
        foreach (var (key, value) in changed) attributes.Set(key, value);
    }

    /// <summary>Which rule an attribute key falls under, in the order they apply; the first that matches wins.</summary>
    private enum KeyRule : byte
    {
        None,
        Id,
        Redacted,
        Host,
        Url,
        Query,
        Path,
        Text,
        Version,
    }

    /// <summary>
    /// The rule of <paramref name="key"/>, decided once per key and cached: attribute names are few and repeat in
    /// every record, so one lookup replaces a string comparison per rule (measured by PrivacyBenchmarks).
    /// </summary>
    private KeyRule Rule(string key)
    {
        if (_rules.TryGetValue(key, out var rule)) return rule;

        rule = _idAttributes.Contains(key) ? KeyRule.Id
             : IsRedacted(key) ? KeyRule.Redacted
             : _hostAttributes.Contains(key) ? KeyRule.Host
             : _urlAttributes.Contains(key) ? KeyRule.Url
             : _queryAttributes.Contains(key) ? KeyRule.Query
             : _pathAttributes.Contains(key) ? KeyRule.Path
             : key is BelemetrySemanticConventions.ExceptionMessage or BelemetrySemanticConventions.ExceptionStacktrace ? KeyRule.Text
             : IsVersionKey(key) ? KeyRule.Version
             : KeyRule.None;

        // A counter of its own: ConcurrentDictionary.Count takes every one of its locks.
        if (Volatile.Read(ref _cachedKeys) < MaxCachedKeys && _rules.TryAdd(key, rule)) Interlocked.Increment(ref _cachedKeys);
        return rule;
    }

    /// <summary>
    /// Whether <paramref name="key"/> is one of <see cref="BelemetryPrivacyOptions.RedactedAttributes"/>: the key whole
    /// or its last dot-separated segment equals a name, or the key starts with a prefix pattern.
    /// </summary>
    private bool IsRedacted(string key)
    {
        var dot = key.LastIndexOf('.');
        return _redactedNames.Contains(key)
               || (dot >= 0 && dot < key.Length - 1 && _redactedNames.Contains(key[(dot + 1)..]))
               || _redactedPrefixes.Any(prefix => key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Whether a key names a version (<c>version</c> as its last segment, or ending in <c>_version</c> or a
    /// PascalCase <c>Version</c>): its four-part values are versions, not addresses. Matches the script.
    /// </summary>
    internal static bool IsVersionKey(string key)
    {
        var dot = key.LastIndexOf('.');
        return key.AsSpan(dot + 1).Equals("version", StringComparison.OrdinalIgnoreCase)
               || key.EndsWith("_version", StringComparison.OrdinalIgnoreCase)
               || key.EndsWith("Version", StringComparison.Ordinal);
    }

    private string[] ScrubAll(string[] texts, bool addresses)
    {
        string[]? scrubbed = null;
        for (var i = 0; i < texts.Length; i++)
        {
            var text = Scrub(texts[i], addresses);
            if (ReferenceEquals(text, texts[i])) continue;
            scrubbed ??= (string[])texts.Clone();
            scrubbed[i] = text;
        }

        return scrubbed ?? texts;
    }

    private string[] RedactAll(string[] values, KeyRule rule)
    {
        string[]? redacted = null;
        for (var i = 0; i < values.Length; i++)
        {
            if (string.IsNullOrEmpty(values[i])) continue;
            var value = rule switch
            {
                KeyRule.Url => RedactUrl(values[i]),
                KeyRule.Path => RedactPathValue(values[i]),
                KeyRule.Text => CleanBody(values[i]),
                _ => RedactQueryValue(values[i]),
            };
            if (string.Equals(value, values[i], StringComparison.Ordinal)) continue;
            redacted ??= (string[])values.Clone();
            redacted[i] = value;
        }

        return redacted ?? values;
    }

    private string RedactQueryValue(string query) => Scrub(RedactQuery(DropHeldCredentials(query)));

    private string RedactPathValue(string path) => Scrub(RedactPath(DropHeldCredentials(path)));

    /// <summary>
    /// Drops the credentials of the URLs that a path or a query holds, as given or percent-encoded, each character of its own
    /// accord too (<c>https:%2F%2Fjane:pw%40host</c>). Before the parameters are redacted: a password can read as one. Matches the script's dropHeldCredentials.
    /// </summary>
    private static string DropHeldCredentials(string text)
    {
        if (text.AsSpan().IndexOfAny('@', '%') < 0) return text;

        StringBuilder? builder = null;
        var copied = 0;
        for (var scheme = HeldSchemeRegex().Match(text); scheme.Success; scheme = scheme.NextMatch())
        {
            if (scheme.Index < copied) continue;

            var start = scheme.Index + scheme.Length;
            var level = (Math.Max(scheme.Groups[1].Length, Math.Max(scheme.Groups[2].Length, scheme.Groups[3].Length)) - 1) / 2;
            var end = HeldCredentialsEnd(text, start, level);
            if (end < 0) continue;

            builder = (builder ?? new StringBuilder(text.Length)).Append(text, copied, start - copied);
            copied = end;
        }

        return builder is null ? text : builder.Append(text, copied, text.Length - copied).ToString();
    }

    /// <summary>
    /// Where the credentials that start at <paramref name="start"/> end: after the last '@' of the authority; -1 without any.
    /// What ends the authority - a slash, a question mark, a number sign, white space - does so when it is encoded as often as
    /// the URL (<paramref name="level"/>) or less: encoded once more, it is part of the password ("p%252Fw" in a URL encoded once).
    /// </summary>
    private static int HeldCredentialsEnd(string text, int start, int level)
    {
        var end = -1;
        var authorityEnd = int.MaxValue; // The least encoded character so far that ends the authority.
        foreach (var next in HeldAuthorityRegex().EnumerateMatches(text, start))
        {
            var encoded = (next.Length - 1) / 2;
            var after = next.Index + next.Length;
            var code = encoded == 0 ? text.AsSpan(next.Index, 1) : text.AsSpan(after - 2, 2);
            if (code is "@" or "40")
            {
                if (authorityEnd > Math.Max(level, encoded)) end = after;
                continue;
            }

            // An '&' ends the parameter that holds the URL, and a '+' is a space in an encoded one; at the URL's own level both
            // can be part of a password.
            if (code is "26") encoded++;
            else if (code is "+") encoded = 1;

            authorityEnd = Math.Min(authorityEnd, encoded);
            if (authorityEnd <= level) break;
        }

        return end;
    }

    /// <summary>Redacts sensitive query parameters, strips the query or fragment as configured, then scrubs patterns.</summary>
    public string RedactUrl(string url)
    {
        if (string.IsNullOrEmpty(url)) return url;

        // Most URLs carry no query, no fragment, no credentials and nothing encoded, and nothing a pattern could match anywhere in them:
        // there is nothing to rebuild (measured by PrivacyBenchmarks).
        if (url.AsSpan().IndexOfAny(['?', '#', '@', '%']) < 0 && (options.ScrubPatterns is false || MayMatchPattern(url) is false)) return url;

        var hostEnd = PathStart(url);
        url = string.Concat(url.AsSpan(0, hostEnd), DropHeldCredentials(url[hostEnd..]));

        var fragmentIndex = url.IndexOf('#', StringComparison.Ordinal);
        var fragment = fragmentIndex >= 0 ? url[fragmentIndex..] : string.Empty;
        var withoutFragment = fragmentIndex >= 0 ? url[..fragmentIndex] : url;

        var queryIndex = withoutFragment.IndexOf('?', StringComparison.Ordinal);
        var path = queryIndex >= 0 ? withoutFragment[..queryIndex] : withoutFragment;
        var query = queryIndex >= 0 ? withoutFragment[(queryIndex + 1)..] : null;

        var builder = new StringBuilder(url.Length).Append(path, 0, hostEnd).Append(RedactPath(path[hostEnd..]));

        if (query is not null && options.StripQueryString is false)
        {
            builder.Append('?').Append(RedactQuery(query));
        }

        if (fragment.Length > 0 && options.StripFragment is false)
        {
            // OAuth implicit flows put tokens in the fragment as a query string (#access_token=...).
            builder.Append('#').Append(RedactQuery(fragment[1..]));
        }

        return ScrubUrl(builder.ToString());
    }

    /// <summary>
    /// Scrubs a URL after its host: the host (an IP literal included) names the server that was called, not the user,
    /// and "http://[ip]:5000/" would hide which backend failed. Credentials are always dropped.
    /// </summary>
    private string ScrubUrl(string url)
    {
        var pathStart = PathStart(url);
        var rest = Scrub(url[pathStart..]);
        if (pathStart == 0) return rest;

        var authorityStart = url.IndexOf("://", StringComparison.Ordinal) + 3;
        var authority = url[authorityStart..pathStart];
        var at = authority.LastIndexOf('@');
        if (at >= 0) authority = authority[(at + 1)..];

        return string.Concat(url.AsSpan(0, authorityStart), authority, rest);
    }

    /// <summary>Where the path of a URL starts, or what follows its host without one; 0 for a URL without a host.</summary>
    private static int PathStart(string url)
    {
        var schemeEnd = url.IndexOf("://", StringComparison.Ordinal);
        // A "://" after the path or the query began is that of a URL in a parameter ("/login?returnUrl=https://..."): no host here.
        if (schemeEnd < 0 || url.AsSpan(0, schemeEnd).IndexOfAny('/', '?', '#') >= 0) return 0;

        var pathStart = url.IndexOfAny(['/', '?', '#'], schemeEnd + 3);
        return pathStart < 0 ? url.Length : pathStart;
    }

    /// <summary>
    /// Redacts the parameters of a URL that a path holds (<c>/login/%2Fcallback%3Fcode%3D...</c>): they start at its question
    /// mark or its number sign, before which nothing is a parameter. A decoded path has them as given.
    /// </summary>
    private string RedactPath(string path)
    {
        foreach (var match in QueryStartRegex().EnumerateMatches(path)) return string.Concat(path.AsSpan(0, match.Index), RedactQuery(path[match.Index..]));
        return path;
    }

    /// <summary>
    /// Replaces the value of every configured parameter in a query string or a fragment, and in the URLs its other
    /// parameters hold, as given (<c>next=https://host/a?token=...</c>) or percent-encoded, more than once too
    /// (<c>returnUrl=%2Fcallback%3Fcode%3D...</c>). Matches the script's redactQuery.
    /// </summary>
    private string RedactQuery(string query)
    {
        if (_redactKeys.Count == 0 || query.Length == 0) return query;

        StringBuilder? builder = null;
        var copied = 0; // What precedes it is in the builder already.
        var hidden = -1; // How often the redacted parameter whose value is being passed over is encoded; -1 for none.
        int separator = 0, start = 0, level = 0;
        var isParameter = false;

        foreach (var next in QuerySeparatorRegex().EnumerateMatches(query))
        {
            Part(next.Index);
            separator = next.Index;
            start = next.Index + next.Length;
            level = (next.Length - 1) / 2;
            isParameter = query[start - 1] is '&' or '6';
        }
        Part(query.Length);

        if (builder is null) return query;
        return (hidden >= 0 ? builder : builder.Append(query, copied, query.Length - copied)).ToString();

        // What is between two separators: a parameter, or a path.
        void Part(int end)
        {
            if (hidden >= 0)
            {
                // A value ends at the next parameter of its own URL, or of one that holds it: a '?', a '#' ("password=pa#ss") or
                // a separator encoded once more is part of it.
                if (isParameter is false || level > hidden) return;
                hidden = -1;
                copied = separator;
            }

            foreach (var equals in QueryEqualsRegex().EnumerateMatches(query.AsSpan(start, end - start)))
            {
                if (Redact(start + equals.Index, equals.Length)) return;
                if ((equals.Length - 1) / 2 <= level) return;
                break;
            }

            // What is encoded once more than the parameter can be part of its name ("a%26b=" is that of "a&b"): it ends at the
            // parameter's own '='.
            foreach (var next in QueryNameEndRegex().EnumerateMatches(query, start))
            {
                if ((next.Length - 1) / 2 > level) continue;
                if (query[next.Index + next.Length - 1] is '=' or 'D' or 'd') Redact(next.Index, next.Length);
                return;
            }
        }

        // Redacts the parameter if what precedes its '=' is a configured name.
        bool Redact(int equals, int length)
        {
            if (_redactKeys.Contains(DecodeName(query[start..equals], level)) is false) return false;
            builder = (builder ?? new StringBuilder(query.Length)).Append(query, copied, equals + length - copied).Append(Redacted);
            hidden = level;
            return true;
        }
    }

    /// <summary>A parameter's name, decoded once and once more per encoding of the URL it is in.</summary>
    private static string DecodeName(string name, int level)
    {
        name = name.Replace('+', ' ');
        for (var i = 0; i <= Math.Min(level, 4) && name.Contains('%', StringComparison.Ordinal); i++) name = Uri.UnescapeDataString(name);
        return name;
    }

    /// <summary>
    /// Replaces bearer tokens, JWTs, e-mail addresses, Luhn-valid card numbers and IPv4 addresses, in that order (the
    /// script's order, so both sides give the same text: <c>Bearer eyJ...</c> is a bearer token, not a JWT). Returns
    /// the same instance when nothing matched.
    /// </summary>
    public string Scrub(string text) => Scrub(text, addresses: true);

    /// <param name="text">The text.</param>
    /// <param name="addresses">Whether IPv4 addresses are scrubbed too (not in a value named like a version).</param>
    private string Scrub(string text, bool addresses)
    {
        if (options.ScrubPatterns is false || string.IsNullOrEmpty(text)) return text;

        // Every string attribute goes through here, and most (methods, routes, names, enum-like values) match no
        // pattern at all: a character scan per pattern is far cheaper than running its regex.
        if (text.Contains("bearer", StringComparison.OrdinalIgnoreCase)) text = BearerRegex().Replace(text, "Bearer [token]");
        if (text.Contains("eyJ", StringComparison.Ordinal)) text = JwtRegex().Replace(text, "[jwt]");
        if (text.Contains('@', StringComparison.Ordinal)) text = EmailRegex().Replace(text, "[email]");

        // A card number needs 13 digits and an IPv4 address 3 dots: a URL with an id in it, a version, a status text
        // has neither, and one pass over it is cheaper than running the two regexes (measured by PrivacyBenchmarks).
        var (digits, dots) = CountDigitsAndDots(text);
        if (digits >= 13) text = CardRegex().Replace(text, m => IsCardNumber(m.Value) ? "[card]" : m.Value);
        if (addresses && digits >= 4 && dots >= 3) text = Ipv4Regex().Replace(text, "[ip]");

        return text;
    }

    /// <summary>Whether any pattern's pre-check passes on <paramref name="text"/> - false means <see cref="Scrub(string)"/> changes nothing.</summary>
    private static bool MayMatchPattern(string text)
    {
        if (text.Contains("bearer", StringComparison.OrdinalIgnoreCase) || text.Contains("eyJ", StringComparison.Ordinal) || text.Contains('@', StringComparison.Ordinal)) return true;
        var (digits, dots) = CountDigitsAndDots(text);
        return digits >= 13 || (digits >= 4 && dots >= 3);
    }

    private static (int Digits, int Dots) CountDigitsAndDots(string text)
    {
        int digits = 0, dots = 0;
        foreach (var c in text)
        {
            if (c is >= '0' and <= '9') digits++;
            else if (c == '.') dots++;
        }
        return (digits, dots);
    }

    /// <summary>
    /// Whether a run of 13 to 19 digits reads as a payment card number: Luhn-valid, and neither starting with 0 (no card
    /// issuer's number does) nor one digit repeated - an all-zero id, such as the W3C parent id ASP.NET Core's logging
    /// scope gives every request without one, passes the checksum. Matches the script.
    /// </summary>
    internal static bool IsCardNumber(string candidate)
    {
        if (IsLuhnValid(candidate) is false) return false;

        var first = '\0';
        var repeated = true;
        foreach (var c in candidate)
        {
            if (c is < '0' or > '9') continue;
            if (first == '\0') first = c;
            else if (c != first) repeated = false;
        }

        return first != '0' && repeated is false;
    }

    internal static bool IsLuhnValid(string candidate)
    {
        var sum = 0;
        var digits = 0;
        var alternate = false;

        for (var i = candidate.Length - 1; i >= 0; i--)
        {
            var c = candidate[i];
            if (c is ' ' or '-') continue;
            if (c is < '0' or > '9') return false;

            var d = c - '0';
            if (alternate)
            {
                d *= 2;
                if (d > 9) d -= 9;
            }

            sum += d;
            digits++;
            alternate = !alternate;
        }

        return digits is >= 13 and <= 19 && sum % 10 == 0;
    }

    // A URL in free text: an absolute one (a scheme and "://"), or a relative path with a query (an encoded one too) after a space, a quote, a
    // bracket, '=', ',' or ';' ("/callback?code=..."), up to whitespace, a double quote or an angle bracket. A comma
    // before another absolute URL ends it ("https://a?x=1,https://b?token=2" is two). An apostrophe ends it only when
    // one opened it ('https://x/a?token=1'): elsewhere it is part of the URL (https://x/O'Reilly?token=1). A scheme's
    // length is bounded: without it, a long run of dotted text is scanned to its end from each of its words. It needs no word
    // boundary before it, so a URL right after a long word or a digit is still one. A relative path without a query is matched
    // too, up to an absolute URL in it, and passed over: left out, a long run of paths ("=/=/=/") is scanned to its end from each
    // of its slashes. Matches the script's URL_IN_TEXT.
    private const string Scheme = @"[A-Za-z][A-Za-z0-9+.\-]{0,30}://";
    private const string NextUrl = ",(?!" + Scheme + ")";
    private const string QueryStart = @"(?:\?|%(?:25)*(?:3[Ff]|23))";
    private const string QuotedUrl = @"(?<=')(?:" + Scheme + @"(?:[^\s""'<>,]|" + NextUrl + @")+|/[^\s""'<>?#,]*" + QueryStart + @"(?:[^\s""'<>,]|" + NextUrl + ")+)";
    private const string BareUrl = @"(?<!')(?:" + Scheme + @"(?:[^\s""<>,]|" + NextUrl + @")+|(?<![^\s""(\[=,;])/[^\s""<>?#,]*" + QueryStart + @"(?:[^\s""<>,]|" + NextUrl + ")+)";

    private const string QuotedPath = "(?<=')/(?:(?!" + Scheme + @")[^\s""'<>?#,])*";
    private const string BarePath = @"(?<!')(?<![^\s""(\[=,;])/(?:(?!" + Scheme + @")[^\s""<>?#,])*";

    [GeneratedRegex(QuotedUrl + "|" + BareUrl + "|" + QuotedPath + "|" + BarePath, RegexOptions.CultureInvariant)]
    private static partial Regex UrlInTextRegex();

    // The line, and mostly a column, that end a stack frame's URL, with what closes the frame
    // ("https://host/path?token=...:12:34)"): no part of the URL's last parameter. Too few digits for a card number, which
    // is scrubbed. Matches the script's FRAME_POSITION.
    [GeneratedRegex(@":[0-9]{1,9}(?::[0-9]{1,9})?[),]*\z", RegexOptions.CultureInvariant)]
    private static partial Regex FramePositionRegex();

    // A V8 frame up to its URL ("    at async Object.f [as g] (", "at eval (eval at f ("): a sentence can start with "at " too.
    // The position of one without a function ("at https://...") has to have a column, as nothing else tells it from one. Matches the script's FRAME_START and LINE_AND_COLUMN.
    [GeneratedRegex(@"\A\s*at (?:\S+ \(eval at )*(?:async )?(?:(?:(?:new|get|set) )?[^\s(]+(?: \[as [^\]\n]+\])? \()?\z", RegexOptions.CultureInvariant)]
    private static partial Regex FrameStartRegex();

    [GeneratedRegex(@":[0-9]{1,9}:[0-9]{1,9}[),]*\z", RegexOptions.CultureInvariant)]
    private static partial Regex LineAndColumnRegex();

    // What a parameter starts after, and what ends its name: as given, or percent-encoded, more than once too ("%253F").
    [GeneratedRegex("[?&#]|%(?:25)*(?:3F|26|23)", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex QuerySeparatorRegex();

    // The "://" of a URL within one. Encoders differ in what they leave as it is: "https:%2F%2F" and "https%3A//" are both sent.
    [GeneratedRegex("(:|%(?:25)*3A)(/|%(?:25)*2F)(/|%(?:25)*2F)", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex HeldSchemeRegex();

    // What ends the credentials of a URL within one, or its authority.
    [GeneratedRegex(@"[@/?#&+ \t\r\n]|%(?:25)*(?:40|2F|3F|23|26|20|09|0A|0D)", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex HeldAuthorityRegex();

    // Where the parameters of a URL that a path holds start.
    [GeneratedRegex("[?#]|%(?:25)*(?:3F|23)", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex QueryStartRegex();

    [GeneratedRegex("=|%(?:25)*3D", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex QueryEqualsRegex();

    [GeneratedRegex("[?&#=]|%(?:25)*(?:3F|26|23|3D)", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex QueryNameEndRegex();

    [GeneratedRegex(@"[A-Za-z0-9._%+\-]+@[A-Za-z0-9.\-]+\.[A-Za-z]{2,}", RegexOptions.CultureInvariant)]
    private static partial Regex EmailRegex();

    // The word boundaries of the patterns below, as the script's \b reads them: only an ASCII letter, a digit or '_' is part of
    // a word. .NET's \b takes any script's letters, and a value right after one ("é10.1.2.3") would be kept.
    private const string WordStart = "(?<![A-Za-z0-9_])";
    private const string WordEnd = "(?![A-Za-z0-9_])";

    // The signature may be empty: an unsigned token (alg "none") still carries its claims.
    [GeneratedRegex(WordStart + @"eyJ[A-Za-z0-9_\-]+\.[A-Za-z0-9_\-]+\.[A-Za-z0-9_\-]*", RegexOptions.CultureInvariant)]
    private static partial Regex JwtRegex();

    [GeneratedRegex(WordStart + @"Bearer\s+[A-Za-z0-9._~+/\-]+=*", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex BearerRegex();

    // The two halves of a bearer token that a URL's end parted. The token can be on the next line, unless that is a stack's: a
    // frame ("at f (", "f@" before its URL) or one of .NET's markers ("--->", "--- End of ...").
    [GeneratedRegex(WordStart + @"Bearer\z", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex BearerAtEndRegex();

    [GeneratedRegex(@"\A(?:[ \t]+|\s+(?!at |---|(?:[^\n@*]*\*)?[^\s@]*@(?:blob:)?\z))[A-Za-z0-9._~+/\-]+=*", RegexOptions.CultureInvariant)]
    private static partial Regex TokenAtStartRegex();

    [GeneratedRegex(WordStart + @"(?:[0-9][ \-]?){12,18}[0-9]" + WordEnd, RegexOptions.CultureInvariant)]
    private static partial Regex CardRegex();

    // The lookbehind keeps assembly versions in .NET stack traces ("Version=10.0.0.0") from reading as addresses.
    [GeneratedRegex("(?<!Version=)" + WordStart + @"(?:(?:25[0-5]|2[0-4][0-9]|1?[0-9]?[0-9])\.){3}(?:25[0-5]|2[0-4][0-9]|1?[0-9]?[0-9])" + WordEnd, RegexOptions.CultureInvariant)]
    private static partial Regex Ipv4Regex();
}
