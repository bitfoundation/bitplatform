using System.Text.Json;
using System.Text.Json.Serialization;

namespace Bit.Bsync;

/// <summary>Nullable form of <see cref="BsyncWireInt64JsonConverter"/>; <c>null</c> is written and read as JSON null.</summary>
public sealed class BsyncWireNullableInt64JsonConverter : JsonConverter<long?>
{
    /// <inheritdoc />
    public override bool HandleNull => true;

    /// <inheritdoc />
    public override long? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType == JsonTokenType.Null ? null : BsyncWireInt64JsonConverter.ReadDigits(ref reader);

    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, long? value, JsonSerializerOptions options)
    {
        if (value is { } v)
        {
            BsyncWireInt64JsonConverter.WriteDigits(writer, v);
        }
        else
        {
            writer.WriteNullValue();
        }
    }
}
