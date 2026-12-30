namespace Bit.BlazorUI;

/// <summary>
/// The app-wide configuration of the accent color feature: which accents are offered, how the
/// picked one is persisted, and how it reaches the first paint. The host page's
/// <see cref="BitAccentColorHead"/> and every <see cref="BitAccentColorSwitcher"/> are the head and
/// body halves of one mechanism, so they have to agree on these values - state them once, in code
/// both the server and the client compile: either register the configuration in DI through the
/// accentColor option of AddBitBlazorUIExtrasServices (in the service-registration method the
/// server and client Program.cs share), which every component falls back to when no Config
/// parameter is handed to it, or define one shared instance (e.g. a static field in a shared
/// project) and pass that same instance to each of them. Sharing one instance makes divergence
/// inexpressible. On the runtime side the values are fixed app-wide by the first
/// <see cref="BitAccentColorService.InitializeAsync"/> call.
/// </summary>
public class BitAccentColorConfig
{
    /// <summary>
    /// The accent colors of the app: the swatches the switchers offer and the palettes the head
    /// emits. When null, the <see cref="BitAccentColorSwitcher.DefaultAccents"/> (the six
    /// <see cref="BitAccentColorPresets"/> hues) are used.
    /// </summary>
    /// <remarks>
    /// It does not limit what is restored: any persisted hex color is, and no swatch marks one that is not
    /// in the list. So a visitor who picked an accent the app has since removed keeps it until they pick
    /// another one.
    /// </remarks>
    public IReadOnlyList<BitAccentColorItem>? Accents { get; set; }

    /// <summary>
    /// Derives the theme tokens from an accent, for a design system whose color roles do not come
    /// from its seed the way <see cref="BitThemeFactory"/> derives them (e.g. Material 3's tonal
    /// schemes). Receives the accent, whether the theme is dark, and the design system of the page (see
    /// <see cref="BitAccentColorDerivationContext"/>), and returns the CSS custom properties to apply
    /// (<c>--bit-clr-pri</c> and the like, see <c>BitCss.Var</c>), which replace the generated palette
    /// altogether: a token left out keeps the stylesheet's value, unless it is an alias of a returned one
    /// (see the remarks). Returning null keeps the palette <see cref="BitThemeFactory"/> derives, and an
    /// empty dictionary applies nothing. The runtime overrides and the first-paint CSS of both CSS strategies
    /// are built from it alike. When null, <see cref="BitThemeFactory"/> derives the whole palette.
    /// </summary>
    /// <remarks>
    /// <para>
    /// It has to be a pure function of its context, and must not throw: the first-paint CSS built from it is
    /// cached per accent and design system for as long as the delegate lives, and the server and the client have
    /// to derive the same values. The cache belongs to the delegate, so keep one (a static method group, or
    /// the one this configuration holds) rather than creating one per call.
    /// </para>
    /// <para>
    /// An entry whose name is not a custom property, or whose value could escape its CSS declaration (a
    /// <c>;</c>, a brace, a bracket or a quote left open), is dropped. A trailing <c>!important</c> is
    /// removed from a value: the runtime writes the tokens inline, where the browser refuses it.
    /// </para>
    /// <para>
    /// The packaged stylesheets build some tokens from others: the tooltip colors from the surfaces and the
    /// text, <c>--bit-shd-focus-ring</c> from the page background and the primary focus color, the text color and the
    /// tint of each role (<c>--bit-clr-pri-fg</c>, <c>--bit-clr-pri-tint</c>) from the role, the shadows
    /// (<c>--bit-shd-card</c> and the rest of <c>--bit-shd-*</c>) from the callout shadow, the tertiary border and the
    /// text, the <c>--bit-sem-*</c> tokens. When a returned token feeds one of those, the packaged recipe of it is
    /// declared again next to the runtime overrides, over a value the app's own stylesheet gives it - so return
    /// that alias too when the app has its own. The focus colors are the other way around: Fluent's
    /// <c>--bit-clr-pri-focus</c> follows <c>--bit-clr-pri</c> in the first-paint CSS but not under the
    /// runtime overrides, so return the focus color along with the role color.
    /// </para>
    /// <para>
    /// What it returns is painted over every design system the app offers, unless
    /// <see cref="DesignSystemAttribute"/> and <see cref="DesignSystems"/> tell them apart. Among the pages of
    /// one design system the first-paint CSS is split on dark alone, so a dark theme needs a name ending in
    /// <c>dark</c>, and <see cref="BitAccentColorDerivationContext.ThemeName"/> is only known to the runtime.
    /// </para>
    /// <para>
    /// A delegate cannot be serialized, so a configuration that has one cannot be the <c>Config</c> of a
    /// <see cref="BitAccentColorSwitcher"/> that a statically rendered page or layout gives a
    /// <c>@rendermode</c>: Blazor writes the parameters of such a component into the page as JSON, and the
    /// request fails. Register the configuration in DI instead, or hand it over inside an interactive
    /// component of the app's own.
    /// </para>
    /// <para>
    /// It is not called for <see cref="BitAccentColorPresets.Blue"/>, which stays the "no override"
    /// accent: picking it clears the overrides and leaves the app's own stylesheets to paint.
    /// </para>
    /// <para>
    /// Change <see cref="DeriveTokensVersion"/> whenever what this returns changes: the library cannot see
    /// that on its own, and a browser keeps the first-paint CSS it already holds.
    /// </para>
    /// </remarks>
    public Func<BitAccentColorDerivationContext, IReadOnlyDictionary<string, string>?>? DeriveTokens { get; set; }

