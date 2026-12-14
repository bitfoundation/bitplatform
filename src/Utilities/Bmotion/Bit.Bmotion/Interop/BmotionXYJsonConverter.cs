using System.Text.Json;
using System.Text.Json.Serialization;

namespace Bit.Bmotion;

/// <summary>
/// JS interop can't build System.Text.Json's default converter of a struct in a Native AOT app, so this one reads and writes it.
/// </summary>
internal sealed class BmotionXYJsonConverter : JsonConverter<BmotionXY>
{
    public override BmotionXY Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartObject) throw new JsonException();

        double x = 0;
        double y = 0;
        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            var name = reader.GetString();
            reader.Read();
            if (reader.TokenType != JsonTokenType.Number)
            {
                reader.Skip();
                continue;
            }
            if (string.Equals(name, "x", StringComparison.OrdinalIgnoreCase)) x = reader.GetDouble();
            else if (string.Equals(name, "y", StringComparison.OrdinalIgnoreCase)) y = reader.GetDouble();
        }

        return new(x, y);
    }

    public override void Write(Utf8JsonWriter writer, BmotionXY value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        writer.WriteNumber("x", value.X);
        writer.WriteNumber("y", value.Y);
        writer.WriteEndObject();
    }
}
