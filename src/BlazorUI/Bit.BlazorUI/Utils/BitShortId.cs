namespace Bit.BlazorUI;

public class BitShortId
{
    private static readonly string _chars = "abcdefghijklmnopqrstuvwxyz0123456789";
    private static readonly int _length = _chars.Length;
    private static readonly int _lettersLength = 26;

    // Drawn once a process: the keys the count of the ids is mixed with.
    private static readonly ulong _addKey;
    private static readonly ulong _xorKey;

    private static long _count;

    static BitShortId()
    {
        Span<byte> bytes = stackalloc byte[16];
        Guid.NewGuid().TryWriteBytes(bytes);

        _addKey = BitConverter.ToUInt64(bytes[..8]);
        _xorKey = BitConverter.ToUInt64(bytes[8..]);
    }

    /// <summary>
    /// A new short id, always starting with a letter.
    /// </summary>
    /// <remarks>
    /// These ids end up as DOM ids, which are read back by CSS selectors - a scoped rule, a querySelector, an
    /// :is() list - as well as by the aria-* attributes that point at them. An id is allowed to start with a
    /// digit in HTML, but a selector is not, so one that did could only be matched escaped. The leading
    /// character is therefore drawn from the letters alone and the rest from the full alphabet; the whole
    /// 64 bits of the value are still spent, the leading letter carrying the low ones.
    /// <br />
    /// The value is a count of the ids of the process, mixed with two keys drawn at random once a process. A
    /// component asks for an id the first time it needs one, and the random value an id once was cost a Guid each,
    /// which in the browser is a call out of WebAssembly for crypto randomness. The mix maps the 64-bit values one
    /// to one, so an id never repeats in the process, where a random value could. The keys keep the ids of one
    /// process apart from another's - the server that prerendered a page and the browser that took it over - and
    /// keep the count out of the markup, where the ids of two page loads would otherwise tell how many components
    /// the server built for other users in between. The mix is no cipher: it keeps the count out of plain sight,
    /// nothing more.
    /// </remarks>
    public static string NewId()
    {
        var value = Mix((ulong)Interlocked.Increment(ref _count));

        // A letter, then the base-36 digits of what is left - at most 12 of them, since 2^64 / 26 < 36^12 - written
        // from the end.
        Span<char> id = stackalloc char[13];
        var position = id.Length;
        var first = _chars[(int)(value % (ulong)_lettersLength)];
        value /= (ulong)_lettersLength;

        do
        {
            id[--position] = _chars[(int)(value % (ulong)_length)];
            value /= (ulong)_length;
        } while (value > 0);

        id[--position] = first;

        return new string(id[position..]);
    }

    public static string ToString(int value)
    {
        // The base-36 digits of an int, at most 6 of them, written from the end rather than each put in front of a new
        // string. A negative value has none of its own, and is read as the unsigned value it holds.
        var remaining = (uint)value;
        Span<char> digits = stackalloc char[7];
        var position = digits.Length;

        do
        {
            digits[--position] = _chars[(int)(remaining % (uint)_length)];
            remaining /= (uint)_length;
        } while (remaining > 0);

        return new string(digits[position..]);
    }

    // The finalizer of SplitMix64 between the two keys. Each of its steps can be undone, so it maps the 64-bit values
    // one to one and two counts never give the same value.
    private static ulong Mix(ulong count)
    {
        var value = count + _addKey;
        value = (value ^ (value >> 30)) * 0xbf58476d1ce4e5b9UL;
        value = (value ^ (value >> 27)) * 0x94d049bb133111ebUL;
        value ^= value >> 31;

        return value ^ _xorKey;
    }
}
