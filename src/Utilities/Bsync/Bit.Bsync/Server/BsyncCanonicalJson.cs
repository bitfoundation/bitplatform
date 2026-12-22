using System.Buffers;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;

namespace Bit.Bsync;

/// <summary>
/// The canonical form of a JSON value that operation fingerprints hash (protocol §4): no insignificant whitespace, object
/// members ordered by name, strings escaped one way, and numbers and literals exactly as written.
/// </summary>
/// <remarks>
/// <para>Members are ordered by comparing their unescaped names as UTF-16 code units (ordinal); members with the same name
/// keep their order. A string escapes only <c>"</c>, <c>\</c> and the characters below U+0020 (<c>\b</c>, <c>\t</c>,
/// <c>\n</c>, <c>\f</c>, <c>\r</c>, otherwise <c>\u00xx</c> in lower case) and writes every other character as UTF-8. A
/// number keeps its text: <c>1.0</c> and <c>1</c> stay different, since a resend carries the same text.</para>
/// <para>A string or member name that is not valid UTF-16 once unescaped (a lone surrogate) keeps its text as written,
/// escapes included, which a resend repeats; such a name is ordered by that text.</para>
/// <para>The form does not depend on the order in which a serializer writes members or on how it escapes strings, so the JSON
/// of the same document written by another client library, or by the server's own type, has the same form.</para>
/// </remarks>
internal static class BsyncCanonicalJson
{
    private static readonly byte[] Hex = "0123456789abcdef"u8.ToArray();

    /// <summary>
    /// The options to parse JSON with that <paramref name="options"/> would deserialize: the same depth limit, trailing commas
    /// and comments (skipped), so a request the serializer accepts is never refused for its canonical form.
    /// </summary>
    public static JsonDocumentOptions DocumentOptions(JsonSerializerOptions? options, int extraDepth = 0) => options is null
        ? new JsonDocumentOptions { MaxDepth = extraDepth == 0 ? 0 : 64 + extraDepth }
        : new JsonDocumentOptions
        {
            MaxDepth = (options.MaxDepth == 0 ? 64 : options.MaxDepth) + extraDepth,
            AllowTrailingCommas = options.AllowTrailingCommas,
            CommentHandling = options.ReadCommentHandling == JsonCommentHandling.Disallow ? JsonCommentHandling.Disallow : JsonCommentHandling.Skip,
        };

    /// <summary>The canonical form of <paramref name="element"/>.</summary>
    public static byte[] ToArray(JsonElement element)
    {
        var output = new ArrayBufferWriter<byte>(256);
        Write(element, output);
        return output.WrittenSpan.ToArray();
    }

    /// <summary>The canonical form of the JSON value in <paramref name="utf8Json"/>, parsed with <paramref name="options"/>.</summary>
    public static byte[] ToArray(ReadOnlyMemory<byte> utf8Json, JsonDocumentOptions options = default)
    {
        using var document = JsonDocument.Parse(utf8Json, options);
        return ToArray(document.RootElement);
    }

    /// <summary>Appends the canonical form of <paramref name="element"/> to <paramref name="output"/>.</summary>
    public static void Write(JsonElement element, IBufferWriter<byte> output)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                WriteObject(element, output);
                break;

            case JsonValueKind.Array:
                output.Write("["u8);
                var next = false;
                foreach (var item in element.EnumerateArray())
                {
                    if (next)
                    {
                        output.Write(","u8);
                    }

                    next = true;
                    Write(item, output);
                }

                output.Write("]"u8);
                break;

            case JsonValueKind.String:
                // Without a backslash the text as written (quotes included) is already canonical: JSON allows no unescaped
                // quote or control character in a string, and the reader checked that it is valid UTF-8.
                var raw = JsonMarshal.GetRawUtf8Value(element);
                if (!raw.Contains((byte)'\\'))
                {
                    output.Write(raw);
                    break;
                }

