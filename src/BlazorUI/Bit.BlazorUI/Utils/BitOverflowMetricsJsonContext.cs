using System.Text.Json;
using System.Text.Json.Serialization;

namespace Bit.BlazorUI;

/// <summary>
/// The JSON of <see cref="BitOverflowMetrics"/>, generated at compile time: JS interop's reflection has no converter for its
/// widths, an array of doubles, in a Native AOT app.
/// </summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(BitOverflowMetrics))]
internal sealed partial class BitOverflowMetricsJsonContext : JsonSerializerContext;
