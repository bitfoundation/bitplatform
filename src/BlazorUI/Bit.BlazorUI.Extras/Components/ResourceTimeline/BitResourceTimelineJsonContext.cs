using System.Text.Json;
using System.Text.Json.Serialization;

namespace Bit.BlazorUI;

/// <summary>
/// The JSON of the options and the layout of <see cref="BitResourceTimeline"/>, generated at compile time: JS interop's
/// reflection has no converter for a struct, a nullable enum or an array of numbers in a Native AOT app.
/// </summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(BitResourceTimelineOptions))]
[JsonSerializable(typeof(BitResourceTimelineLayout?))]
internal sealed partial class BitResourceTimelineJsonContext : JsonSerializerContext;
