using System.Text.Json;
using System.Text.Json.Serialization;

namespace Bit.BlazorUI;

/// <summary>
/// The JSON of the results of a search in <see cref="BitCodeEditor"/>, generated at compile time: JS interop's reflection has no converter for a struct in a Native AOT app.
/// </summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(BitCodeEditorSearchResult))]
internal sealed partial class BitCodeEditorJsonContext : JsonSerializerContext;
