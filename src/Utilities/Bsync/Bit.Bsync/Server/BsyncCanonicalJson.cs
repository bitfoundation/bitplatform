using System.Buffers;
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
/// <para>The form does not depend on the order in which a serializer writes members or on how it escapes strings, so the JSON
/// of the same document written by another client library, or by the server's own type, has the same form.</para>
/// </remarks>
internal static class BsyncCanonicalJson
{
    private static readonly byte[] Hex = "0123456789abcdef"u8.ToArray();

    /// <summary>The canonical form of <paramref name="element"/>.</summary>
    public static byte[] ToArray(JsonElement element)
    {
        var output = new ArrayBufferWriter<byte>(256);
        Write(element, output);
        return output.WrittenSpan.ToArray();
    }

    /// <summary>The canonical form of the JSON value in <paramref name="utf8Json"/>.</summary>
    public static byte[] ToArray(ReadOnlyMemory<byte> utf8Json)
    {
        using var document = JsonDocument.Parse(utf8Json);
        return ToArray(document.RootElement);
    }

    /// <summary>Appends the canonical form of <paramref name="element"/> to <paramref name="output"/>.</summary>
    public static void Write(JsonElement element, IBufferWriter<byte> output)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                var members = new List<JsonProperty>();
                foreach (var member in element.EnumerateObject())
                {
                    members.Add(member);
                }

                // A stable sort: members with the same name keep their order.
                var ordered = members.Select((member, index) => (member, index))
                    .OrderBy(static m => m.member.Name, StringComparer.Ordinal)
                    .ThenBy(static m => m.index);
                output.Write("{"u8);
                var first = true;
                foreach (var (member, _) in ordered)
                {
                    if (!first)
                    {
                        output.Write(","u8);
                    }

                    first = false;
                    WriteString(member.Name, output);
                    output.Write(":"u8);
                    Write(member.Value, output);
                }

                output.Write("}"u8);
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
                string text;
                try
                {
                    text = element.GetString()!;
                }
                catch (InvalidOperationException)
                {
                    // Not valid UTF-16 once unescaped (a lone surrogate): keep the text as written, which a resend repeats.
                    output.Write(Encoding.UTF8.GetBytes(element.GetRawText()));
                    break;
                }

                WriteString(text, output);
                break;

            default:
                // Numbers, true, false and null: exactly as written.
                output.Write(Encoding.UTF8.GetBytes(element.GetRawText()));
                break;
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
}
