using System.Text.Json;
using System.Text.Json.Serialization;

namespace Bit.BlazorUI;

/// <summary>
/// The JSON of the edits, searches and selections of <see cref="BitMarkdownEditor"/>, generated at compile time: JS interop's reflection has no converter for a struct in a Native AOT app.
/// </summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(BitMarkdownEditorEditResult))]
[JsonSerializable(typeof(BitMarkdownEditorFindResult))]
[JsonSerializable(typeof(BitMarkdownEditorSelection))]
internal sealed partial class BitMarkdownEditorJsonContext : JsonSerializerContext;
