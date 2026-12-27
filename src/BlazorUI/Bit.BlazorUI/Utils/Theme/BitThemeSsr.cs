namespace Bit.BlazorUI;

/// <summary>
/// Optional first-paint theme bootstrap for apps that use <c>bit-theme-persist</c> and/or <c>bit-theme-system</c> on the document element.
/// Order matches <c>bit-theme.ts</c> <c>init</c>: base from attributes, then <c>bit-theme-system</c> (prefers-color-scheme), then <c>bit-theme-persist</c> (localStorage), then resolve stored <c>system</c>.
/// Emit <see cref="InlineHeadScript"/> at the start of <c>&lt;head&gt;</c> (before stylesheets) so the correct <c>bit-theme</c> attribute is set before first paint.
/// </summary>
/// <remarks>
/// Attribute and storage key names come from <see cref="BitThemeAttributeNames"/> so the inline script and the runtime <c>BitBlazorUI.Theme</c> client stay in sync.
/// </remarks>
public static class BitThemeSsr
{
    /// <summary>
    /// Inline script body without a wrapping <c>&lt;script&gt;</c> tag. Concatenate into your own
    /// <c>&lt;script&gt;</c> element when you need full control over attributes (CSP nonce,
    /// <c>type</c>, <c>defer</c>, etc.).
    /// </summary>
    public static readonly string InlineHeadScriptBody = BuildInlineScriptBody();

    /// <summary>
    /// Full <c>&lt;script&gt;</c> markup ready to drop into <c>&lt;head&gt;</c>. Equivalent to
    /// <see cref="BuildInlineHeadScript(string?)"/> with a <see langword="null"/> nonce.
    /// </summary>
    public static string InlineHeadScript => BuildInlineHeadScript(nonce: null);

    /// <summary>
    /// Builds the inline first-paint script and wraps it in a <c>&lt;script&gt;</c> element.
    /// Pass <paramref name="nonce"/> to satisfy a <c>script-src 'nonce-…'</c> Content-Security-Policy.
    /// </summary>
    /// <param name="nonce">Optional CSP nonce. When supplied, the value is HTML-attribute-encoded and emitted as <c>nonce="…"</c>.</param>
    public static string BuildInlineHeadScript(string? nonce)
    {
        if (string.IsNullOrWhiteSpace(nonce))
        {
            return $"<script>{InlineHeadScriptBody}</script>";
        }

        // HTML-attribute-encode the nonce so a tampered value cannot break out of the attribute.
        // CSP nonces are base64url in practice, but defense-in-depth is cheap.
        var safeNonce = HtmlEncodeAttribute(nonce);
        return $"<script nonce=\"{safeNonce}\">{InlineHeadScriptBody}</script>";
    }

    /// <summary>
    /// Builds the <c>bit-theme*</c> attribute string to render on the root <c>&lt;html&gt;</c>
    /// element from a persisted preference (typically read from the
    /// <see cref="BitThemeCookie.PreferenceCookieName"/> cookie) so server-rendered markup paints
    /// the correct theme before the client script runs.
    /// </summary>
    /// <param name="persistedPreference">
    /// The stored abstract theme key (for example <c>dark</c>, <c>fluent-light</c>, or
    /// <c>system</c>). Usually the cookie value; may be <see langword="null"/>/blank when no
    /// preference has been stored yet.
    /// </param>
    /// <param name="defaultTheme">
    /// Optional theme to use when <paramref name="persistedPreference"/> is missing, or as the
    /// no-JS base when the OS is being followed.
    /// </param>
    /// <returns>
    /// An attribute fragment such as <c>bit-theme="dark"</c> or
    /// <c>bit-theme-system bit-theme-default="light"</c>, ready to interpolate into the root
    /// <c>&lt;html&gt;</c> tag.
    /// </returns>
    /// <remarks>
    /// <para>
    /// A concrete preference is emitted as <c>bit-theme="…"</c> so first paint is correct with no
    /// flash. The special <c>system</c> value (and a missing preference with no default) emit the
    /// <c>bit-theme-system</c> marker and defer the light/dark resolution to the client inline
    /// script - the server cannot read <c>prefers-color-scheme</c>. A missing preference with a
    /// concrete <paramref name="defaultTheme"/> paints that default directly.
    /// </para>
    /// <para>
    /// Values are normalized (trim + lower-case, matching <see cref="BitThemeName"/>) and validated
    /// against a strict <c>[a-z0-9-]</c> theme-name pattern; anything else is ignored and treated as
    /// missing, so a tampered cookie cannot inject markup into the document.
    /// </para>
    /// <para>
    /// This is the server half of cookie-based persistence: the app is responsible for writing the
    /// cookie (client- or server-side) under <see cref="BitThemeCookie.PreferenceCookieName"/>.
    /// </para>
    /// <para>
    /// An app whose visitors pick a design system (<see cref="BitThemeManager.SetThemePairAsync(string, string)"/>)
    /// uses the <see cref="BitThemeSsrOptions"/> overload with <see cref="BitThemeSsrOptions.PersistedThemePair"/>:
    /// a visitor who picked one and no theme has no preference stored, so this overload paints them the default.
    /// </para>
    /// </remarks>
    public static string BuildRootThemeAttributes(string? persistedPreference, string? defaultTheme = null)
    {
        return BuildRootThemeAttributes(persistedPreference, new BitThemeSsrOptions { DefaultTheme = defaultTheme });
    }

