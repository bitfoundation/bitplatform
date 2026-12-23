using System.Globalization;
using System.Text;

namespace Bit.Bsync;

/// <summary>
/// The encoding of index values into strings whose ordinal order (UTF-16 code units, as <see cref="string.CompareOrdinal(string, string)"/>
/// and IndexedDB compare) is the values' order. A one-character type tag comes first, so <see langword="null"/> sorts
/// before every value and different types never interleave (an index has one value type, so values of two types are never
/// compared). Numbers and instants become fixed-width hexadecimal; decimals keep every digit; strings follow their tag
/// unchanged (ordinal, not culture-aware, order) except that unpaired surrogates become U+FFFD, the way every store's
/// text encoding would see them. An enum is encoded as its underlying integer.
/// </summary>
/// <remarks>
/// Stored keys depend on this encoding: it is versioned in <see cref="BsyncLocalStoreIndexing.Signature{TDocument}"/>, so
/// stores rebuild their keys once when it changes.
/// </remarks>
public static class BsyncIndexKey
{
    // The version of the encoding, part of the index signature. 2: decimals are exact (they were doubles), enums over a
    // 64-bit unsigned integer are encoded like ulong (they overflowed above long.MaxValue), unpaired surrogates are U+FFFD.
    internal const int Version = 2;

    private static readonly HashSet<Type> Supported =
    [
        typeof(string), typeof(bool), typeof(char), typeof(sbyte), typeof(byte), typeof(short), typeof(ushort), typeof(int),
        typeof(uint), typeof(long), typeof(ulong), typeof(float), typeof(double), typeof(decimal), typeof(DateTimeOffset),
        typeof(DateTime), typeof(DateOnly), typeof(TimeOnly), typeof(TimeSpan), typeof(Guid),
    ];

    /// <summary>Encodes a value (see the type remarks of <see cref="BsyncIndex{TDocument}.Create"/> for the types).</summary>
    public static string Encode<TValue>(TValue value) => value switch
    {
        null => "0",
        bool b => b ? "11" : "10",
        string s => "s" + Canonical(s),
        char c => "s" + (char.IsSurrogate(c) ? '\uFFFD' : c),
        sbyte or short or int or long => Signed("2", Convert.ToInt64(value, CultureInfo.InvariantCulture)),
        byte or ushort or uint => Signed("2", Convert.ToInt64(value, CultureInfo.InvariantCulture)),
        ulong u => Unsigned(u),
        float f => Real((double)f),
        double d => Real(d),
        decimal m => Exact(m),
        DateTimeOffset o => "5" + o.UtcTicks.ToString("x16", CultureInfo.InvariantCulture),
        DateTime t => "5" + (t.Kind == DateTimeKind.Local ? t.ToUniversalTime() : t).Ticks.ToString("x16", CultureInfo.InvariantCulture),
        DateOnly d => "6" + d.DayNumber.ToString("x8", CultureInfo.InvariantCulture),
        TimeOnly t => "7" + t.Ticks.ToString("x16", CultureInfo.InvariantCulture),
        TimeSpan t => Signed("8", t.Ticks),
        Guid g => "9" + g.ToString("N"),
        Enum e when Enum.GetUnderlyingType(e.GetType()) == typeof(ulong) => Unsigned(Convert.ToUInt64(e, CultureInfo.InvariantCulture)),
        Enum e => Signed("2", Convert.ToInt64(e, CultureInfo.InvariantCulture)),
        _ => throw new NotSupportedException($"Values of type {value.GetType()} cannot be indexed."),
    };

    internal static void EnsureSupported(Type type)
    {
        var underlying = Nullable.GetUnderlyingType(type) ?? type;
        if (!Supported.Contains(underlying) && !underlying.IsEnum)
        {
            throw new NotSupportedException($"Values of type {type} cannot be indexed.");
        }
    }

    // Flipping the sign bit makes two's-complement order unsigned order.
    private static string Signed(string tag, long value) => tag + ((ulong)value ^ 0x8000_0000_0000_0000UL).ToString("x16", CultureInfo.InvariantCulture);

    private static string Unsigned(ulong value) => "3" + value.ToString("x16", CultureInfo.InvariantCulture);

    // IEEE 754 order: negative numbers have all bits inverted, positive ones the sign bit set. NaN sorts last; -0 is 0.
    private static string Real(double value)
    {
        if (double.IsNaN(value))
        {
            return "4ffffffffffffffff~";
        }

        var bits = BitConverter.DoubleToUInt64Bits(value == 0 ? 0d : value);
        var ordered = (bits & 0x8000_0000_0000_0000UL) != 0 ? ~bits : bits | 0x8000_0000_0000_0000UL;
        return "4" + ordered.ToString("x16", CultureInfo.InvariantCulture);
    }

    // Every digit of a decimal, in order (a double keeps about 16 of its up to 29 significant digits), under its own tag
    // "m". Equal values are one key (1.0 is 1.00). Sign class "0" negative, "1" zero, "2" positive; then the decimal exponent of the first significant
    // digit plus 28 in two digits, then the significant digits without trailing zeros. Negatives complement the exponent
    // and every digit and end with ':' (above '9'), so a longer negative (-1.23) sorts before its prefix (-1.2).
    private static string Exact(decimal value)
    {
        if (value == 0)
        {
            return "m1";
        }

        var digits = Math.Abs(value).ToString(CultureInfo.InvariantCulture);
        var point = digits.IndexOf('.', StringComparison.Ordinal);
        var integerDigits = point < 0 ? digits.Length : point;
        digits = digits.Replace(".", string.Empty, StringComparison.Ordinal);
        var first = 0;
        while (digits[first] == '0')
        {
            first++;
        }

        // The exponent of the first significant digit: from -28 (0.000...1) to 28 (7.9e28).
        var exponent = integerDigits - 1 - first + 28;
        var significant = digits.AsSpan(first).TrimEnd('0');
        var key = new StringBuilder(significant.Length + 5).Append('m');
        if (value > 0)
        {
            key.Append('2').Append(exponent.ToString("d2", CultureInfo.InvariantCulture)).Append(significant);
        }
        else
        {
            key.Append('0').Append((56 - exponent).ToString("d2", CultureInfo.InvariantCulture));
            foreach (var digit in significant)
            {
                key.Append((char)('9' - digit + '0'));
            }

            key.Append(':');
        }

        return key.ToString();
    }

    // Unpaired surrogates become U+FFFD: stores that keep keys as UTF-16 or UTF-8 bytes either refuse them or replace them,
    // so every store and the in-memory evaluation must see the same key.
    private static string Canonical(string value)
    {
        var span = value.AsSpan();
        var at = span.IndexOfAnyInRange('\uD800', '\uDFFF');
        if (at < 0)
        {
            return value;
        }

        var text = new StringBuilder(value.Length).Append(span[..at]);
        for (var i = at; i < span.Length; i++)
        {
            var c = span[i];
            if (char.IsHighSurrogate(c) && i + 1 < span.Length && char.IsLowSurrogate(span[i + 1]))
            {
                text.Append(c).Append(span[++i]);
            }
            else
            {
                text.Append(char.IsSurrogate(c) ? '\uFFFD' : c);
            }
        }

        return text.ToString();
    }
}