                string text;
                try
                {
                    text = element.GetString()!;
                }
                catch (InvalidOperationException)
                {
                    // Not valid UTF-16 once unescaped (a lone surrogate): keep the text as written, which a resend repeats.
                    output.Write(raw);
                    break;
                }

                WriteString(text, output);
                break;

            default:
                // Numbers, true, false and null: exactly as written.
                output.Write(JsonMarshal.GetRawUtf8Value(element));
                break;
        }
    }

    private static void WriteObject(JsonElement element, IBufferWriter<byte> output)
    {
        var count = 0;
        foreach (var _ in element.EnumerateObject())
        {
            count++;
        }

        var members = ArrayPool<Member>.Shared.Rent(Math.Max(count, 1));
        try
        {
            var index = 0;
            foreach (var property in element.EnumerateObject())
            {
                var raw = JsonMarshal.GetRawUtf8PropertyName(property);
                string name;
                var asWritten = false;
                try
                {
                    name = property.Name;
                }
                catch (InvalidOperationException)
                {
                    // Not valid UTF-16 once unescaped (a lone surrogate): the name as written, escapes included, which a
                    // resend repeats, both to order the member and in the output.
                    name = Encoding.UTF8.GetString(raw);
                    asWritten = true;
                }

                members[index] = new Member(name, index, asWritten || !raw.Contains((byte)'\\'), property);
                index++;
            }

            // A stable order: members with the same name keep their order.
            var span = members.AsSpan(0, count);
            span.Sort(static (a, b) => string.CompareOrdinal(a.Name, b.Name) is var byName and not 0 ? byName : a.Index.CompareTo(b.Index));

            output.Write("{"u8);
            for (var i = 0; i < span.Length; i++)
            {
                if (i > 0)
                {
                    output.Write(","u8);
                }

                if (span[i].AsWritten)
                {
                    output.Write("\""u8);
                    output.Write(JsonMarshal.GetRawUtf8PropertyName(span[i].Property));
                    output.Write("\""u8);
                }
                else
                {
                    WriteString(span[i].Name, output);
                }

                output.Write(":"u8);
                Write(span[i].Property.Value, output);
            }

            output.Write("}"u8);
        }
        finally
        {
            members.AsSpan(0, count).Clear();
            ArrayPool<Member>.Shared.Return(members);
        }
    }

    private static void WriteString(string text, IBufferWriter<byte> output)
    {
        output.Write("\""u8);
        var start = 0;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c is not ('"' or '\\') && c >= ' ')
            {
                continue;
            }

            Append(text.AsSpan(start, i - start), output);
            switch (c)
            {
                case '"': output.Write("\\\""u8); break;
                case '\\': output.Write("\\\\"u8); break;
                case '\b': output.Write("\\b"u8); break;
                case '\t': output.Write("\\t"u8); break;
                case '\n': output.Write("\\n"u8); break;
                case '\f': output.Write("\\f"u8); break;
                case '\r': output.Write("\\r"u8); break;
                default:
                    ReadOnlySpan<byte> escape = [(byte)'\\', (byte)'u', (byte)'0', (byte)'0', Hex[c >> 4], Hex[c & 0xF]];
                    output.Write(escape);
                    break;
            }

            start = i + 1;
        }

        Append(text.AsSpan(start), output);
        output.Write("\""u8);

        static void Append(ReadOnlySpan<char> chars, IBufferWriter<byte> output)
        {
            if (chars.IsEmpty)
            {
                return;
            }

            var span = output.GetSpan(Encoding.UTF8.GetMaxByteCount(chars.Length));
            output.Advance(Encoding.UTF8.GetBytes(chars, span));
        }
    }

    /// <summary>
    /// An object member to order: its unescaped name (or its name as written, when that is not valid UTF-16), its position,
    /// and whether its name as written is already canonical (no escapes) or is kept as written.
    /// </summary>
    private readonly record struct Member(string Name, int Index, bool AsWritten, JsonProperty Property);
}