    /// <summary>
    /// The attribute of the root <c>&lt;html&gt;</c> element that names the design system the page is drawn
    /// in (e.g. <c>"data-design-system"</c>), for an app with more than one. With <see cref="DesignSystems"/>
    /// it lets <see cref="DeriveTokens"/> derive each of them on its own: the runtime hands it the attribute's
    /// value, and the first-paint CSS is scoped by it. The app sets the attribute itself, in the served markup
    /// or before the first paint. Use a <c>data-*</c> attribute: CSS matches the values of some HTML attributes
    /// (<c>dir</c>, <c>lang</c>) in any case, where the runtime matches them exactly. The name starts with an
    /// ASCII letter and holds only ASCII letters, digits, <c>-</c> and <c>_</c>. When null, every page is
    /// derived alike.
    /// </summary>
    /// <remarks>
    /// <para>
    /// It is read each time the accent is applied. An app that changes it on a live page calls
    /// <see cref="BitAccentColorService.ReapplyAsync"/> afterwards, to derive the accent for the new design system.
    /// </para>
    /// <para>
    /// An enhanced navigation (Blazor's in statically rendered pages) needs no call, as the accent follows it to the
    /// design system of the next page. It does take every attribute off the root element that the server did not render,
    /// so an app that sets this one from a script sets it again in a listener of Blazor's <c>enhancedload</c>.
    /// </para>
    /// </remarks>
    public string? DesignSystemAttribute { get; set; }

    /// <summary>
    /// The values of <see cref="DesignSystemAttribute"/> that <see cref="DeriveTokens"/> tells apart (e.g.
    /// <c>["material", "glass"]</c>), matched exactly. The first-paint CSS carries the tokens of each, since one
    /// stylesheet or snapshot serves every page of the app, so it grows with each. A page with any other
    /// value, or without the attribute, is derived with a null
    /// <see cref="BitAccentColorDerivationContext.DesignSystem"/>.
    /// </summary>
    public IReadOnlyList<string>? DesignSystems { get; set; }

    /// <summary>
    /// Names the derivation of <see cref="DeriveTokens"/> (e.g. <c>"shop-2"</c>), so a browser does not paint
    /// the CSS of another one. It is stamped, next to the library version, into the
    /// <see cref="BitAccentColorFirstPaintStrategy.StoredCss"/> snapshot, which the inline head script then
    /// only paints for the same name, and into the address of a linked
    /// <see cref="BitAccentColorHead.StylesheetHref"/>. Change it whenever the derived tokens, the
    /// <see cref="DesignSystemAttribute"/> or the <see cref="DesignSystems"/> change, and give each app its own
    /// when several share an origin, since they share its localStorage. When null, only the library version
    /// tells two derivations apart.
    /// </summary>
    public string? DeriveTokensVersion { get; set; }

    /// <summary>
    /// How the accent palette reaches the very first paint of a page load, before any Blazor
    /// runtime is up: None (the default) applies the accent after hydration only, StaticCss keys a
    /// prebuilt all-accents stylesheet on the bit-accent root attribute, StoredCss keeps a snapshot
    /// of the generated palette CSS in localStorage. The CSS strategies restore from the stores
    /// <see cref="Persistence"/> enables, so they need a persistence other than None to have any
    /// effect.
    /// </summary>
    public BitAccentColorFirstPaintStrategy FirstPaintStrategy { get; set; }

    /// <summary>
    /// The stores the picked accent is persisted to: LocalStorage, Cookie, or both (All); None
    /// (the default) keeps the accent for the current session only. The cookie half is what lets
    /// the server read the preference while prerendering (SSR) - see <see cref="BitAccentColorSsr"/> -
    /// so enable it when the server takes part in painting or seeding the accent.
    /// </summary>
    public BitAccentColorPersistence Persistence { get; set; }
}
