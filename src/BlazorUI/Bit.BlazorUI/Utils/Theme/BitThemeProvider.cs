namespace Bit.BlazorUI;

public class BitThemeProvider : ComponentBase
{
    /// <summary>
    /// Catch-all for HTML attributes splatted onto the wrapping element (e.g. <c>class</c>, <c>id</c>,
    /// <c>data-*</c>, ARIA roles). Only emitted when this provider renders a wrapping element - that
    /// is, when a local <see cref="Theme"/> is applied (its CSS variables need a host element), or
    /// when a cascading <see cref="ParentTheme"/> is re-exposed under a custom <see cref="ThemeName"/>.
    /// When there is nothing to apply at this layer (no local <see cref="Theme"/> and no
    /// <see cref="ThemeName"/>) the provider renders just <see cref="ChildContent"/> and these
    /// attributes are ignored.
    /// </summary>
    [Parameter(CaptureUnmatchedValues = true)]
    public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    /// <summary>
    /// The content of the ThemeProvider.
    /// </summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>
    /// Opts this provider into treating <see cref="Theme"/> and <see cref="ParentTheme"/> as
    /// immutable ("frozen"). When <see langword="true"/>, the provider skips the relatively
    /// expensive per-render rebuild (the <see cref="BitThemeMapper"/> merge that allocates a fresh
    /// all-token <see cref="BitTheme"/> plus the ~300-entry CSS-variable string build) whenever both
    /// references are unchanged since the last render - it just keeps the previously cached result.
    /// </summary>
    /// <remarks>
    /// This is a performance opt-in for the common case where callers hand the provider a stable
    /// <see cref="BitTheme"/> instance and never mutate it in place. The trade-off is that in-place
    /// mutation of a frozen theme is NOT detected (the references don't change, so nothing is
    /// rebuilt or re-cascaded); assign a new <see cref="BitTheme"/> instance to apply changes.
    /// Leave this <see langword="false"/> (the default) to keep the mutation-in-place behavior where
    /// every parameters update rebuilds from the current token values.
    /// </remarks>
    [Parameter] public bool Frozen { get; set; }

    /// <summary>
    /// The element used for the root node. Ignored whenever no wrapping element is rendered - that is,
    /// when there is nothing to apply at this layer: both <see cref="Theme"/> and
    /// <see cref="ParentTheme"/> are <see langword="null"/>, or <see cref="Theme"/> is
    /// <see langword="null"/> and an unnamed <see cref="ParentTheme"/> is passed through directly
    /// (no <see cref="ThemeName"/> to re-expose it under).
    /// </summary>
    /// <remarks>
    /// When a wrapping element is rendered it defaults to <c>display:contents</c> so it produces no
    /// layout box and stays transparent to the surrounding flex/grid layout, while still letting the
    /// applied CSS custom properties inherit to descendants. Supply <c>style="display:…"</c> via the
    /// splatted attributes to opt back into a real box (e.g. when you also set box-model styles on it).
    /// </remarks>
    [Parameter] public string? RootElement { get; set; }

    /// <summary>
    /// The BitTheme instance used to customize the theme.
    /// </summary>
    [Parameter] public BitTheme? Theme { get; set; }

    /// <summary>
    /// Optional name for <see cref="CascadingValue{T}"/>; when set, consumers use <c>[CascadingParameter(Name = …)]</c>.
    /// The cascaded <see cref="BitTheme"/> is the merge of <see cref="Theme"/> with <see cref="ParentTheme"/> (same as inline CSS variables on this provider's root).
    /// </summary>
    [Parameter] public string? ThemeName { get; set; }


    [CascadingParameter] public BitTheme? ParentTheme { get; set; }


    // What a theme with no parent is merged with. Only ever read.
    private static readonly BitTheme NoTheme = new();