    /// <summary>
    /// <see cref="BuildRootThemeAttributes(string?, string?)"/> with the document-level setup in
    /// <paramref name="options"/> - the string form of
    /// <see cref="BuildRootThemeAttributeMap(string?, BitThemeSsrOptions)"/>, for a host page that
    /// interpolates its <c>&lt;html&gt;</c> attributes into raw markup.
    /// </summary>
    public static string BuildRootThemeAttributes(string? persistedPreference, BitThemeSsrOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var available = NormalizeAvailableThemes(options.AvailableThemes);
        var pairs = BuildRootThemeAttributePairs(persistedPreference, options, available, out _);
        AppendOptionAttributes(pairs, options, available);

        return string.Join(' ', pairs.Select(pair =>
            // A bool marker carries no value (bit-theme-system), a token is emitted as name="value".
            pair.Value is bool ? pair.Key : $"{pair.Key}=\"{HtmlEncodeAttribute(pair.Value.ToString() ?? string.Empty)}\""));
    }

    /// <summary>
    /// Appends the attributes that describe the document's setup rather than the theme it resolved
    /// to. Markers carry <see langword="true"/> (Blazor renders those valueless); a value-carrying
    /// one is only appended when it has a value, so the client falls back to its own default. The
    /// theme names are normalized and validated like every other name here, and a blank
    /// <see cref="BitThemeSsrOptions.ThemeColorMeta"/> string is treated as the bare marker - which is
    /// how the client reads a valueless attribute anyway.
    /// </summary>
    private static void AppendOptionAttributes(List<KeyValuePair<string, object>> pairs, BitThemeSsrOptions options, IReadOnlyList<string>? available)
    {
        if (options.Persist)
        {
            pairs.Add(new(BitThemeAttributeNames.ThemePersist, true));
        }

        if (options.PersistCookie)
        {
            pairs.Add(new(BitThemeAttributeNames.ThemePersistCookie, true));
        }

        if (options.ViewTransition)
        {
            pairs.Add(new(BitThemeAttributeNames.ThemeViewTransition, true));
        }

        switch (options.ThemeColorMeta)
        {
            case true:
                pairs.Add(new(BitThemeAttributeNames.ThemeColorMeta, true));
                break;
            // A custom property name: emitted as the attribute's value, which is what the client
            // reads instead of its default. Anything else (false, or a non-string) omits it.
            case string variable when !string.IsNullOrWhiteSpace(variable):
                pairs.Add(new(BitThemeAttributeNames.ThemeColorMeta, variable.Trim()));
                break;
            case string:
                pairs.Add(new(BitThemeAttributeNames.ThemeColorMeta, true));
                break;
        }

        var light = NormalizeThemeToken(options.LightTheme);
        if (light is not null)
        {
            pairs.Add(new(BitThemeAttributeNames.ThemeLight, light));
        }

        var dark = NormalizeThemeToken(options.DarkTheme);
        if (dark is not null)
        {
            pairs.Add(new(BitThemeAttributeNames.ThemeDark, dark));
        }

        if (available is not null)
        {
            pairs.Add(new(BitThemeAttributeNames.ThemeAvailable, string.Join(' ', available)));
        }
    }

