using Microsoft.Extensions.Logging;

namespace Bit.BlazorUI;

/// <summary>
/// Bridges Blazor to the client <c>BitTheme</c> script: preset names on the <c>bit-theme</c> attribute vs inline CSS variables from <see cref="BitTheme"/>.
/// <see cref="SetThemeAsync(string)"/> selects packaged Fluent CSS for <c>:root[bit-theme]</c>.
/// <see cref="ApplyBitThemeAsync"/> sets <c>--bit-*</c> variables on the target element (default <c>document.body</c>), overriding stylesheet defaults for that subtree.
/// Nested <see cref="BitThemeProvider"/> scopes overrides to its root element.
/// Theme swaps (from <see cref="SetThemeAsync(string)"/>, <see cref="ToggleDarkLightAsync"/>, or OS-driven
/// updates) animate via the View Transitions API when the document element carries the
/// <see cref="BitThemeAttributeNames.ThemeViewTransition"/> marker attribute.
/// </summary>
public class BitThemeManager : IAsyncDisposable
{
    private readonly IJSRuntime _js;
    private readonly BitThemeJsNotifierReceiver? _jsNotifierReceiver;
    private readonly ILogger<BitThemeManager>? _logger;
    private readonly SemaphoreSlim _jsNotifierRegistrationLock = new(1, 1);

    private DotNetObjectReference<BitThemeJsNotifierReceiver>? _jsNotifierReference;
    private volatile bool _jsNotifierRegistered;
    private bool _disposed;

    /// <summary>
    /// Creates a manager without a .NET notifier receiver. <see cref="BitThemeNotifications"/> won't fire from JS until a receiver is provided
    /// (resolve <see cref="BitThemeManager"/> from DI to get a fully-wired instance).
    /// </summary>
    public BitThemeManager(IJSRuntime js)
    {
        ArgumentNullException.ThrowIfNull(js);
        _js = js;
    }

    // Internal ctor: BitThemeJsNotifierReceiver is internal, so this signature can't be public.
    // DI wires this via a factory in IBitBlazorUIServiceCollectionExtensions.
    internal BitThemeManager(IJSRuntime js, BitThemeJsNotifierReceiver jsNotifierReceiver, ILoggerFactory? loggerFactory)
    {
        ArgumentNullException.ThrowIfNull(js);
        ArgumentNullException.ThrowIfNull(jsNotifierReceiver);

        _js = js;
        _jsNotifierReceiver = jsNotifierReceiver;
        _logger = loggerFactory?.CreateLogger<BitThemeManager>();
    }

    /// <summary>Returns the active <c>bit-theme</c> name from the document element.</summary>
    /// <exception cref="ObjectDisposedException">The manager has been disposed.</exception>
    public async ValueTask<string?> GetCurrentThemeAsync()
    {
        await EnsureJsNotifierRegisteredAsync().ConfigureAwait(false);
        return await _js.BitThemeGetCurrentTheme();
    }

    /// <summary>
    /// Sets the <c>bit-theme</c> attribute (use values from <see cref="BitThemePresets"/> or custom names matching your CSS).
    /// The name is normalized to the canonical form (trimmed and lower-cased invariantly) before it
    /// is written, so it matches the lowercase <c>:root[bit-theme=…]</c> selectors in the packaged
    /// CSS and stays consistent with <see cref="BitThemeName"/>. A blank name is a no-op, and so is one the
    /// page does not offer when it lists the themes it ships (<see cref="BitThemeAttributeNames.ThemeAvailable"/>).
    /// Returns <see langword="null"/> when JS interop is unavailable (e.g. prerendering / disconnected circuit).
    /// </summary>
    /// <remarks>
    /// This string overload only trims and lower-cases the value; unlike <see cref="BitThemeName.Custom(string)"/>
    /// it intentionally does NOT enforce the strict <c>[a-z0-9-]</c> / ≤64-char token rule, so arbitrary
    /// theme names that match your own CSS selectors are accepted. This is safe because the value is
    /// applied via the client script's <c>setAttribute</c> (an attribute-value sink, not HTML), so it
    /// cannot inject markup. If you also persist theme names for server-side first paint via
    /// <see cref="BitThemeSsr.BuildRootThemeAttributes(string?, string?)"/>, prefer names that satisfy the
    /// stricter token rule (or use <see cref="BitThemeName.Custom(string)"/>): the SSR path rejects
    /// non-conforming tokens and would treat such a persisted preference as "missing".
    /// </remarks>
    /// <exception cref="ObjectDisposedException">The manager has been disposed.</exception>
    public async ValueTask<string?> SetThemeAsync(string themeName)
    {
        await EnsureJsNotifierRegisteredAsync().ConfigureAwait(false);
        return await _js.BitThemeSetTheme(NormalizeThemeName(themeName));
    }

