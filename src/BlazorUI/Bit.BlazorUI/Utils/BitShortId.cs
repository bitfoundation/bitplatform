namespace Bit.BlazorUI;

public class BitShortId
{
    private static readonly string _chars = "abcdefghijklmnopqrstuvwxyz0123456789";
    // Constants rather than readonly fields: the JIT turns a division by a constant into a multiplication, and a
    // 64-bit division by a field is a real one per digit - over four times the cost of the whole id.
    private const int _length = 36;
    private const int _lettersLength = 26;

    // The width of the value an id carries: the most a letter and nine base-36 digits hold (26 * 36^9 > 2^51).
    private const int _bits = 51;
    private const ulong _mask = (1UL << _bits) - 1;

    // Drawn once a process: the keys the count of the ids is mixed with.
    private static readonly ulong _addKey;
    private static readonly ulong _xorKey;

    private static long _count;

    static BitShortId()
    {
        Span<byte> bytes = stackalloc byte[16];
        Guid.NewGuid().TryWriteBytes(bytes);

        _addKey = BitConverter.ToUInt64(bytes[..8]) & _mask;
        _xorKey = BitConverter.ToUInt64(bytes[8..]) & _mask;
    }

    /// <summary>
    /// A new short id, always starting with a letter.
    /// </summary>
    /// <remarks>
    /// These ids end up as DOM ids, which are read back by CSS selectors - a scoped rule, a querySelector, an
    /// :is() list - as well as by the aria-* attributes that point at them. An id is allowed to start with a
    /// digit in HTML, but a selector is not, so one that did could only be matched escaped. The leading
    /// character is therefore drawn from the letters alone and the rest from the full alphabet; the whole
    /// 51 bits of the value are still spent, the leading letter carrying the low ones. Lowercase only, since a page
    /// in quirks mode matches id selectors without regard to case.
    /// <br />
    /// The value is a count of the ids of the process, mixed with two keys drawn at random once a process. A
    /// component asks for an id the first time it needs one, and the random value an id once was cost a Guid each,
    /// which in the browser is a call out of WebAssembly for crypto randomness. The mix maps the 51-bit values one
    /// to one, so an id never repeats in the process - however many components a page has - until the count wraps
    /// after 2^51 ids, where a random value could repeat at any time. The keys keep the ids of one process apart
    /// from another's - the server that rendered part of a page and the browser that renders the rest - and keep
    /// the count out of the markup, where the ids of two page loads would otherwise tell how many components the
    /// server built for other users in between. The mix is no cipher: it keeps the count out of plain sight,
    /// nothing more.
    /// <br />
    /// Two processes are told apart by chance alone: a page holding n ids of one and m of another has about an
    /// n * m / 2^51 chance of two that are the same - one in more than 500 million for 2,000 of each. 51 bits is
    /// the most a letter and nine digits hold, so an id is at most 10 characters long.
    /// </remarks>
    public static string NewId()
    {
        var value = Mix((ulong)Interlocked.Increment(ref _count));

        // A letter, then the base-36 digits of what is left - at most 9 of them, since 2^51 / 26 < 36^9 - written
        // from the end.
        Span<char> id = stackalloc char[10];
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

    // The finalizer of SplitMix64 cut down to 51 bits, between the two keys. Each of its steps can be undone - an
    // addition, an xor with the value shifted right, a multiplication by an odd number, all modulo 2^51 - so it maps
    // the 51-bit values one to one and two counts never give the same value.
    private static ulong Mix(ulong count)
    {
        var value = (count + _addKey) & _mask;
        value = ((value ^ (value >> 25)) * 0xbf58476d1ce4e5b9UL) & _mask;
        value = ((value ^ (value >> 23)) * 0x94d049bb133111ebUL) & _mask;
        value ^= value >> 26;

        return value ^ _xorKey;
    }
}
