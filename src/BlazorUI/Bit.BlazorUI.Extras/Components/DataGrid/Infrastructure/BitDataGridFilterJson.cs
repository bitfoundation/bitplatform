using System.Buffers;
using System.Collections;
using System.Globalization;
using System.Text.Json;

namespace Bit.BlazorUI;

/// <summary>
/// The JSON form of a filter tree:
/// <c>{ "v": 1, "logic": "or", "not": true, "rules": [ { "field": "Price", "op": "greaterThan", "value": 10 }, { "rules": [ ... ] } ] }</c>.
/// </summary>
/// <remarks>
/// <para>A node is a group when it has <c>rules</c> and a condition otherwise: no type name or discriminator is ever in
/// the data. <c>logic</c> (<c>and</c> by default) and <c>not</c> (<c>false</c>) are left out at their defaults, and so is
/// a null <c>value</c>. Operators are written by name, so the enum can grow without old JSON being misread; a name this
/// release does not know reads as <see cref="BitDataGridFilterOperator.Unspecified"/>, which leaves the condition out.</para>
/// <para>It is what an app stores and sends, so it changes by addition only, and <c>v</c> is raised only by a change an
/// older reader would misread. It is written with a <see cref="Utf8JsonWriter"/> and read off a <see cref="JsonDocument"/>,
/// with no reflection, so a trimmed or AOT-compiled app reads and writes all of it.</para>
/// </remarks>
internal static class BitDataGridFilterJson
{
    public const int CurrentVersion = 1;

    // A group is an object and its rules an array, two levels each; a condition's value list is one more.
    private const int MaxJsonDepth = BitDataGridFilter.MaxDepth * 2 + 4;

    private static readonly Dictionary<string, BitDataGridFilterOperator> OperatorsByName =
        Enum.GetValues<BitDataGridFilterOperator>().ToDictionary(Name, op => op, StringComparer.OrdinalIgnoreCase);