    /// <summary>
    /// <see cref="BuildRootThemeAttributes(string?, string?)"/> as an attribute map, for splatting
    /// onto the root element of a Razor host page: <c>&lt;html lang="en" @attributes="…"&gt;</c>.
    /// </summary>
    /// <remarks>
    /// The string overload can only be interpolated into raw markup, which a <c>.razor</c> host
    /// (<c>App.razor</c> in a Blazor Web App) cannot do for a tag it also has to close - emitting the
    /// opening <c>&lt;html&gt;</c> as a <c>MarkupString</c> leaves the literal <c>&lt;/html&gt;</c>
    /// unbalanced and fails to compile. Both overloads are built from the same resolution, so they
    /// cannot drift apart.
    /// <para>
    /// Marker attributes carry <see langword="true"/> rather than a string, which is how Blazor
    /// renders a valueless attribute; theme names are already normalized and validated (see the
    /// remarks on <see cref="BuildRootThemeAttributes(string?, string?)"/>).
    /// </para>
    /// </remarks>
    public static IReadOnlyDictionary<string, object> BuildRootThemeAttributeMap(string? persistedPreference, string? defaultTheme = null)
    {
        return BuildRootThemeAttributeMap(persistedPreference, new BitThemeSsrOptions { DefaultTheme = defaultTheme });
    }

    /// <summary>
    /// <see cref="BuildRootThemeAttributeMap(string?, string?)"/> plus the document-level setup in
    /// <paramref name="options"/>, so the whole <c>bit-theme*</c> attribute set of the
    /// <c>&lt;html&gt;</c> element - persistence, the cookie mirror, view transitions, the
    /// theme-color sync and the light / dark pair - comes out of this one call rather than being
    /// spelled beside it. Names come from <see cref="BitThemeAttributeNames"/>, so a rename reaches
    /// every host page that uses this.
    /// </summary>
    public static IReadOnlyDictionary<string, object> BuildRootThemeAttributeMap(string? persistedPreference, BitThemeSsrOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var available = NormalizeAvailableThemes(options.AvailableThemes);
        var pairs = BuildRootThemeAttributePairs(persistedPreference, options, available, out _);
        AppendOptionAttributes(pairs, options, available);

        var map = new Dictionary<string, object>(pairs.Count, StringComparer.Ordinal);
        foreach (var (key, value) in pairs)
        {
            map[key] = value;
        }

        return map;
    }

    /// <summary>
    /// The single resolution both public overloads format. A list rather than a map because the
    /// string overload joins these in order and is pinned to emit
    /// <c>bit-theme-system bit-theme-default="…"</c> that way round. The map overload carries the
    /// order no further than <see cref="Dictionary{TKey, TValue}"/> happens to, which is fine:
    /// splatting is order-insensitive. <paramref name="available"/> is
    /// <see cref="BitThemeSsrOptions.AvailableThemes"/> already normalized, and <paramref name="pair"/> the
    /// pair the theme was resolved against.
    /// </summary>
    private static List<KeyValuePair<string, object>> BuildRootThemeAttributePairs(string? persistedPreference, BitThemeSsrOptions options,
        IReadOnlyList<string>? available, out BitThemeSsrPair pair)
    {
        var preference = NormalizeThemeToken(persistedPreference);
        var fallback = NormalizeThemeToken(options.DefaultTheme);
        pair = ResolveThemePair(options.LightTheme, options.DarkTheme, options.PersistedThemePair, preference, available);

        // The page's default names a theme of the pair it declares; a pair the visitor switched to
        // stands in for it - as the client's init does with its base theme.
        if (fallback is not null && pair.IsPersisted)
        {
            fallback = FitToPair(fallback, pair);
        }

        // Explicit "system" → follow the OS; the inline head script resolves light/dark before
        // paint. Carry a concrete default through for no-JS clients.
        if (preference == BitThemePresets.System)
        {
            return fallback is null || fallback == BitThemePresets.System
                ? [new(BitThemeAttributeNames.ThemeSystem, true)]
                : [new(BitThemeAttributeNames.ThemeSystem, true), new(BitThemeAttributeNames.ThemeDefault, fallback)];
        }

        // Concrete persisted preference → paint it directly (no flash). One stored as the light or dark
        // theme of the page's pair follows that pair - the app may have switched presets since - as the
        // client restores it, and so does one the page no longer offers, by its name's "dark" ending;
        // any other is painted as it is.
        if (preference is not null)
        {
            var theme = pair.StoredScheme switch
            {
                BitThemePresets.Dark => pair.Dark,
                BitThemePresets.Light => pair.Light,
                _ when pair.Offers(preference) => preference,
                _ => preference.EndsWith("dark", StringComparison.Ordinal) ? pair.Dark : pair.Light,
            };

            return [new(BitThemeAttributeNames.Theme, theme)];
        }

        // No stored preference: use the configured default theme, or follow the OS if none.
        if (fallback is not null && fallback != BitThemePresets.System)
        {
            return [new(BitThemeAttributeNames.Theme, fallback)];
        }

        return [new(BitThemeAttributeNames.ThemeSystem, true)];
    }

