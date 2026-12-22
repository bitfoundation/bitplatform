using System.Globalization;

namespace Bit.BlazorUI;

/// <summary>Helpers for formatting numbers in an invariant, SVG-friendly way.</summary>
public static class BitChartSvg
{
    public static string N(double v)
    {
        if (double.IsNaN(v) || double.IsInfinity(v) || v == 0) return "0";
        if (v == 1) return "1";
        return Math.Round(v, 3).ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// The number as <see cref="N"/> writes it, for an interpolated string: written into it in place, where N makes a
    /// string of each of the thousands of coordinates of a long line's path.
    /// </summary>
    internal static Number V(double v) => new(v);

    internal readonly struct Number(double value) : ISpanFormattable
    {
        public override string ToString() => N(value);

        public string ToString(string? format, IFormatProvider? formatProvider) => N(value);

        public bool TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format, IFormatProvider? provider)
            => (double.IsFinite(value) ? Math.Round(value, 3) : 0).TryFormat(destination, out charsWritten, default, CultureInfo.InvariantCulture);
    }

    public static string Dash(IEnumerable<double>? dash) =>
        dash is null ? "" : string.Join(",", dash.Select(N));
}
