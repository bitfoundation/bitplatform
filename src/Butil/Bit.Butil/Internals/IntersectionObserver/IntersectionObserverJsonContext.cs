using System.Text.Json;
using System.Text.Json.Serialization;

namespace Bit.Butil;

/// <summary>
/// The JSON of the options of an intersection observer, generated at compile time: JS interop's reflection has no converter for their thresholds, an array of doubles in a Native AOT app.
/// </summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(IntersectionObserverOptions))]
internal sealed partial class IntersectionObserverJsonContext : JsonSerializerContext;
