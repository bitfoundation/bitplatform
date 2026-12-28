using System.Text.Json.Serialization;

namespace Bit.BlazorUI;

/// <summary>
/// The JSON metadata of the options <see cref="BitRichTextEditor"/> sends its script, generated at compile time rather than
/// reflected at run time, so a trimmed or AOT-compiled app keeps every member the JSON is written from. The options are the
/// defaults the reflection-based serializer used, so the JSON is the same (unlike <see cref="BitRichTextEditorJsonContext"/>,
/// whose content facts are read with the web defaults).
/// </summary>
[JsonSerializable(typeof(BitRichTextEditorSetupOptions))]
[JsonSerializable(typeof(BitRichTextEditorPolicyPayload))]
internal sealed partial class BitRichTextEditorSetupJsonContext : JsonSerializerContext;
