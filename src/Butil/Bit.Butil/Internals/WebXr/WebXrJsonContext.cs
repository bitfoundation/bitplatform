using System.Text.Json;
using System.Text.Json.Serialization;

namespace Bit.Butil;

/// <summary>
/// The JSON of a WebXR pose, generated at compile time: JS interop's reflection has no converter for the projection matrix of its views, an array of doubles in a Native AOT app.
/// </summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(XrPose))]
internal sealed partial class WebXrJsonContext : JsonSerializerContext;
