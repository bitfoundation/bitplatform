namespace Bit.BlazorUI;

/// <summary>
/// An accent color offered by the <see cref="BitAccentColorSwitcher"/>.
/// </summary>
public class BitAccentColorItem
{
    /// <summary>
    /// The display name of the accent color, used as the swatch tooltip and accessible label. The
    /// <see cref="BitAccentColorSwitcher.ItemLabel"/> of a switcher translates it.
    /// </summary>
    public string? Name { get; set; }

    /// <summary>
    /// The accessible label of the swatch button. When not set, it is composed from the name with the
    /// <see cref="BitAccentColorSwitcher.ItemAriaLabelFormat"/> of the switcher ("Apply the {0} accent color"). An item
    /// that neither its <see cref="Name"/> nor the <see cref="BitAccentColorSwitcher.ItemLabel"/> names is labelled
    /// "Apply this accent color", which no format translates.
    /// </summary>
    public string? AriaLabel { get; set; }

    /// <summary>
    /// The accent color in <c>#RGB</c> or <c>#RRGGBB</c> hex format, fed to
    /// <see cref="BitThemeFactory"/> (or the app's own <see cref="BitAccentColorConfig.DeriveTokens"/>) as
    /// the seed the whole palette is derived from. The <c>#</c> is optional and the casing is free: the value is canonicalized on every path that consumes it,
    /// so <c>8764B8</c> and <c>#8764b8</c> are the same accent. Anything that is not hex is not an
    /// accent - such an item is skipped rather than painted.
    /// </summary>
    public string Color { get; set; } = default!;
}
