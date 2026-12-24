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
    /// The deepest a request is read for its canonical form, whatever the serializer allows: the depth
    /// <see cref="Utf8JsonWriter"/> writes by default, and so the deepest document the server can store and serve (its
    /// scratch and response writers keep that default).
    /// </summary>
    public const int MaxDepth = 1000;

    /// <summary>
    /// The options to parse JSON with that <paramref name="options"/> would deserialize: the same depth limit (at most
    /// <see cref="MaxDepth"/>), trailing commas and comments (skipped), so a request the serializer accepts is not refused for
    /// its canonical form unless it nests deeper than the server can write. <paramref name="extraDepth"/> levels are added
    /// for a request nested in another (a batch).
    /// </summary>
    public static JsonDocumentOptions DocumentOptions(JsonSerializerOptions? options, int extraDepth = 0) => options is null
        ? new JsonDocumentOptions { MaxDepth = extraDepth == 0 ? 0 : 64 + extraDepth }
        : new JsonDocumentOptions
        {
            MaxDepth = Math.Min(options.MaxDepth == 0 ? 64 : options.MaxDepth, MaxDepth) + extraDepth,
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
    /// <remarks>
    /// Objects and arrays are walked with a stack of their own, not by recursion: an application that raises the serializer's
    /// <see cref="JsonSerializerOptions.MaxDepth"/> far beyond the default lets a request nest as deep as its size allows,
    /// and recursion would overflow the thread's stack and end the process.
    /// </remarks>
    public static void Write(JsonElement element, IBufferWriter<byte> output)
    {
        if (element.ValueKind is not (JsonValueKind.Object or JsonValueKind.Array))
        {
            WriteValue(element, output);
            return;
        }

        var frames = new List<Frame>();
        try
        {
            Open(element, frames, output);
            while (frames.Count > 0)
            {
                // The reference is not used once Open adds a frame (which may move the list's storage).
                ref var frame = ref CollectionsMarshal.AsSpan(frames)[^1];
                JsonElement value;
                if (frame.Members is null)
                {
                    if (!frame.Items.MoveNext())
                    {
                        output.Write("]"u8);
                        frames.RemoveAt(frames.Count - 1);
                        continue;
                    }

                    if (frame.Position++ > 0)
                    {
                        output.Write(","u8);
                    }

                    value = frame.Items.Current;
                }
                else
                {
                    if (frame.Position == frame.Count)
                    {
                        output.Write("}"u8);
                        Release(frame.Members, frame.Count);
                        frames.RemoveAt(frames.Count - 1);
                        continue;
                    }

                    var member = frame.Members[frame.Position];
                    if (frame.Position++ > 0)
                    {
                        output.Write(","u8);
                    }

                    if (member.AsWritten)
                    {
                        output.Write("\""u8);
                        output.Write(JsonMarshal.GetRawUtf8PropertyName(member.Property));
                        output.Write("\""u8);
                    }
                    else
                    {
                        WriteString(member.Name, output);
                    }

                    output.Write(":"u8);
                    value = member.Property.Value;
                }

                if (value.ValueKind is JsonValueKind.Object or JsonValueKind.Array)
                {
                    Open(value, frames, output);
                }
                else
                {
                    WriteValue(value, output);
                }
            }
        }
        finally
        {
            foreach (var frame in frames)
            {
                if (frame.Members is not null)
                {
                    Release(frame.Members, frame.Count);
                }
            }
        }
    }

    /// <summary>Writes the opening bracket of an object or array and pushes the frame that walks its content.</summary>
    private static void Open(JsonElement element, List<Frame> frames, IBufferWriter<byte> output)
    {
        if (element.ValueKind == JsonValueKind.Array)
        {
            output.Write("["u8);
            frames.Add(new Frame { Items = element.EnumerateArray() });
            return;
        }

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
            members.AsSpan(0, count).Sort(static (a, b) => string.CompareOrdinal(a.Name, b.Name) is var byName and not 0 ? byName : a.Index.CompareTo(b.Index));
        }
        catch
        {
            Release(members, count);
            throw;
        }

        output.Write("{"u8);
        frames.Add(new Frame { Members = members, Count = count });
    }

    private static void Release(Member[] members, int count)
    {
        members.AsSpan(0, count).Clear();
        ArrayPool<Member>.Shared.Return(members);
    }

    /// <summary>Appends a string, number or literal.</summary>
    private static void WriteValue(JsonElement element, IBufferWriter<byte> output)
    {
        if (element.ValueKind != JsonValueKind.String)
        {
            // Numbers, true, false and null: exactly as written.
            output.Write(JsonMarshal.GetRawUtf8Value(element));
            return;
        }

        // Without a backslash the text as written (quotes included) is already canonical: JSON allows no unescaped quote or
        // control character in a string, and the reader checked that it is valid UTF-8.
        var raw = JsonMarshal.GetRawUtf8Value(element);
        if (!raw.Contains((byte)'\\'))
        {
            output.Write(raw);
            return;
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
            return;
        }

        WriteString(text, output);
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

    /// <summary>
    /// An object or array being written: an array's remaining items, or an object's members in canonical order (rented),
    /// with how many were written.
    /// </summary>
    private struct Frame
    {
        public JsonElement.ArrayEnumerator Items;
        public Member[]? Members;
        public int Count;
        public int Position;
    }
}