    /// <summary>
    /// Sets the <c>bit-theme</c> attribute from a strongly-typed <see cref="BitThemeName"/>
    /// (already normalized). Equivalent to passing <see cref="BitThemeName.Value"/> to
    /// <see cref="SetThemeAsync(string)"/>.
    /// </summary>
    public ValueTask<string?> SetThemeAsync(BitThemeName themeName)
    {
        return SetThemeAsync(themeName.Value);
    }

    /// <summary>
    /// Normalizes a theme name to the canonical form written onto the <c>bit-theme</c> attribute:
    /// trimmed and lower-cased with the invariant culture, matching <see cref="BitThemeName"/> and
    /// the lowercase CSS selectors. Blank input becomes <see cref="string.Empty"/>, which the client
    /// script treats as a no-op (the current theme is kept).
    /// </summary>
    private static string NormalizeThemeName(string? themeName)
    {
        return string.IsNullOrWhiteSpace(themeName)
            ? string.Empty
            : themeName.Trim().ToLowerInvariant();
    }

    /// <summary>
    /// Toggles between configured light and dark theme names.
    /// Returns <see langword="null"/> when JS interop is unavailable (e.g. prerendering / disconnected circuit).
    /// </summary>
    /// <exception cref="ObjectDisposedException">The manager has been disposed.</exception>
    public async ValueTask<string?> ToggleDarkLightAsync()
    {
        await EnsureJsNotifierRegisteredAsync().ConfigureAwait(false);
        return await _js.BitThemeToggleThemeDarkLight();
    }

    /// <summary>
    /// Changes which themes "light" and "dark" mean - what <see cref="ToggleDarkLightAsync"/> flips
    /// between and what following the OS resolves to - for an app that lets its users pick a design
    /// system (Fluent 2, Material, Cupertino, ...) at runtime. The user's own choice is kept: while
    /// following the OS, the new pair's theme for the OS scheme is applied and <c>system</c> stays the
    /// stored preference; otherwise the applied theme moves to its counterpart in the new pair, and so
    /// does a stored one. Both names are normalized like <see cref="SetThemeAsync(string)"/>; a blank
    /// one, or one the page does not offer (<see cref="BitThemeAttributeNames.ThemeAvailable"/>), makes the
    /// call a no-op.
    /// Returns the applied theme, or <see langword="null"/> when JS interop is unavailable (e.g.
    /// prerendering / disconnected circuit).
    /// </summary>
    /// <remarks>
    /// The pair is written to <see cref="BitThemeAttributeNames.ThemeLight"/> /
    /// <see cref="BitThemeAttributeNames.ThemeDark"/> and, with persistence on, stored under
    /// <see cref="BitThemeAttributeNames.ThemePairStorageKey"/> (and mirrored into the
    /// <see cref="BitThemeCookie.PairCookieName"/> cookie with cookie persistence), so the next visit
    /// restores it ahead of the pair the page declares. Switching back to the declared pair removes it
    /// (leaving only the <c>light</c> / <c>dark</c> marker of a pinned preference), so a later change of
    /// the page's own pair reaches the visitor again.
    /// </remarks>
    /// <exception cref="ObjectDisposedException">The manager has been disposed.</exception>
    public async ValueTask<string?> SetThemePairAsync(string lightTheme, string darkTheme)
    {
        await EnsureJsNotifierRegisteredAsync().ConfigureAwait(false);
        return await _js.BitThemeSetPair(NormalizeThemeName(lightTheme), NormalizeThemeName(darkTheme));
    }

