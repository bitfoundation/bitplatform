using Microsoft.Extensions.Logging;

namespace Bit.BlazorUI;

/// <summary>
/// Owns the accent color the <see cref="BitAccentColorSwitcher"/> instances pick: the applied theme
/// overlay, the store copies that survive a refresh (per the configured
/// <see cref="BitAccentColorPersistence"/>; nothing is persisted by default - and additionally an
/// app-supplied <see cref="IBitAccentColorStore"/>, when one is registered), and the re-derivation
/// a dark/light switch needs.
/// </summary>
/// <remarks>
/// This lives above the switcher because the accent applies to the whole app: a scoped service is
/// what keeps every switcher instance showing and setting the same one color, restores the accent
/// after a refresh that lands on a page without a switcher, and keeps the overlay in step with a
/// theme toggle made anywhere in the app.
/// </remarks>
public class BitAccentColorService : IDisposable
{
    private readonly IJSRuntime _js;
    private readonly ILogger? _logger;
    private readonly BitThemeManager _themeManager;
    private readonly IBitAccentColorStore? _customStore;
    private readonly BitAccentColorConfig? _registeredConfig;
    private readonly BitThemeNotifications _themeNotifications;

    /// <summary>
    /// The one interactive restore, kept from the call that started it so every later caller awaits
    /// that same work instead of returning while it is still in flight. Null until an interactive
    /// call gets past the runtime check, which is also what "the stores have been read" is tested by.
    /// </summary>
    private Task? _initialization;
    private BitAccentColorFirstPaintStrategy _firstPaintStrategy = BitAccentColorFirstPaintStrategy.None;
    private BitAccentColorPersistence _persistence = BitAccentColorPersistence.None;
    private BitAccentColorDerivation _derivation;
    private string? _deriveTokensVersion;
    private IReadOnlyList<BitAccentColorItem> _accents = BitAccentColorSwitcher.DefaultAccents;

    /// <summary>
    /// Serializes the theme-lookup + apply + persist sequence of an accent transition, so
    /// overlapping restore / pick / scheme-switch work cannot land out of order and leave a stale
    /// palette as the final applied state.
    /// </summary>
    private readonly SemaphoreSlim _transitionGate = new(1, 1);

    /// <summary>
    /// Monotonic stamp of the latest accent-changing transition (a pick or a restore; a
    /// scheme-switch reapply changes no accent state and does not stamp). A transition that finds a
    /// newer stamp once it holds <see cref="_transitionGate"/> abandons itself: the newer request is
    /// already queued behind it and will apply, persist and announce the up-to-date accent.
    /// </summary>
    private int _transitionVersion;

    public BitAccentColorService(IJSRuntime js, BitThemeManager themeManager, BitThemeNotifications themeNotifications, ILoggerFactory? loggerFactory = null, IBitAccentColorStore? customStore = null, BitAccentColorConfig? registeredConfig = null)
    {
        _js = js;
        _customStore = customStore;
        _themeManager = themeManager;
        _registeredConfig = registeredConfig;
        // Ahead of InitializeAsync, so an app that only ever calls ApplyAsync (a color picker of its own, no
        // switcher on the page) gets its own tokens rather than the generated palette.
        _derivation = BitAccentColorDerivation.Create(registeredConfig);
        _themeNotifications = themeNotifications;
        _logger = loggerFactory?.CreateLogger<BitAccentColorService>();
    }

    /// <summary>
    /// The accent currently applied, as the canonical hex of the matching
    /// <see cref="BitAccentColorItem"/>. <see cref="BitAccentColorPresets.Blue"/> is the packaged
    /// palette's own primary, i.e. "no override".
    /// </summary>
    public string ActiveAccent { get; private set; } = BitAccentColorPresets.Blue;

    /// <summary>Raised after <see cref="ActiveAccent"/> changes, so the switchers can re-render.</summary>
    public event EventHandler? AccentChanged;