    public static string Write(BitDataGridFilterNode? filter)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer)) Write(writer, filter);

        return System.Text.Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    /// <summary>How many objects and arrays deep the JSON nests.</summary>
    public static int DepthOf(string json)
    {
        var reader = new Utf8JsonReader(System.Text.Encoding.UTF8.GetBytes(json), new JsonReaderOptions { MaxDepth = int.MaxValue });
        var depth = 0;
        while (reader.Read())
        {
            if (reader.TokenType is JsonTokenType.StartObject or JsonTokenType.StartArray) depth = Math.Max(depth, reader.CurrentDepth + 1);
        }

        return depth;
    }

    /// <summary>Writes a tree as the next value of <paramref name="writer"/>.</summary>
    public static void Write(Utf8JsonWriter writer, BitDataGridFilterNode? filter)
    {
        // The root group counts as one part, as it does when the tree is read back and applied.
        var count = 1;
        writer.WriteStartObject();
        writer.WriteNumber("v", CurrentVersion);
        if (filter is BitDataGridFilterGroup root) WriteGroupMembers(writer, root, depth: 1, ref count);
        else
        {
            // A lone condition is written as the group of one it stands for.
            writer.WriteStartArray("rules");
            if (filter is BitDataGridFilterDescriptor condition) WriteNode(writer, condition, depth: 2, ref count);
            writer.WriteEndArray();
        }
        writer.WriteEndObject();
    }

    private static void WriteNode(Utf8JsonWriter writer, BitDataGridFilterNode node, int depth, ref int count)
    {
        if (++count > BitDataGridFilter.MaxNodes) return;

        writer.WriteStartObject();
        if (node is BitDataGridFilterGroup group)
        {
            WriteGroupMembers(writer, group, depth, ref count);
        }
        else if (node is BitDataGridFilterDescriptor condition)
        {
            writer.WriteString("field", condition.ColumnId ?? string.Empty);
            writer.WriteString("op", Enum.IsDefined(condition.Operator) ? Name(condition.Operator) : Name(BitDataGridFilterOperator.Unspecified));
            if (condition.Value is not null)
            {
                writer.WritePropertyName("value");
                WriteValue(writer, condition.Value, nested: false);
            }
        }
        writer.WriteEndObject();
    }

    private static void WriteGroupMembers(Utf8JsonWriter writer, BitDataGridFilterGroup group, int depth, ref int count)
    {
        if (group.Logic is BitDataGridFilterLogic.Or) writer.WriteString("logic", "or");
        if (group.Negated) writer.WriteBoolean("not", true);

        writer.WriteStartArray("rules");
        // A group nested past the limit, or one that holds itself, is written empty rather than followed.
        if (depth <= BitDataGridFilter.MaxDepth && group.Children is { } children)
        {
            foreach (var child in children)
            {
                if (child is null) continue;
                if (count >= BitDataGridFilter.MaxNodes) break;
                if (child is BitDataGridFilterGroup && depth == BitDataGridFilter.MaxDepth) continue;
                WriteNode(writer, child, depth + 1, ref count);
            }
        }
        writer.WriteEndArray();
    }

    private static void WriteValue(Utf8JsonWriter writer, object? value, bool nested)
    {
        switch (value)
        {
            case null or JsonElement { ValueKind: JsonValueKind.Undefined }: writer.WriteNullValue(); break;
            case string s: writer.WriteStringValue(s); break;
            case bool b: writer.WriteBooleanValue(b); break;
            case char c: writer.WriteStringValue(c.ToString()); break;
            case Enum e: writer.WriteStringValue(e.ToString()); break;
            case JsonElement json: json.WriteTo(writer); break;
            case sbyte or byte or short or ushort or int or uint or long: writer.WriteNumberValue(Convert.ToInt64(value, CultureInfo.InvariantCulture)); break;
            case ulong ul: writer.WriteNumberValue(ul); break;
            case decimal m: writer.WriteNumberValue(m); break;
            case double d when double.IsFinite(d): writer.WriteNumberValue(d); break;
            case float f when float.IsFinite(f): writer.WriteNumberValue(f); break;
            case DateTime dt: writer.WriteStringValue(dt.ToString("O", CultureInfo.InvariantCulture)); break;
            case DateTimeOffset dto: writer.WriteStringValue(dto.ToString("O", CultureInfo.InvariantCulture)); break;
            case DateOnly d: writer.WriteStringValue(d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)); break;
            case TimeOnly t: writer.WriteStringValue(t.ToString("O", CultureInfo.InvariantCulture)); break;
            case TimeSpan ts: writer.WriteStringValue(ts.ToString("c", CultureInfo.InvariantCulture)); break;
            case Guid g: writer.WriteStringValue(g.ToString("D")); break;
            case IEnumerable items when nested is false:
                writer.WriteStartArray();
                foreach (var item in items) WriteValue(writer, item, nested: true);
                writer.WriteEndArray();
                break;
            case IFormattable formattable: writer.WriteStringValue(formattable.ToString(null, CultureInfo.InvariantCulture)); break;
            default: writer.WriteStringValue(value.ToString()); break;
        }
    }

    /// <summary>Reads a tree, coercing each value to its field's type when <paramref name="fields"/> are given.</summary>
    /// <exception cref="JsonException">The text is not JSON, not a filter, or past the limits of a tree.</exception>
    /// <exception cref="NotSupportedException">The filter is of a newer version than this release reads.</exception>
    public static BitDataGridFilterGroup Read(string json, IEnumerable<BitDataGridFilterField>? fields)
    {
        ArgumentNullException.ThrowIfNull(json);

        using var document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = MaxJsonDepth });
        return Read(document.RootElement, fields);
    }

    /// <inheritdoc cref="Read(string, IEnumerable{BitDataGridFilterField}?)"/>
    public static BitDataGridFilterGroup Read(JsonElement root, IEnumerable<BitDataGridFilterField>? fields)
    {
        if (root.ValueKind is not JsonValueKind.Object) throw new JsonException("The JSON is not a filter: it is not an object.");

        if (root.TryGetProperty("v", out var v))
        {
            if (v.ValueKind is not JsonValueKind.Number || v.TryGetInt32(out var version) is false)
                throw new JsonException("The JSON is not a filter: its version is not a number.");
            if (version > CurrentVersion)
                throw new NotSupportedException(FormattableString.Invariant(
                    $"The filter is of version {version}, newer than the version {CurrentVersion} this release reads."));
        }

        var byId = fields is null ? null : BitDataGridFilterField.ById(fields);
        var count = 0;

        if (root.TryGetProperty("rules", out _)) return ReadGroup(root, byId, depth: 1, ref count);
        if (root.TryGetProperty("field", out _) || root.TryGetProperty("op", out _))
        {
            // A lone condition stands for the group of one it is.
            return new() { Children = [ReadCondition(root, byId, ref count)] };
        }

        throw new JsonException("The JSON is not a filter: it has neither rules nor a field.");
    }

    private static BitDataGridFilterGroup ReadGroup(JsonElement element, Dictionary<string, BitDataGridFilterField>? fields, int depth, ref int count)
    {
        if (depth > BitDataGridFilter.MaxDepth)
            throw new JsonException(FormattableString.Invariant($"The filter nests its groups deeper than {BitDataGridFilter.MaxDepth}."));
        Count(ref count);

        var group = new BitDataGridFilterGroup();
        if (element.TryGetProperty("logic", out var logic) && logic.ValueKind is not JsonValueKind.Null)
        {
            group.Logic = logic.ValueKind is JsonValueKind.String && string.Equals(logic.GetString(), "or", StringComparison.OrdinalIgnoreCase)
                ? BitDataGridFilterLogic.Or
                : logic.ValueKind is JsonValueKind.String && string.Equals(logic.GetString(), "and", StringComparison.OrdinalIgnoreCase)
                    ? BitDataGridFilterLogic.And
                    : throw new JsonException("The filter has a group whose logic is neither \"and\" nor \"or\".");
        }

        if (element.TryGetProperty("not", out var not))
        {
            group.Negated = not.ValueKind switch
            {
                JsonValueKind.True => true,
                JsonValueKind.False or JsonValueKind.Null => false,
                _ => throw new JsonException("The filter has a group whose \"not\" is not a boolean."),
            };
        }

        if (element.TryGetProperty("rules", out var rules) && rules.ValueKind is not JsonValueKind.Null)
        {
            if (rules.ValueKind is not JsonValueKind.Array) throw new JsonException("The filter has a group whose rules are not a list.");
            foreach (var rule in rules.EnumerateArray())
            {
                if (rule.ValueKind is not JsonValueKind.Object) throw new JsonException("The filter has a rule that is not an object.");
                group.Children.Add(rule.TryGetProperty("rules", out _)
                    ? ReadGroup(rule, fields, depth + 1, ref count)
                    : ReadCondition(rule, fields, ref count));
            }
        }

        return group;
    }

    private static BitDataGridFilterDescriptor ReadCondition(JsonElement element, Dictionary<string, BitDataGridFilterField>? fields, ref int count)
    {
        Count(ref count);

        var id = element.TryGetProperty("field", out var field) && field.ValueKind is JsonValueKind.String ? field.GetString() ?? string.Empty : string.Empty;
        var op = element.TryGetProperty("op", out var name) && name.ValueKind is JsonValueKind.String
                 && OperatorsByName.TryGetValue(name.GetString() ?? string.Empty, out var known)
            ? known
            : BitDataGridFilterOperator.Unspecified;

        object? value = null;
        if (element.TryGetProperty("value", out var json) && json.ValueKind is not (JsonValueKind.Null or JsonValueKind.Undefined))
        {
            value = fields is not null && fields.TryGetValue(id, out var f) && f.ValueType is { } type
                ? Coerce(json, type)
                : json.Clone();
        }

        return new() { ColumnId = id, Operator = op, Value = value };
    }

    // A value read for a field of a known type: of that type where it can be, otherwise the plain value it holds, which
    // BitDataGridFilter.Validate then reports and evaluation leaves out. A list (a set, a range) is coerced member by member.
    internal static object? Coerce(JsonElement json, Type type)
    {
        if (json.ValueKind is JsonValueKind.Array) return json.EnumerateArray().Select(e => Coerce(e, type)).ToList();

        var raw = BitDataGridFilterCondition.Unwrap(json);
        return raw is not null && BitDataGridFilterCondition.TryCoerce(raw, type, out var coerced) ? coerced : raw;
    }

    private static void Count(ref int count)
    {
        if (++count > BitDataGridFilter.MaxNodes)
            throw new JsonException(FormattableString.Invariant($"The filter holds more than {BitDataGridFilter.MaxNodes} parts."));
    }

    private static string Name(BitDataGridFilterOperator op)
    {
        var name = op.ToString();
        return char.ToLowerInvariant(name[0]) + name[1..];
    }
}
