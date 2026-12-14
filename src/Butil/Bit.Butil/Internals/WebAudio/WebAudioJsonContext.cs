using System.Text.Json;
using System.Text.Json.Serialization;

namespace Bit.Butil;

/// <summary>
/// The JSON of the options of an audio worklet node, generated at compile time: JS interop's reflection has no converter for their channel counts and parameter values, collections of numbers in a Native AOT app.
/// </summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(AudioWorkletNodeOptions))]
internal sealed partial class WebAudioJsonContext : JsonSerializerContext;
