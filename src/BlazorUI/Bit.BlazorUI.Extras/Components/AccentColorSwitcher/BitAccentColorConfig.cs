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
    /// schemes). Receives the accent as a lower-case <c>#rrggbb</c> hex and whether the theme is
    /// dark, and returns the CSS custom properties to apply (<c>--bit-clr-pri</c> and the like, see
    /// <c>BitCss.Var</c>), which replace the generated palette altogether: a token left out keeps the
    /// stylesheet's value, unless it is an alias of a returned one (see the remarks). The runtime
    /// overrides and the first-paint CSS of both CSS strategies are built from it alike. When null,
    /// <see cref="BitThemeFactory"/> derives the whole palette.
    /// </summary>
    /// <remarks>
    /// <para>
    /// It has to be a pure function of its two arguments, and must not throw: the first-paint CSS built
    /// from it is cached per accent for as long as the delegate lives, and the server and the client have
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
    /// text, <c>--bit-shd-focus-ring</c> from the page background and the primary focus color, the
    /// <c>--bit-sem-*</c> tokens. When a returned token feeds one of those, the runtime declares the packaged
    /// recipe of it again next to the overrides, over a value the app's own stylesheet gives it - so return
    /// that alias too when the app has its own. The focus colors are the other way around: Fluent's
    /// <c>--bit-clr-pri-focus</c> follows <c>--bit-clr-pri</c> in the first-paint CSS but not under the
    /// runtime overrides, so return the focus color along with the role color.
    /// </para>
    /// <para>
    /// It is told whether the theme is dark (its name ends in <c>dark</c>), not which theme it is, because
    /// the first-paint CSS is split on that alone. So what it returns is painted over every design system the
    /// app offers, and a dark theme needs a name ending in <c>dark</c>.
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
    public Func<string, bool, IReadOnlyDictionary<string, string>>? DeriveTokens { get; set; }

    /// <summary>
    /// Names the derivation of <see cref="DeriveTokens"/> (e.g. <c>"shop-2"</c>), so a browser does not paint
    /// the CSS of another one. It is stamped, next to the library version, into the
    /// <see cref="BitAccentColorFirstPaintStrategy.StoredCss"/> snapshot, which the inline head script then
    /// only paints for the same name, and into the address of a linked
    /// <see cref="BitAccentColorHead.StylesheetHref"/>. Change it whenever the derived tokens change, and give
    /// each app its own when several share an origin, since they share its localStorage. When null, only the
    /// library version tells two derivations apart.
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
