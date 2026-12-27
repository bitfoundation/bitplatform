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
    /// The accent colors of the app: the swatches the switchers offer, the palettes the head
    /// emits, and the list a persisted value is validated against on restore. When null, the
    /// <see cref="BitAccentColorSwitcher.DefaultAccents"/> (the six
    /// <see cref="BitAccentColorPresets"/> hues) are used.
    /// </summary>
    public IReadOnlyList<BitAccentColorItem>? Accents { get; set; }

    /// <summary>
    /// Derives the theme tokens from an accent, for a design system whose color roles do not come
    /// from its seed the way <see cref="BitThemeFactory"/> derives them (e.g. Material 3's tonal
    /// schemes). Receives the accent as a lower-case <c>#rrggbb</c> hex and whether the theme is
    /// dark, and returns the CSS custom properties to apply (<c>--bit-clr-pri</c> and the like, see
    /// <see cref="BitCss.Var"/>), which replace the generated palette altogether: a token left out
    /// keeps the stylesheet's value. The runtime overrides and the first-paint CSS of both CSS
    /// strategies are built from it alike. When null, <see cref="BitThemeFactory"/> derives the
    /// whole palette.
    /// </summary>
    /// <remarks>
    /// <para>
    /// It has to be a pure function of its two arguments: the first-paint CSS built from it is cached
    /// per accent for as long as the delegate lives, and the server and the client have to derive the
    /// same values. An entry whose name is not a custom property, or whose value could escape its CSS
    /// declaration, is dropped.
    /// </para>
    /// <para>
    /// It is not called for <see cref="BitAccentColorPresets.Blue"/>, which stays the "no override"
    /// accent: picking it clears the overrides and leaves the app's own stylesheets to paint.
    /// </para>
    /// <para>
    /// The first-paint CSS a browser already holds is only invalidated by the library version, so
    /// after changing what this returns, change the <see cref="BitAccentColorHead.StylesheetHref"/>
    /// of a linked stylesheet too (e.g. a query of its own). A
    /// <see cref="BitAccentColorFirstPaintStrategy.StoredCss"/> snapshot corrects itself on the
    /// visitor's next load, once the client is up.
    /// </para>
    /// </remarks>
    public Func<string, bool, IReadOnlyDictionary<string, string>>? DeriveTokens { get; set; }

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