    /// <summary>
    /// The theme a response renders - the <see cref="BitThemeAttributeNames.Theme"/> of
    /// <see cref="BuildRootThemeAttributeMap(string?, BitThemeSsrOptions)"/>, <see langword="null"/> while the
    /// visitor follows the OS - and the pair it was resolved against, from one resolution: what
    /// <see cref="BitThemeHead"/> paints the browser chrome for.
    /// </summary>
    internal static string? ResolveRenderedTheme(string? persistedPreference, BitThemeSsrOptions options, out BitThemeSsrPair pair)
    {
        var attributes = BuildRootThemeAttributePairs(persistedPreference, options, NormalizeAvailableThemes(options.AvailableThemes), out pair);

        return attributes.Find(attribute => attribute.Key == BitThemeAttributeNames.Theme).Value as string;
    }

    /// <summary>
    /// Normalizes a theme key (trim + lower-case invariant) and validates it as a safe
    /// <c>[a-z0-9-]</c> token. Returns <see langword="null"/> for blank or invalid input so callers
    /// treat it as "no preference" - this also prevents a tampered cookie value from being emitted
    /// into the document.
    /// </summary>
    private static string? NormalizeThemeToken(string? value) => BitThemeName.NormalizeToken(value, out _);

    /// <summary>
    /// The light / dark pair a response resolves its theme against: the visitor's stored pair
    /// (<paramref name="persistedPair"/>) when it is valid, differs from the declared one and is offered
    /// (<paramref name="availableThemes"/>), else the declared pair, defaulting to the core <c>light</c> /
    /// <c>dark</c> - carrying the stored scheme marker along in that case, or the scheme the stored
    /// <paramref name="persistedPreference"/> was of a stored pair set aside. The precedence of the
    /// client's init and of the inline script.
    /// </summary>
    internal static BitThemeSsrPair ResolveThemePair(string? lightTheme, string? darkTheme, string? persistedPair,
        string? persistedPreference = null, IReadOnlyCollection<string>? availableThemes = null)
    {
        var light = NormalizeThemeToken(lightTheme) ?? BitThemePresets.Light;
        var dark = NormalizeThemeToken(darkTheme) ?? BitThemePresets.Dark;

        // The client's Theme.isAvailable: what the page lists, plus "system" and the declared pair whether
        // listed or not; null when it lists nothing, and every name is offered.
        var offered = availableThemes is null
            ? null
            : new HashSet<string>(availableThemes, StringComparer.Ordinal) { BitThemePresets.System, light, dark };

        var (storedPair, storedScheme) = ParseStoredThemePair(persistedPair);

        if (storedPair is { } stored && (stored.Light != light || stored.Dark != dark)
            && (offered is null || (offered.Contains(stored.Light) && offered.Contains(stored.Dark))))
        {
            return new(stored.Light, stored.Dark, IsPersisted: true, StoredScheme: null, offered);
        }

        // A stored pair the page declares itself, or no longer offers, is set aside as the client sets it
        // aside, and a preference of it carried onto the declared pair as the scheme it was.
        if (storedPair is { } setAside)
        {
            var preference = NormalizeThemeToken(persistedPreference);
            storedScheme = preference == setAside.Dark ? BitThemePresets.Dark
                : preference == setAside.Light ? BitThemePresets.Light
                : null;
        }

        return new(light, dark, IsPersisted: false, storedScheme, offered);
    }

