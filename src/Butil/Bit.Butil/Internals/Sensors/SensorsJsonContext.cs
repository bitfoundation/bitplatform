using System.Text.Json;
using System.Text.Json.Serialization;

namespace Bit.Butil;

/// <summary>
/// The JSON of a sensor reading, generated at compile time: JS interop's reflection has no converter for its quaternion, an array of doubles in a Native AOT app.
/// </summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(SensorReading))]
internal sealed partial class SensorsJsonContext : JsonSerializerContext;
