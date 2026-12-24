using System.Collections.Concurrent;
using System.Globalization;

namespace Bit.BlazorUI;

/// <summary>
/// The CSS classes a component derives from the parameters every component shares. The mapping from a value
/// to a suffix is the same everywhere; only the prefix of the component differs, so it is passed in rather
/// than the whole table being written out again in each of them.
/// </summary>
internal static class BitCssClasses
{
    // The classes of every prefix asked for, by the value of the enum. A prefix is a literal of a component, so there are
    // only as many as there are components.
    private static readonly ConcurrentDictionary<string, string?[]> _colorClasses = new(StringComparer.Ordinal);
    private static readonly ConcurrentDictionary<string, string?[]> _sizeClasses = new(StringComparer.Ordinal);

    /// <summary>
    /// The color class of a component, e.g. <c>bit-tpc-pri</c> for the primary color of a TimePicker. A color that
    /// is not set has no class of its own, the same as a size: a class that always carried the primary color would
    /// be indistinguishable from one that was asked for, and the stylesheet needs to tell the two apart so that the
    /// component's public variables restyle the default and never an explicit choice.
    /// </summary>
    /// <param name="color">The color.</param>
    /// <param name="prefix">The class prefix of the component, e.g. <c>bit-tpc</c>.</param>
    public static string Color(BitColor? color, string prefix)
    {
        var suffix = color switch
        {
            BitColor.Primary => "pri",
            BitColor.Secondary => "sec",
            BitColor.Tertiary => "ter",
            BitColor.Info => "inf",
            BitColor.Success => "suc",
            BitColor.Warning => "wrn",
            BitColor.SevereWarning => "swr",
            BitColor.Error => "err",
            BitColor.PrimaryBackground => "pbg",
            BitColor.SecondaryBackground => "sbg",
            BitColor.TertiaryBackground => "tbg",
            BitColor.PrimaryForeground => "pfg",
            BitColor.SecondaryForeground => "sfg",
            BitColor.TertiaryForeground => "tfg",
            BitColor.PrimaryBorder => "pbr",
            BitColor.SecondaryBorder => "sbr",
            BitColor.TertiaryBorder => "tbr",
            _ => null
        };

        if (suffix is null) return string.Empty;

        return _colorClasses.GetOrAdd(prefix, static _ => new string?[(int)BitColor.TertiaryBorder + 1])[(int)color!.Value] ??= $"{prefix}-{suffix}";
    }

    /// <summary>
    /// The size class of a component, e.g. <c>bit-tpc-sm</c> for a small TimePicker. A size that is not set
    /// has no class of its own: the component is left at whatever its stylesheet makes the default.
    /// </summary>
    /// <param name="size">The size.</param>
    /// <param name="prefix">The class prefix of the component, e.g. <c>bit-tpc</c>.</param>
    public static string Size(BitSize? size, string prefix)
    {
        var suffix = size switch
        {
            BitSize.Small => "sm",
            BitSize.Medium => "md",
            BitSize.Large => "lg",
            _ => null
        };

        if (suffix is null) return string.Empty;

        return _sizeClasses.GetOrAdd(prefix, static _ => new string?[(int)BitSize.Large + 1])[(int)size!.Value] ??= $"{prefix}-{suffix}";
    }

    /// <summary>
    /// Whether a component lays itself out right to left: the direction it was given, and without one the
    /// direction its culture reads in - a culture that writes right to left implies the direction as well.
    /// </summary>
    public static bool IsRtl(BitDir? dir, CultureInfo culture)
    {
        if (dir is not null) return dir == BitDir.Rtl;

        return culture.TextInfo.IsRightToLeft;
    }

    /// <summary>
    /// The direction a component knows it lays itself out in: the one it was given, or without one right to left
    /// when its culture writes right to left - and null when neither says (no direction and a left-to-right culture,
    /// which inherits the page's, or <see cref="BitDir.Auto"/>, which the content decides), so that it is read off
    /// the element rather than taken for left to right (see <see cref="BitComponentBase.ExplicitRtl"/>).
    /// </summary>
    internal static bool? ExplicitRtl(BitDir? dir, CultureInfo culture) => dir switch
    {
        BitDir.Rtl => true,
        BitDir.Ltr => false,
        null when culture.TextInfo.IsRightToLeft => true,
        _ => null
    };

    /// <summary>
    /// The <c>bit-rtl</c> class a component needs only when its culture is what makes it right to left. A
    /// direction it was given explicitly is rendered as the <c>dir</c> attribute of the element instead, so
    /// adding the class for that case as well would say the same thing twice.
    /// </summary>
    public static string CultureRtl(BitDir? dir, CultureInfo culture)
    {
        return (dir is null && culture.TextInfo.IsRightToLeft) ? "bit-rtl" : string.Empty;
    }
}
