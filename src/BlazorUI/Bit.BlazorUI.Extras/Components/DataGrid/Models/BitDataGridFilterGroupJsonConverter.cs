using System.Text.Json;
using System.Text.Json.Serialization;

namespace Bit.BlazorUI;

/// <summary>
/// Writes and reads a <see cref="BitDataGridFilterGroup"/> with System.Text.Json in the form of
/// <see cref="BitDataGridFilter.ToJson"/>. The type names it, so an app adds it to no options.
/// </summary>
/// <remarks>
/// A filter may nest deeper than <see cref="JsonSerializerOptions.MaxDepth"/> (64 by default) leaves room for, and the
/// serializer then refuses all of what it is a member of. Such a filter is written as a string holding that JSON, which
/// takes no depth, and read back from it.
/// </remarks>
public sealed class BitDataGridFilterGroupJsonConverter : JsonConverter<BitDataGridFilterGroup>
{
    /// <exception cref="JsonException">What is read is not a filter, is past the limits of one, or is of a newer version than
    /// this release reads. It is always this exception, which is the one a server answers with a 400 for.</exception>
    public override BitDataGridFilterGroup Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        try
        {
            if (reader.TokenType is JsonTokenType.String) return BitDataGridFilterJson.Read(reader.GetString()!, null);

            using var document = JsonDocument.ParseValue(ref reader);
            return BitDataGridFilterJson.Read(document.RootElement, null);
        }
        catch (NotSupportedException e)
        {
            throw new JsonException(e.Message, e);
        }
    }

    public override void Write(Utf8JsonWriter writer, BitDataGridFilterGroup value, JsonSerializerOptions options)
    {
        var json = BitDataGridFilterJson.Write(value);
        var maxDepth = options.MaxDepth is 0 ? 64 : options.MaxDepth;
        if (writer.CurrentDepth + BitDataGridFilterJson.DepthOf(json) > maxDepth) writer.WriteStringValue(json);
        else BitDataGridFilterJson.Write(writer, value);
    }
}