    /// <summary>
    /// <see cref="SetThemePairAsync(string, string)"/> from strongly-typed
    /// <see cref="BitThemeName"/>s (already normalized).
    /// </summary>
    public ValueTask<string?> SetThemePairAsync(BitThemeName lightTheme, BitThemeName darkTheme)
    {
        return SetThemePairAsync(lightTheme.Value, darkTheme.Value);
    }

    /// <summary>
    /// The applied theme, the active light / dark pair and the pair the page declares, read in one round
    /// trip - what <c>BitThemeSwitcher</c> decides from which pair a design system stands for. Returns
    /// <see langword="null"/> when JS interop is unavailable (e.g. prerendering / disconnected circuit).
    /// </summary>
    /// <exception cref="ObjectDisposedException">The manager has been disposed.</exception>
    internal async ValueTask<BitThemeState?> GetThemeStateAsync()
    {
        await EnsureJsNotifierRegisteredAsync().ConfigureAwait(false);
        var state = await _js.BitThemeGetState();

        return state is { Length: 5 } && state[1].HasValue() && state[2].HasValue() && state[3].HasValue() && state[4].HasValue()
            ? new(state[0], state[1]!, state[2]!, state[3]!, state[4]!)
            : null;
    }

    /// <summary>
    /// Flips the scheme within the given pair, making it the active pair first when it is not (stored as
    /// <see cref="SetThemePairAsync(string, string)"/> stores it) - one theme swap and one change
    /// notification either way. Both names are normalized like <see cref="SetThemeAsync(string)"/>; a blank
    /// one, or one the page does not offer, makes the call a no-op. Returns the applied theme, or <see langword="null"/> when JS interop is
    /// unavailable.
    /// </summary>
    /// <exception cref="ObjectDisposedException">The manager has been disposed.</exception>
    internal async ValueTask<string?> ToggleDarkLightWithinAsync(string lightTheme, string darkTheme)
    {
        await EnsureJsNotifierRegisteredAsync().ConfigureAwait(false);
        return await _js.BitThemeToggleDarkLightWithin(NormalizeThemeName(lightTheme), NormalizeThemeName(darkTheme));
    }

    /// <summary>Applies <paramref name="bitTheme"/> as CSS custom properties on <paramref name="element"/> (default: body), overriding stylesheet tokens for that subtree.</summary>
    /// <remarks>
    /// Semantic aliases (<c>--bit-sem-*</c>) whose target the theme overrides are re-declared on the target
    /// element as well, so app CSS reading the alias tier tracks the override (an alias's <c>var()</c>
    /// reference is substituted where the alias is defined, so the <c>:root</c>-level default would
    /// otherwise keep the document's value). The family aliases the components read (the per-family radii
    /// and elevations, the tooltip colors, the per-role foregrounds and tints) need the same, as the active
    /// theme builds them, so the element is marked with <see cref="BitThemeAttributeNames.ThemeOverlay"/>,
    /// naming the groups the theme re-values, and every theme stylesheet re-declares its own aliases for
    /// them there. So is the global focus ring (<c>--bit-shd-focus-ring</c>), a composite of the page background,
    /// the primary focus color and the ring's width and offset, whenever the theme re-values one of them.
    /// Explicitly-set alias values always win over all of these. A re-valued density scale or spacing
    /// unit needs no such help: the insets and sizes derived from them are computed where a component uses them.
    /// </remarks>
    /// <exception cref="ObjectDisposedException">The manager has been disposed.</exception>
    public async ValueTask ApplyBitThemeAsync(BitTheme? bitTheme, ElementReference? element = null)
    {
        await ApplyCssVariablesAsync(BitThemeMapper.MapToCssVariables(bitTheme ?? new BitTheme()), element);
    }

