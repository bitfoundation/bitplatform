namespace Bit.BlazorUI;

/// <summary>
/// What a <see cref="BitAccentColorConfig.DeriveTokens"/> derives the theme tokens for: the accent, the
/// scheme, and the design system of the page it is applied to.
/// </summary>
public sealed class BitAccentColorDerivationContext
{
    /// <summary>The accent, as a lower-case <c>#rrggbb</c> hex.</summary>
    public required string Seed { get; init; }

    /// <summary>
    /// Whether the theme is dark, which is whether its name ends in <c>dark</c> - what the first-paint CSS
    /// is split on.
    /// </summary>
    public bool IsDark { get; init; }

    /// <summary>
    /// The design system the page is drawn in: the value its root element carries in the
    /// <see cref="BitAccentColorConfig.DesignSystemAttribute"/>, when that is one of the
    /// <see cref="BitAccentColorConfig.DesignSystems"/>. Null for every other page.
    /// </summary>
    public string? DesignSystem { get; init; }

    /// <summary>
    /// The name of the active theme (the <c>bit-theme</c> attribute) while the runtime applies the accent.
    /// Null while the first-paint CSS is built, which all the themes of a scheme share: colors that depend on
    /// this name change once the page hydrates.
    /// </summary>
    /// <remarks>
    /// It may decide the values of the tokens, never which of them are returned: the first-paint CSS stays in the page
    /// once it hydrates, so a token returned for a null name and left out for this one keeps its first-paint value
    /// for the whole visit.
    /// </remarks>
    public string? ThemeName { get; init; }
}
