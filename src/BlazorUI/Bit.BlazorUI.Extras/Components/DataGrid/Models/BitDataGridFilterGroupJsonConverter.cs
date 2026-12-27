using System.Text.Json;
using System.Text.Json.Serialization;

namespace Bit.BlazorUI;

/// <summary>
/// Writes and reads a <see cref="BitDataGridFilterGroup"/> with System.Text.Json in the form of
/// <see cref="BitDataGridFilter.ToJson"/>. The type names it, so an app adds it to no options.
/// </summary>
public sealed class BitDataGridFilterGroupJsonConverter : JsonConverter<BitDataGridFilterGroup>
{
    /// <inheritdoc cref="BitDataGridFilter.FromJson(string)" path="/exception"/>
    public override BitDataGridFilterGroup Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using var document = JsonDocument.ParseValue(ref reader);
        return BitDataGridFilterJson.Read(document.RootElement, null);
    }

    public override void Write(Utf8JsonWriter writer, BitDataGridFilterGroup value, JsonSerializerOptions options)
        => BitDataGridFilterJson.Write(writer, value);
}
