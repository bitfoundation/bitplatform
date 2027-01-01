using System.Text.Json;
using System.Text.Json.Serialization;

namespace Bit.BlazorUI;

/// <summary>
/// The JSON of the content facts of <see cref="BitRichTextEditor"/>, generated at compile time: JS interop's reflection has no converter for a struct in a Native AOT app.
/// </summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(BitRichTextEditorContentFacts))]
internal sealed partial class BitRichTextEditorJsonContext : JsonSerializerContext;
