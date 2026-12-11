using System.Text.Json;
using System.Text.Json.Serialization;

namespace Bit.BlazorUI;

/// <summary>
/// The JSON of the files <see cref="BitFileUpload"/> reads from JS, generated at compile time: JS interop's reflection
/// has no converter for their <see cref="BitFileInfo.Status"/>, an enum, in a Native AOT app, ignored as it is.
/// </summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(BitFileInfo[]))]
internal sealed partial class BitFileUploadJsonContext : JsonSerializerContext;
