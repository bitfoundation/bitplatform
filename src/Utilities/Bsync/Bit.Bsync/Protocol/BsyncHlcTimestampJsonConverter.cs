using System.Text.Json;
using System.Text.Json.Serialization;

namespace Bit.Bsync;

/// <summary>
/// Encodes <see cref="BsyncHlcTimestamp"/> as its canonical string (<see cref="BsyncHlcTimestamp.Encode"/>) and
/// rejects anything else, so the JSON value sorts the same way as the timestamp.
/// </summary>
public sealed class BsyncHlcTimestampJsonConverter : JsonConverter<BsyncHlcTimestamp>
{
    /// <inheritdoc />
    public override BsyncHlcTimestamp Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String || !BsyncHlcTimestamp.TryParse(reader.GetString(), out var value))
        {
            throw new JsonException("Expected a canonical HLC timestamp string.");
        }

        return value;
    }

    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, BsyncHlcTimestamp value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.Encode());
}