    // What this provider applies: the merged theme it cascades, and the inline `style` made from it.
    // Null while there is nothing to apply, which is all a provider with no theme of its own keeps.
    //
    // BitTheme is mutable (every node is a class with public setters), so callers can keep a
    // single Theme/ParentTheme instance and mutate sub-properties between renders. We therefore
    // read the token values of both on every parameters update, and rebuild the merge + CSS string
    // once one of them is not what it was. CSS-string equality is the last structural check: when
    // the rebuilt output matches the cached one we keep the cached merged-theme reference, which
    // keeps CascadingValue<BitTheme?> reference-stable so descendants don't re-render on parent
    // re-renders that didn't actually change tokens. (CascadingValue<T> for reference types uses
    // ReferenceEquals for change detection, and BitThemeMapper.Merge produces a fresh BitTheme on
    // every call.)
    private AppliedTheme? _applied;

    protected override void OnParametersSet()
    {
        if (Theme is null)
        {
            // No local theme. With no ParentTheme either there are no tokens to apply at this layer;
            // with one, the ancestor provider owns its CSS vars and its unnamed cascade already reaches
            // our descendants. Both render ChildContent directly, avoiding a redundant wrapper element
            // and a duplicate CascadingValue. Only a custom ThemeName needs the parent's value
            // re-exposed, under that name, and still with no CSS variables at this layer.
            if (ParentTheme is null || ThemeName is null)
            {
                _applied = null;
                return;
            }

            if (_applied is not { HasCssVarStyle: false })
            {
                _applied = new(ParentTheme) { CascadedContent = _applied?.CascadedContent };
            }

            _applied.MergedTheme = ParentTheme;
            return;
        }

        // The cached result, unless it is a re-exposed ParentTheme of the branch above, which has no
        // CSS variables: the Theme that comes after one is built anew.
        var applied = _applied is { HasCssVarStyle: true } ? _applied : null;

        // Frozen fast path: when the caller opts into treating the theme references as immutable,
        // skip the merge + CSS-string rebuild entirely if neither Theme nor ParentTheme changed by
        // reference since the cached result was produced.
        if (Frozen
            && applied is not null
            && ReferenceEquals(Theme, applied.LastTheme)
            && ReferenceEquals(ParentTheme, applied.LastParentTheme))
        {
            return;
        }

        // The token values the result is built from, to find an in-place mutation without the merge
        // and the string. Not known after a Frozen build, which never looks at them.
        var snapshot = Frozen ? null : applied?.Snapshot ?? new();

        if (snapshot?.Update(Theme, ParentTheme) is false && applied?.Snapshot is not null)
        {
            applied.LastTheme = Theme;
            applied.LastParentTheme = ParentTheme;
            return;
        }

        // Always produce a FRESH merged BitTheme (BitThemeMapper.Merge allocates a new instance),
        // even when there is no ParentTheme. This keeps the CascadingValue<BitTheme?> change-detection
        // behavior consistent: previously the no-parent path cascaded the caller's own Theme instance,
        // so an in-place mutation of that instance produced the same reference and CascadingValue
        // (which compares reference types with ReferenceEquals) never notified [CascadingParameter]
        // consumers - whereas the with-parent path always allocated a new reference and did notify.
        // Going through Merge in both cases means a token change yields a new reference (consumers are
        // notified), while the CSS-string equality suppression below preserves the cached reference
        // when nothing actually changed (consumers are not woken up needlessly).
        var mergedTheme = BitThemeMapper.Merge(Theme, ParentTheme ?? NoTheme);

        var (cssVarStyle, familyAliasOverlay) = BuildCssVarStyle(mergedTheme);

        // Suppress propagation when the produced output is identical to the previous render -
        // this preserves the cascaded reference and avoids waking up every descendant consumer
        // when a parent re-renders without touching the theme.
        if (applied is null || applied.CssVarStyle.SequenceEqual(cssVarStyle) is false)
        {
            applied ??= new(mergedTheme) { CascadedContent = _applied?.CascadedContent };
            applied.MergedTheme = mergedTheme;
            applied.FamilyAliasOverlay = familyAliasOverlay;
            applied.SetCssVarStyle(cssVarStyle);
            _applied = applied;
        }

        // Record what this result was built from so a subsequent render can detect that nothing
        // changed - by reference when Frozen, by the token values otherwise - and skip the rebuild above.
        applied.LastTheme = Theme;
        applied.LastParentTheme = ParentTheme;
        applied.Snapshot = snapshot;
    }

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        if (_applied is null)
        {
            // Nothing to apply at this layer (see OnParametersSet): render ChildContent as-is.
            builder.AddContent(0, ChildContent);
            return;
        }

