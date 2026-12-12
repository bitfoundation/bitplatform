using System.Globalization;

namespace Bit.Bsync;

/// <summary>
/// The encoding of index values into strings whose ordinal order (UTF-16 code units, as <see cref="string.CompareOrdinal(string, string)"/>
/// and IndexedDB compare) is the values' order. A one-character type tag comes first, so <see langword="null"/> sorts
/// before every value and different types never interleave. Numbers and instants become fixed-width hexadecimal; strings
/// follow their tag unchanged (ordinal, not culture-aware, order).
/// </summary>
public static class BsyncIndexKey
{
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
        string s => "s" + s,
        char c => "s" + c,
        sbyte or short or int or long => Signed("2", Convert.ToInt64(value, CultureInfo.InvariantCulture)),
        byte or ushort or uint => Signed("2", Convert.ToInt64(value, CultureInfo.InvariantCulture)),
        ulong u => "3" + u.ToString("x16", CultureInfo.InvariantCulture),
        float f => Real((double)f),
        double d => Real(d),
        decimal m => Real((double)m),
        DateTimeOffset o => "5" + o.UtcTicks.ToString("x16", CultureInfo.InvariantCulture),
        DateTime t => "5" + (t.Kind == DateTimeKind.Local ? t.ToUniversalTime() : t).Ticks.ToString("x16", CultureInfo.InvariantCulture),
        DateOnly d => "6" + d.DayNumber.ToString("x8", CultureInfo.InvariantCulture),
        TimeOnly t => "7" + t.Ticks.ToString("x16", CultureInfo.InvariantCulture),
        TimeSpan t => Signed("8", t.Ticks),
        Guid g => "9" + g.ToString("N"),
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
}
