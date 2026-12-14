namespace Bit.BlazorUI;

public class BitShortId
{
    private static readonly string _chars = "abcdefghijklmnopqrstuvwxyz0123456789";
    private static readonly int _length = _chars.Length;
    private static readonly int _lettersLength = 26;

    // Drawn once a process, after _chars, which it reads (static fields are initialized in the order they are written).
    private static readonly string _processPrefix = NewProcessPrefix();

    private static long _count;

    /// <summary>
    /// A new short id, always starting with a letter.
    /// </summary>
    /// <remarks>
    /// These ids end up as DOM ids, which are read back by CSS selectors - a scoped rule, a querySelector, an
    /// :is() list - as well as by the aria-* attributes that point at them. An id is allowed to start with a
    /// digit in HTML, but a selector is not, so one that did could only be matched escaped. So an id starts with
    /// a prefix whose first character is a letter.
    /// <br />
    /// The prefix is drawn at random once a process, and a count that every id takes the next of follows it. Every
    /// component asks for one as it is created, and the random value an id once was cost a Guid each, which in the
    /// browser is a call out of WebAssembly for crypto randomness. A count also never repeats in the process, where
    /// a random value could, and the random prefix keeps the ids of one process apart from another's - the server
    /// that prerendered a page and the browser that took it over.
    /// </remarks>
    public static string NewId()
    {
        var count = (ulong)Interlocked.Increment(ref _count);

        // The base-36 digits of a ulong, at most 13 of them, written from the end.
        Span<char> digits = stackalloc char[13];
        var position = digits.Length;

        do
        {
            digits[--position] = _chars[(int)(count % (ulong)_length)];
            count /= (ulong)_length;
        } while (count > 0);

        return string.Concat(_processPrefix.AsSpan(), digits[position..]);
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

    // A letter, so the ids start with one, and six characters more: 26 * 36^6 values, which hold every one of the
    // 32 random bits drawn, so no two of the 2^32 values give the same prefix.
    private static string NewProcessPrefix()
    {
        var value = BitConverter.ToUInt32(Guid.NewGuid().ToByteArray());

        Span<char> prefix = stackalloc char[7];
        prefix[0] = _chars[(int)(value % (uint)_lettersLength)];
        value /= (uint)_lettersLength;

        for (var i = 1; i < prefix.Length; i++)
        {
            prefix[i] = _chars[(int)(value % (uint)_length)];
            value /= (uint)_length;
        }

        return new string(prefix);
    }
}
