using System.Text.Json;
using System.Text.Json.Serialization;

namespace Bit.Bsync;

/// <summary>Encodes a <see cref="BsyncCheckpoint"/> as its opaque string, or <c>null</c> for <see cref="BsyncCheckpoint.Start"/>.</summary>
public sealed class BsyncCheckpointJsonConverter : JsonConverter<BsyncCheckpoint>
{
    /// <inheritdoc />
    public override bool HandleNull => true;

    /// <inheritdoc />
    public override BsyncCheckpoint Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType switch
        {
            JsonTokenType.Null => BsyncCheckpoint.Start,
            JsonTokenType.String => new BsyncCheckpoint(reader.GetString()),
            _ => throw new JsonException("Expected a checkpoint string or null."),
        };

    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, BsyncCheckpoint value, JsonSerializerOptions options)
    {
        if (value.IsStart)
        {
            writer.WriteNullValue();
        }
        else
        {
            writer.WriteStringValue(value.Value);
        }
    }
}