        builder.OpenElement(1, RootElement ?? "div");

        // Collect user attributes into a single dictionary (splatted via AddMultipleAttributes so
        // the render-tree diff reconciles a changing attribute set correctly), pulling out any
        // "style" entry first so we can merge it with our CSS-variable declarations. It is added
        // separately below rather than left in the splat because last-write-wins semantics on
        // RenderTreeBuilder mean a splat followed by AddAttribute("style", ...) would silently drop
        // the user's style.
        string? userStyle = null;
        if (AdditionalAttributes is not null && HasStyle(AdditionalAttributes) is false)
        {
            builder.AddMultipleAttributes(2, AdditionalAttributes);
        }
        else if (AdditionalAttributes is not null)
        {
            var attributes = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in AdditionalAttributes)
            {
                if (string.Equals(kv.Key, "style", StringComparison.OrdinalIgnoreCase))
                {
                    userStyle = kv.Value?.ToString();
                    continue;
                }

                attributes[kv.Key] = kv.Value;
            }

            builder.AddMultipleAttributes(2, attributes);
        }

        // Compose the inline style. The wrapper defaults to `display:contents` so it produces no
        // layout box of its own: the element must exist for CSS custom properties to inherit to
        // descendants (inheritance follows the DOM tree, not the box tree), but it should not
        // perturb the surrounding flex/grid layout or child selectors the way a default `div`
        // block box would. The CSS-variable declarations come next, and the user-supplied style
        // comes last so a caller can override both the layout mode (e.g. `style="display:flex"`)
        // and any individual token on conflict.
        _applied.SetUserStyle(userStyle);

        builder.AddAttribute(3, "style", _applied.Style);

        // The family alias groups the style re-values, for every theme stylesheet to re-declare its own
        // aliases of on this element (see BitThemeMapper.GetFamilyAliasOverlay). Added after the splat, so
        // it is the library's to write; an attribute of that name passed in is replaced while the theme
        // re-values a group, and left as passed when it re-values none.
        if (_applied.FamilyAliasOverlay is not null)
        {
            builder.AddAttribute(4, BitThemeAttributeNames.ThemeOverlay, _applied.FamilyAliasOverlay);
        }

        builder.OpenComponent<CascadingValue<BitTheme?>>(5);
        if (ThemeName is not null)
        {
            builder.AddAttribute(6, "Name", ThemeName);
        }
        builder.AddAttribute(7, "Value", _applied.MergedTheme);
        // IMPORTANT: do NOT close over a mutable outer sequence counter. The lambda runs lazily
        // during the cascade's render pass, so capturing a mutable local would feed Blazor a
        // sequence number that varies per render and defeats its diff. Sequence numbers inside a
        // RenderFragment are local to that fragment, so a constant is what we want.
        builder.AddAttribute(8, "ChildContent", _applied.CascadedContent ??= b => b.AddContent(0, ChildContent));
        builder.CloseComponent();

        builder.CloseElement();
    }

    private static bool HasStyle(IReadOnlyDictionary<string, object> attributes)
    {
        foreach (var name in attributes.Keys)
        {
            if (string.Equals(name, "style", StringComparison.OrdinalIgnoreCase)) return true;
        }

        return false;
    }

    private static (string Style, string? FamilyAliasOverlay) BuildCssVarStyle(BitTheme theme)
    {
        var cssVars = BitThemeMapper.MapToCssVariables(theme);

        // The global focus ring is a composite declared on :root as well, so it is re-declared wherever this theme
        // re-values one of its inputs - before the semantic aliases, one of which falls back to it.
        BitThemeMapper.AugmentWithFocusRingReSubstitution(cssVars);

        // Re-declare the semantic aliases whose target primitives this theme overrides, so app CSS
        // reading the alias tier inside this provider tracks the override (an alias's var() is
        // substituted where the alias is DEFINED, so the :root-level default would otherwise keep
        // the document palette's value). See BitThemeMapper.AugmentWithSemanticAliasReSubstitution.
        BitThemeMapper.AugmentWithSemanticAliasReSubstitution(cssVars);

        // Same reason one tier lower: the per-family radii and elevations and the per-role foregrounds and
        // tints are declared on :root, so the ones built from what this theme re-values have to be declared
        // again here - otherwise components inside the provider keep the document's corners, shadows and
        // role text and tint colors. What they are built from is the active theme's decision, so they are
        // left to its stylesheet: this only names the groups (see BitThemeMapper.GetFamilyAliasOverlay).
        var familyAliasOverlay = BitThemeMapper.GetFamilyAliasOverlay(cssVars);

        return (string.Join(';', cssVars.Select(kv => $"{kv.Key}:{kv.Value}")), familyAliasOverlay);
    }

    /// <summary>What a provider that applies a theme keeps between renders.</summary>
    private sealed class AppliedTheme(BitTheme mergedTheme)
    {
        // With no CSS variables and no style of the user's, the layout-neutral display is the whole style.
        private const string LayoutStyle = "display:contents";

        // How much of Style is the provider's own: all of it up to the user's style. The CSS variables are
        // read back from there, not kept as a string of their own beside the one they are a part of.
        private int _ownStyleLength = LayoutStyle.Length;
        private string? _userStyle;

        public BitTheme MergedTheme { get; set; } = mergedTheme;

        /// <summary>The composed inline style: the display, the CSS variables, and the user's own.</summary>
        public string Style { get; private set; } = LayoutStyle;

        /// <summary>
        /// The bit-theme-overlay value the style re-values (see <see cref="BitThemeMapper.GetFamilyAliasOverlay"/>).
        /// Derived from the same CSS variables as the style, so it changes only when the style does.
        /// </summary>
        public string? FamilyAliasOverlay { get; set; }

        // The Theme/ParentTheme references this was built from. Only consulted when Frozen is true.
        public BitTheme? LastTheme { get; set; }
        public BitTheme? LastParentTheme { get; set; }

        public BitThemeSnapshot? Snapshot { get; set; }

        public RenderFragment? CascadedContent { get; set; }

        /// <summary>Whether there is a local theme behind the style, even one with no token set.</summary>
        public bool HasCssVarStyle => _ownStyleLength > LayoutStyle.Length;

        public ReadOnlySpan<char> CssVarStyle => HasCssVarStyle ? Style.AsSpan(LayoutStyle.Length + 1, _ownStyleLength - LayoutStyle.Length - 1) : default;

        public void SetCssVarStyle(string cssVarStyle)
        {
            Style = _userStyle is null
                ? $"{LayoutStyle};{cssVarStyle}"
                : $"{LayoutStyle};{cssVarStyle};{_userStyle}";
            _ownStyleLength = LayoutStyle.Length + 1 + cssVarStyle.Length;
        }

        public void SetUserStyle(string? userStyle)
        {
            if (string.Equals(_userStyle, userStyle, StringComparison.Ordinal)) return;

            var ownStyle = Style.AsSpan(0, _ownStyleLength);
            Style = userStyle is null ? ownStyle.ToString() : string.Concat(ownStyle, ";", userStyle);
            _userStyle = userStyle;
        }
    }
}