    /// <summary>
    /// The names <see cref="BitThemeSsrOptions.AvailableThemes"/> lists, normalized and validated like
    /// every other name here and in the order given, without repeats; <see langword="null"/> when none is
    /// left - the page then does not say, and every stored name is restored as it is.
    /// </summary>
    internal static IReadOnlyList<string>? NormalizeAvailableThemes(IEnumerable<string>? themes)
    {
        if (themes is null) return null;

        var names = themes.Select(NormalizeThemeToken).OfType<string>().Distinct(StringComparer.Ordinal).ToList();

        return names.Count == 0 ? null : names;
    }

    /// <summary>
    /// Reads what the client stores beside the preference - <c>"&lt;light&gt; &lt;dark&gt;"</c>, a pair,
    /// or <c>light</c> / <c>dark</c>, which of the page's pair the preference is - URL-encoded or not,
    /// since that is up to how the cookie was read, and validates the names like every other one here.
    /// </summary>
    private static ((string Light, string Dark)? Pair, string? Scheme) ParseStoredThemePair(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return (null, null);

        var parts = Uri.UnescapeDataString(value).Split(' ');

        if (parts.Length == 1)
        {
            return (null, parts[0] is BitThemePresets.Light or BitThemePresets.Dark ? parts[0] : null);
        }

        if (parts.Length != 2) return (null, null);

        var light = NormalizeThemeToken(parts[0]);
        var dark = NormalizeThemeToken(parts[1]);

        return light is null || dark is null ? (null, null) : ((light, dark), null);
    }

    /// <summary>
    /// The theme of <paramref name="pair"/> that stands for one outside it: its dark theme for a name
    /// ending in <c>dark</c> (the stylesheets' <c>[bit-theme$="dark"]</c> rule), its light theme for one
    /// ending in <c>light</c>; anything else - a member of the pair, <c>system</c>, a theme of neither
    /// scheme - as it is. The client's <c>Theme.fitToPair</c>, applied to the page's own default theme
    /// once the visitor's pair stands in for the declared one.
    /// </summary>
    internal static string FitToPair(string theme, BitThemeSsrPair pair)
    {
        if (theme == BitThemePresets.System || theme == pair.Light || theme == pair.Dark) return theme;
        if (theme.EndsWith("dark", StringComparison.Ordinal)) return pair.Dark;
        if (theme.EndsWith("light", StringComparison.Ordinal)) return pair.Light;
        return theme;
    }