    /// <summary>
    /// Adopts the accent the server read from the <see cref="BitAccentColorNames.CookieName"/>
    /// cookie while prerendering, so the prerendered markup already marks the right swatch as active
    /// instead of blinking from the default to the visitor's color once the client comes up. Paints
    /// nothing: the matching palette reaches the same response through the selected strategy's
    /// first-paint machinery (see <see cref="BitAccentColorSsr"/>). A missing or invalid value is
    /// ignored.
    /// </summary>
    /// <remarks>
    /// The value is validated as plain hex rather than against the configured accents, because this
    /// runs (from a layout's initialization) before any switcher has installed a custom accent list -
    /// list-validating here would silently drop the seed of every custom-accent app. Matching
    /// <see cref="ApplyAsync"/>'s off-list policy, a syntactically valid hex is trusted; it only
    /// affects the visitor whose own cookie carried it.
    /// </remarks>
    public void SeedFromPrerender(string? accent)
    {
        // The interactive pass has already read the authoritative store; letting a (possibly stale)
        // cascaded value overwrite it afterwards would undo a fresh pick.
        if (_initialization is not null) return;

        var normalized = Canonicalize(accent);
        if (normalized is null || normalized == ActiveAccent) return;

        ActiveAccent = normalized;

        AccentChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Restores the persisted accent, applies it, and starts tracking dark/light switches. Reading
    /// the stores needs interactivity, so callers have to wait for the first render; calling it
    /// during prerendering is a no-op that leaves the service ready to initialize on the retry.
    /// Safe to call repeatedly - only the first interactive call does the work, and its
    /// <paramref name="config"/> becomes the app-wide restore configuration - and the returned task
    /// completes for every caller only once that work has, so a call made while it is in flight is
    /// a wait for it rather than a pass through an accent that has not been read yet.
    /// </summary>
    /// <param name="config">
    /// The app-wide accent configuration; <see langword="null"/> falls back to the
    /// <see cref="BitAccentColorConfig"/> registered in DI (the accentColor option of
    /// AddBitBlazorUIExtrasServices), and with neither, <see cref="BitAccentColorSwitcher.DefaultAccents"/>
    /// are kept with no persistence and no first-paint machinery. A persisted accent outside the
    /// configured ones is restored all the same - <see cref="ApplyAsync"/> can apply and persist one,
    /// and the first-paint machinery paints whatever the stores carry - re-validated as plain hex,
    /// which is what keeps a tampered store value out of <see cref="BitThemeFactory"/>. No swatch
    /// marks it active, because none of them is it.
    /// </param>
    public Task InitializeAsync(BitAccentColorConfig? config = null)
    {
        // Every caller is handed the one restore, rather than the ones arriving after it started
        // returning to a still-default ActiveAccent: a second switcher whose first render completes
        // mid-restore would take that default for the restored accent and mark its swatch active,
        // ringing the packaged primary next to the CSS-marked one the visitor actually picked until
        // the restore lands and re-renders it away.
        if (_initialization is not null) return _initialization;

        config ??= _registeredConfig;

        if (config?.Accents is not null) _accents = config.Accents;
        _firstPaintStrategy = config?.FirstPaintStrategy ?? BitAccentColorFirstPaintStrategy.None;
        _persistence = config?.Persistence ?? BitAccentColorPersistence.None;
        _derivation = BitAccentColorDerivation.Create(config);
        _deriveTokensVersion = config?.DeriveTokensVersion;

        // Prerendering / disconnected circuit: nothing is restored and nothing is remembered, so the
        // next call - the interactive one - runs this from the top again.
        if (_js.IsRuntimeInvalid()) return Task.CompletedTask;

        return _initialization = RestoreAsync();
    }

    private async Task RestoreAsync()
    {
        // Subscribed here rather than in the constructor because attaching the handler kicks off the
        // JS notifier registration, which can only succeed once the client is live.
        _themeNotifications.ThemeChanged += OnThemeChanged;

        var version = ++_transitionVersion;

        string? persisted = null;

        // An app-supplied store outranks the web stores: it is the copy the app itself owns (e.g.
        // native preferences in a Hybrid host), while localStorage / the cookie may lag behind it.
        if (_customStore is not null)
        {
            try
            {
                persisted = await _customStore.GetAccentAsync();
            }
            catch (Exception ex)
            {
                _logger?.LogWarning(ex, "Reading the persisted accent from the custom store failed.");
            }
        }

        // Blank counts as "the custom store has nothing", same as null: a store returning an empty
        // string would otherwise skip the web stores and restore no accent at all.
        if (string.IsNullOrEmpty(persisted))
        {
            try
            {
                persisted = await _js.BitAccentColorGetPersisted(_persistence);
            }
            catch (Exception ex)
            {
                _logger?.LogWarning(ex, "Reading the persisted accent failed.");
            }
        }

        // Validated as hex rather than against the offered accents, the same policy ApplyAsync and
        // SeedFromPrerender apply: an accent this switcher does not offer as a swatch is still a real
        // accent - ApplyAsync takes one and persists it - and it is what the first-paint machinery has
        // already painted from the very store read above. Dropping it here would restore the packaged
        // primary onto a page painted in the visitor's accent, and the switchers, which take this state
        // for the answer, would mark the default swatch active where the pre-paint marker (keyed on the
        // stored token) had correctly marked none. A value that is not hex at all is still rejected, and
        // a hex one only ever reaches the factory for the visitor whose own store carried it.
        var stored = Canonicalize(persisted);

        // Nothing restored and nothing seeded, so there is no overlay to apply and nothing to
        // persist. This is the path almost every visit takes, so it is worth keeping off the
        // interop calls below. Nothing painted by the first-paint machinery survives here either:
        // the inline head script removed the bit-accent attribute the StaticCss stylesheet keys on,
        // and the guard script following the StoredCss style removed that style - both before first
        // paint, which is earlier than anything reachable from this side of hydration.
        if (stored is null && IsNeutral(ActiveAccent)) return;

        var changed = false;

        await _transitionGate.WaitAsync();
        try
        {
            if (version != _transitionVersion) return; // The user already picked an accent; this restore is stale.

            // The overlay is applied even when the prerender seed already put us on this accent: the
            // first paint came through a stylesheet rule, which the WebAssembly and Hybrid clients never
            // receive. Applying through BitAccentColorApply also rewrites both stores from whichever one
            // answered - a divergence left standing here would otherwise be permanent - and refreshes
            // (or drops) the StoredCss snapshot for the running library version.
            var accent = stored ?? ActiveAccent;

            // Only a store can report a change here - matching the seed, or falling back to it, is what
            // the switchers already rendered.
            changed = stored is not null && stored != ActiveAccent;

            ActiveAccent = accent;

            await ApplyCoreAsync(accent, _firstPaintStrategy, _persistence);
        }
        finally
        {
            _transitionGate.Release();
        }

        if (changed)
        {
            AccentChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>
    /// Applies <paramref name="accentColor"/> as the accent and persists it, per the first-paint
    /// strategy and persistence configured by the first <see cref="InitializeAsync"/> call. The
    /// configuration deliberately cannot vary per apply: it describes the app's first-paint setup,
    /// so letting one caller deviate would tear down the stores and attribute every other caller
    /// relies on. Values outside the configured accents (or
    /// <see cref="BitAccentColorSwitcher.DefaultAccents"/>) are re-validated as plain hex, so an app
    /// can programmatically apply an accent it never offers as a swatch; anything that is not a
    /// valid <c>#RGB</c>/<c>#RRGGBB</c> hex is ignored. The tokens come from the
    /// <see cref="BitAccentColorConfig.DeriveTokens"/> of that configuration - before the first
    /// <see cref="InitializeAsync"/> call, of the one registered in DI - and from
    /// <see cref="BitThemeFactory"/> without one.
    /// </summary>
    /// <param name="accentColor">The accent color to apply.</param>
    public async Task ApplyAsync(string accentColor)
    {
        var accent = Canonicalize(accentColor);
        if (accent is null) return;

        var version = ++_transitionVersion;

        ActiveAccent = accent;

        await _transitionGate.WaitAsync();
        try
        {
            if (version != _transitionVersion) return; // A newer pick supersedes this one.

            await ApplyCoreAsync(accent, _firstPaintStrategy, _persistence);
        }
        finally
        {
            _transitionGate.Release();
        }

        AccentChanged?.Invoke(this, EventArgs.Empty);
    }

    private async Task ApplyCoreAsync(string accent, BitAccentColorFirstPaintStrategy firstPaintStrategy, BitAccentColorPersistence persistence)
    {
        try
        {
            if (IsNeutral(accent))
            {
                // The packaged palette's own primary reproduces that palette exactly - clearing the
                // overrides, the attribute and the stores reaches the same place without pushing
                // ~280 custom properties across the interop boundary to do it, and leaves the next
                // load painting the default with no work at all.
                await _themeManager.ClearBitThemeOverridesAsync();
                await _js.BitAccentColorClear();
                await PersistToCustomStoreAsync(null);
                return;
            }

            await ApplyForThemeAsync(accent, await _themeManager.GetCurrentThemeAsync());

            // The None strategy keeps the pre-first-paint document untouched: the enabled stores are
            // still written (they are what restores the accent after hydration), but no bit-accent
            // attribute is set and no palette snapshot is kept - and any of either left behind by a
            // CSS strategy is dropped, as is any store the persistence flags disable, so switching
            // configurations self-heals.
            var setAttribute = firstPaintStrategy is not BitAccentColorFirstPaintStrategy.None;
            var snapshotCss = firstPaintStrategy is BitAccentColorFirstPaintStrategy.StoredCss ? BitAccentColorSsr.BuildSnapshotCss(accent, _derivation) : null;
            await _js.BitAccentColorApply(BitAccentColorSsr.NormalizeToken(accent)!, snapshotCss, BitAccentColorSsr.GetCssVersion(_deriveTokensVersion), setAttribute, persistence);

            await PersistToCustomStoreAsync(accent);
        }
        catch (Exception ex)
        {
            // The pick still applies for this session wherever the calls got through, and is
            // restored on the next load from whichever store took it; a circuit that dropped
            // mid-apply must not surface here as an unhandled error.
            _logger?.LogWarning(ex, "Applying the {Accent} accent failed.", accent);
        }
    }

    /// <summary>
    /// Mirrors the accent into the app-supplied <see cref="IBitAccentColorStore"/>, when one is
    /// registered - written on every apply (independently of the persistence flags, which only
    /// govern the built-in web stores) and removed when the accent reverts to the packaged
    /// primary. Tolerated to fail on its own: the pick still applies for this session and is
    /// restored from whichever store did take it.
    /// </summary>
    private async Task PersistToCustomStoreAsync(string? accent)
    {
        if (_customStore is null) return;

        try
        {
            if (accent is null)
            {
                await _customStore.RemoveAccentAsync();
            }
            else
            {
                await _customStore.SetAccentAsync(accent);
            }
        }
        catch (Exception ex)
        {
            _logger?.LogWarning(ex, "Persisting the accent to the custom store failed.");
        }
    }

    private async Task ApplyForThemeAsync(string accent, string? themeName)
    {
        // "Ends with dark" (ordinal) is the same classification the generated first-paint CSS
        // applies through its [bit-theme$=dark] selectors (see BitAccentColorSsr.BuildSnapshotCss) -
        // diverging from it would paint one scheme pre-hydration and the other after, the exact
        // flash the first-paint strategies exist to prevent.
        var isDark = themeName?.EndsWith("dark", StringComparison.Ordinal) is true;
        // Read per apply rather than once, as the page may have been given another design system since.
        var designSystem = _derivation.Attribute is { } attribute
            ? _derivation.ResolveDesignSystem(await _js.BitAccentColorGetRootAttribute(attribute))
            : null;

        await _themeManager.ApplyCssVariablesAsync(BitAccentColorSsr.DeriveCssVariables(accent, isDark, _derivation.DeriveTokens, designSystem, themeName));
    }

    /// <summary>
    /// Matches a value against the configured accents, returning that accent's own spelling of
    /// itself or <see langword="null"/>. The list half of <see cref="Canonicalize"/>, which every
    /// accent entering this service - restored, seeded or picked - comes through.
    /// </summary>
    private string? Normalize(string? value)
    {
        var token = BitAccentColorSsr.NormalizeToken(value);
        if (token is null) return null;

        foreach (var item in _accents)
        {
            // Token-level comparison so a hand-edited "8764B8" or "#8764b8" still resolves; the
            // item's own casing is returned, keeping ActiveAccent comparable by ordinal equality.
            if (BitAccentColorSsr.NormalizeToken(item.Color) == token) return item.Color;
        }

        return null;
    }

    /// <summary>
    /// <see cref="Normalize"/>, falling back to plain hex validation for a value outside the
    /// configured accents: the canonical <c>#</c>-prefixed lower-case form is returned (the shape
    /// <see cref="BitThemeFactory"/> requires - a bare token would pass validation here only to
    /// throw inside the factory), or <see langword="null"/> for anything that is not hex at all.
    /// </summary>
    private string? Canonicalize(string? value)
    {
        return Normalize(value) ?? BitAccentColorSsr.CanonicalizeHex(value);
    }

    private static bool IsNeutral(string accent)
    {
        return BitAccentColorSsr.NormalizeToken(accent) == BitAccentColorSsr.NormalizeToken(BitAccentColorPresets.Blue);
    }

    // Re-derives the accent overlay for the new scheme, otherwise a light-scheme primary would linger
    // on the dark palette (and vice versa).
    private void OnThemeChanged(object? sender, BitThemeChangedEventArgs e)
    {
        if (IsNeutral(ActiveAccent)) return;

        _ = ReapplyForThemeAsync(e.NewTheme);
    }

    // The event accessor cannot await, so this is fire-and-forget and has to swallow its own
    // failures: the notification is raised from the JS interop callback, where an unobserved fault
    // would surface far from anything that could report it. BitThemeNotifications only guards the
    // synchronous part of a handler.
    private async Task ReapplyForThemeAsync(string? themeName)
    {
        try
        {
            // Deliberately NOT a numbered transition: a reapply changes no accent state, it only
            // re-derives the overlay for the new scheme. Bumping _transitionVersion here would
            // abandon a queued pick or restore - which, unlike this, still has stores to write and
            // an AccentChanged to raise - silently un-persisting it. Reading ActiveAccent under the
            // gate keeps this correct even when a newer pick overtakes the notification.
            await _transitionGate.WaitAsync();
            try
            {
                // Read once, and tested again: a pick of the neutral accent may have landed while this waited.
                // It has nothing to re-derive, and clears the overlay itself.
                var accent = ActiveAccent;
                if (IsNeutral(accent)) return;

                await ApplyForThemeAsync(accent, themeName);
            }
            finally
            {
                _transitionGate.Release();
            }
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Re-applying the {Accent} accent for the new theme failed.", ActiveAccent);
        }
    }

    public void Dispose()
    {
        // Detaching the handler is the whole teardown: it is what would start a transition after
        // this point. A transition already in flight is left to finish on its own - it only reaches
        // a torn-down circuit through the JS interop calls in ApplyCoreAsync, which are caught and
        // logged there.
        _themeNotifications.ThemeChanged -= OnThemeChanged;

        // The SemaphoreSlim is deliberately NOT disposed (same reasoning as BitThemeManager's
        // registration lock): a pick or a scheme-switch reapply can be parked in WaitAsync, or on
        // its way to the Release in a finally, when the circuit goes away - disposing under them
        // turns an orderly teardown into an ObjectDisposedException surfacing from an event handler,
        // where nothing can handle it. It holds an unmanaged handle only if AvailableWaitHandle is
        // used (it is not), so leaving it to the GC costs nothing.

        GC.SuppressFinalize(this);
    }
}