    /// <summary>
    /// The half of <see cref="ApplyBitThemeAsync"/> past the mapping, for a caller that has the custom properties
    /// themselves rather than a <see cref="BitTheme"/> to map them from. <paramref name="cssVariables"/> is augmented in
    /// place with the re-declared aliases, so it has to be the caller's own copy, with its values already screened.
    /// </summary>
    /// <exception cref="ObjectDisposedException">The manager has been disposed.</exception>
    internal async ValueTask ApplyCssVariablesAsync(Dictionary<string, string> cssVariables, ElementReference? element = null)
    {
        await EnsureJsNotifierRegisteredAsync().ConfigureAwait(false);

        BitThemeMapper.AugmentWithFocusRingReSubstitution(cssVariables);
        BitThemeMapper.AugmentWithSemanticAliasReSubstitution(cssVariables);

        // The client script marks the element with the family alias groups these re-value itself
        // (BitThemeMapper.GetFamilyAliasOverlay's twin in BitTheme.ts), so a theme applied from JS is too.
        await _js.BitThemeApplyBitTheme(cssVariables, element);
    }

    /// <summary>
    /// Removes custom properties previously applied by <see cref="ApplyBitThemeAsync"/> on <paramref name="element"/> (default: document body),
    /// and the <see cref="BitThemeAttributeNames.ThemeOverlay"/> marker it wrote with them. A property the element carried
    /// inline before gets that value back, and one something else has written over since keeps its value.
    /// Prefer scoping token overrides under <see cref="BitThemeProvider"/> when possible.
    /// </summary>
    /// <exception cref="ObjectDisposedException">The manager has been disposed.</exception>
    public async ValueTask ClearBitThemeOverridesAsync(ElementReference? element = null)
    {
        await EnsureJsNotifierRegisteredAsync().ConfigureAwait(false);
        await _js.BitThemeClearAppliedBitTheme(element);
    }

    /// <summary>
    /// Returns true when the OS / browser reports a dark <c>prefers-color-scheme</c>. Returns
    /// <see langword="false"/> when JS interop is unavailable (e.g. prerendering / disconnected circuit).
    /// </summary>
    /// <exception cref="ObjectDisposedException">The manager has been disposed.</exception>
    public async ValueTask<bool> IsSystemInDarkModeAsync()
    {
        await EnsureJsNotifierRegisteredAsync().ConfigureAwait(false);
        return await _js.BitThemeIsSystemDark();
    }

    /// <summary>
    /// Returns the persisted theme <em>preference</em> (the abstract stored key such as
    /// <c>system</c>, <c>dark</c>, or <c>fluent-light</c>) read by the client script from
    /// <c>localStorage</c> (or the preference cookie when cookie persistence is enabled). This can
    /// legitimately differ from <see cref="GetCurrentThemeAsync"/>: while following the OS, the
    /// stored preference stays <c>system</c> even though the applied <c>bit-theme</c> attribute
    /// resolves to a concrete light/dark name. Returns <see langword="null"/> when persistence is
    /// off, nothing has been stored yet, or JS interop is unavailable (e.g. prerendering /
    /// disconnected circuit).
    /// </summary>
    /// <exception cref="ObjectDisposedException">The manager has been disposed.</exception>
    public async ValueTask<string?> GetCurrentPersistedThemeAsync()
    {
        await EnsureJsNotifierRegisteredAsync().ConfigureAwait(false);
        return await _js.BitThemeGetCurrentPersistedTheme();
    }

    /// <summary>
    /// Eagerly wires up the JS-to-.NET notifier so <see cref="BitThemeNotifications.ThemeChanged"/>
    /// can fire from the client script.
    /// </summary>
    /// <remarks>
    /// Every other public method on <see cref="BitThemeManager"/> already calls the same
    /// registration step internally, and subscribing to <see cref="BitThemeNotifications.ThemeChanged"/>
    /// on a DI-resolved instance triggers it automatically as well - so this method is only needed
    /// for explicit control (e.g. registering eagerly at startup before any subscription exists).
    /// Safe to call multiple times - registration is idempotent and serialized by an
    /// internal semaphore.
    /// </remarks>
    /// <exception cref="ObjectDisposedException">The manager has been disposed.</exception>
    public async ValueTask EnsureThemeNotificationsRegisteredAsync()
    {
        await EnsureJsNotifierRegisteredAsync().ConfigureAwait(false);
    }