    private static string BuildInlineScriptBody()
    {
        // Centralizing names through BitThemeAttributeNames means the inline script picks up renames
        // automatically - the previous version hard-coded each attribute literal twice (here and in
        // bit-theme.ts), which was a maintenance hazard.
        var theme = BitThemeAttributeNames.Theme;
        var themeDefault = BitThemeAttributeNames.ThemeDefault;
        var themeSystem = BitThemeAttributeNames.ThemeSystem;
        var themePersist = BitThemeAttributeNames.ThemePersist;
        var themePersistCookie = BitThemeAttributeNames.ThemePersistCookie;
        var themeDark = BitThemeAttributeNames.ThemeDark;
        var themeLight = BitThemeAttributeNames.ThemeLight;
        var themeAvailable = BitThemeAttributeNames.ThemeAvailable;
        var storageKey = BitThemeAttributeNames.ThemeStorageKey;
        var cookieName = BitThemeCookie.PreferenceCookieName;
        var pairStorageKey = BitThemeAttributeNames.ThemePairStorageKey;
        var pairCookieName = BitThemeCookie.PairCookieName;

        // The inline script is intentionally compact; it runs on every first paint before stylesheets.
        // Logic mirrors Theme.init in bit-theme.ts, including the localStorage→cookie persistence
        // fallback so a cookie-only (SSR) persistence setup paints correctly with no flash.
        return
            "(function(){var r=document.documentElement," +
            $"k='{storageKey}'," +
            $"ck='{cookieName}'," +
            $"lt=r.getAttribute('{themeLight}')||'light'," +
            $"dk=r.getAttribute('{themeDark}')||'dark'," +
            // The declared pair, kept while lt / dk may become the visitor's: it is always offered.
            "dl=lt,dd=dk," +
            "m=window.matchMedia&&matchMedia('(prefers-color-scheme:dark)').matches," +
            // One read of a stored value, for the preference and the pair alike: localStorage first,
            // then the cookie - Theme.getPersisted's order.
            "c=function(n){var x=('; '+document.cookie).match('; '+n+'=([^;]*)');if(!x)return null;try{return decodeURIComponent(x[1]);}catch(e){return x[1];}}," +
            $"g=function(sk,cn){{var v=null;if(r.hasAttribute('{themePersist}')){{try{{v=localStorage.getItem(sk);}}catch(e){{}}}}if(!v&&r.hasAttribute('{themePersistCookie}')){{v=c(cn);}}return v;}}," +
            // Theme.isAvailable: what bit-theme-available lists, lower-cased as the server normalizes it,
            // everything when it lists nothing, and "system" and the declared pair whether listed or not.
            $"al=(r.getAttribute('{themeAvailable}')||'').trim().toLowerCase().split(/\\s+/)," +
            "av=function(v){return !al[0]||v==='system'||v===dl||v===dd||al.indexOf(v.toLowerCase())>=0;}," +
            "s=g(k,ck)," +
            // What is stored beside the preference: the pair the visitor switched to (Theme.setPair),
            // when it is not the declared one and is offered, or which of the declared pair the
            // preference is (sc) - read off a stored pair set aside too, as Theme.init does.
            $"p=(g('{pairStorageKey}','{pairCookieName}')||'').split(' '),ps=p.length===2&&!!p[0]&&!!p[1]," +
            "rp=ps&&!(p[0]===lt&&p[1]===dk)&&av(p[0])&&av(p[1])," +
            "sc=p.length===1&&(p[0]==='light'||p[0]==='dark')?p[0]:ps&&!rp?(s===p[1]?'dark':s===p[0]?'light':null):null," +
            // Theme.fitToPair: a theme outside the pair becomes the pair's theme of its scheme.
            "f=function(v){return v==='system'||v===lt||v===dk?v:/dark$/.test(v)?dk:/light$/.test(v)?lt:v;};" +
            "if(rp){lt=p[0];dk=p[1];}" +
            // Fall back to the CONFIGURED light theme (lt), not the literal 'light': BitTheme.ts init
            // resolves its base to Theme._lightTheme (= bit-theme-light's value, or the visitor's pair).
            // Using 'light' here would paint a different attribute than hydration for
            // <html bit-theme-light="fluent-light"> with no bit-theme/-default/-system - a flash of the
            // wrong theme. lt already defaults to 'light', so this is strictly safer.
            $"var base=r.getAttribute('{theme}')||r.getAttribute('{themeDefault}')||lt;" +
            $"if(r.hasAttribute('{themeSystem}')){{base=m?dk:lt;}}else if(rp){{base=f(base);}}" +
            // A preference stored as the light or dark theme of the declared pair follows that pair (the
            // app may have switched presets since), and so does one the page no longer offers, by its
            // name's "dark" ending; any other is applied as it is. A visitor's pair (lt / dk) is always
            // offered, since rp holds only one that av passes.
            "var cur=base;if(s){cur=s==='system'?s:sc?(sc==='dark'?dk:lt):av(s)?s:/dark$/.test(s)?dk:lt;}" +
            "if(cur==='system'){cur=m?dk:lt;}" +
            $"r.setAttribute('{theme}',cur);}})();";
    }

    // Internal rather than private so BitAccentColorSsr (in Bit.BlazorUI.Extras, via
    // InternalsVisibleTo) encodes its own inline script's nonce through this same routine - two
    // copies would let a hardening applied to one silently miss the other.
    internal static string HtmlEncodeAttribute(string value)
    {
        // Minimal attribute-context encoding; we don't want a full WebUtility dep just for this and
        // CSP nonces are constrained to base64url chars in practice. Encode the characters that can
        // break out of a double-quoted attribute or alter parsing.
        var builder = new System.Text.StringBuilder(value.Length);
        foreach (var ch in value)
        {
            switch (ch)
            {
                case '&': builder.Append("&amp;"); break;
                case '"': builder.Append("&quot;"); break;
                case '<': builder.Append("&lt;"); break;
                case '>': builder.Append("&gt;"); break;
                default: builder.Append(ch); break;
            }
        }
        return builder.ToString();
    }
}
