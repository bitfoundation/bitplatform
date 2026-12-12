using System.Text.Json;
using System.Text.Json.Serialization;

namespace Bit.Belemetry;

/// <summary>
/// Writes each page route as its segments (<c>/orders/{id:int}</c> as <c>["orders","{id:int}"]</c>), which the script
/// joins back. <see cref="BelemetryScript"/> renders the config into every page, and a search engine takes a path it finds
/// in a page for a link: it would request <c>/orders/{id:int}</c> as it is, and index whatever answers.
/// </summary>
internal sealed class BelemetryRouteSegmentsJsonConverter : JsonConverter<IReadOnlyList<string>>
{
    public override IReadOnlyList<string> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType is not JsonTokenType.StartArray) throw new JsonException("The page routes are an array.");

        var routes = new List<string>();
        while (reader.Read() && reader.TokenType is not JsonTokenType.EndArray)
        {
            if (reader.TokenType is JsonTokenType.String)
            {
                routes.Add(reader.GetString()!);
                continue;
            }

            if (reader.TokenType is not JsonTokenType.StartArray) throw new JsonException("A page route is a path or its segments.");
            var segments = new List<string>();
            while (reader.Read() && reader.TokenType is not JsonTokenType.EndArray) segments.Add(reader.GetString()!);
            routes.Add("/" + string.Join('/', segments));
        }
        return routes;
    }

    public override void Write(Utf8JsonWriter writer, IReadOnlyList<string> value, JsonSerializerOptions options)
    {
        writer.WriteStartArray();
        foreach (var route in value)
        {
            writer.WriteStartArray();
            foreach (var segment in BelemetryPageRouteMatcher.Segments(route)) writer.WriteStringValue(segment);
            writer.WriteEndArray();
        }
        writer.WriteEndArray();
    }
}