    private async ValueTask EnsureJsNotifierRegisteredAsync()
    {
        // Fail fast so public operations (which all funnel through here) do not proceed into JS
        // interop after the manager has been disposed - checked before the receiver guard so
        // receiver-less managers throw after DisposeAsync() too, instead of silently continuing.
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_jsNotifierRegistered) return;
        if (_jsNotifierReceiver is null) return; // no-op when constructed without a receiver
        if (_js.IsRuntimeInvalid()) return; // e.g. prerendering / disconnected circuit; retry on next call.

        // Serialize concurrent callers (e.g. Task.WhenAll over multiple manager methods) so only one
        // BitThemeRegisterDotNetNotifier invocation is in flight; subsequent callers wait on the semaphore
        // and then short-circuit on the _jsNotifierRegistered fast-path.
        await _jsNotifierRegistrationLock.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_jsNotifierRegistered) return;
            ObjectDisposedException.ThrowIf(_disposed, this); // disposal raced ahead while we were waiting on the semaphore.
            if (_js.IsRuntimeInvalid()) return;

            _jsNotifierReference ??= DotNetObjectReference.Create(_jsNotifierReceiver!);

            try
            {
                await _js.BitThemeRegisterDotNetNotifier(_jsNotifierReference).ConfigureAwait(false);
            }
            catch (JSDisconnectedException)
            {
                // The circuit dropped after the IsRuntimeInvalid check above. Swallow it so the public
                // methods keep their null-on-disconnect behavior, and leave the flag false to retry later.
                return;
            }
            catch (OperationCanceledException)
            {
                // Teardown raced the interop call (covers TaskCanceledException, e.g. the JS interop
                // timeout). Same contract as above: swallow, and leave the flag false to retry later.
                return;
            }

            // InvokeVoid silently no-ops when the runtime is invalid; if it became invalid between the
            // initial check and the awaited call, leave the flag false so a later call can retry.
            if (_js.IsRuntimeInvalid()) return;

            _jsNotifierRegistered = true;
        }
        finally
        {
            _jsNotifierRegistrationLock.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        // Acquire the registration lock so any in-flight EnsureJsNotifierRegisteredAsync completes
        // before we tear down state; new callers will short-circuit on _disposed.
        // We intentionally do NOT Dispose the SemaphoreSlim here: a caller that already passed the
        // early _disposed check (or was queued on WaitAsync) could otherwise observe ObjectDisposedException
        // on its WaitAsync/Release. SemaphoreSlim only holds an unmanaged handle if AvailableWaitHandle
        // is used (it isn't here), so leaving it for the GC is safe.
        await _jsNotifierRegistrationLock.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_disposed) return;
            _disposed = true;

            if (_jsNotifierReference is null) return;

            try
            {
                await _js.BitThemeUnregisterDotNetNotifier().ConfigureAwait(false);
            }
            catch (JSDisconnectedException) { } // circuit gone - nothing to unregister
            catch (OperationCanceledException) { } // teardown raced the interop call (covers TaskCanceledException)
            catch (JSException ex)
            {
                // Missing JS module (e.g. after a page refresh or navigation) - safe to ignore at
                // teardown. Route through ILogger when a factory was provided so hosts get their
                // configured pipeline (Console.WriteLine bypasses logging filters and shows up
                // raw in production terminals).
                _logger?.LogDebug(ex, "BitBlazorUI.Theme.unregisterDotNetNotifier failed during dispose; ignoring.");
            }
            finally
            {
                // Always release the .NET reference and reset state, even if the JS call threw an
                // exception type we don't catch above, so we never leak the DotNetObjectReference or
                // leave _jsNotifierRegistered in an inconsistent state.
                _jsNotifierReference.Dispose();
                _jsNotifierReference = null;
                _jsNotifierRegistered = false;
            }
        }
        finally
        {
            _jsNotifierRegistrationLock.Release();
        }
    }
}
