using System.Text.Json;

namespace Bit.BlazorUI.Tests;

/// <summary>
/// Values as JS interop hands them to a [JSInvokable] method that reads a <see cref="JsonElement"/>, and as it takes them
/// from one that returns a <see cref="JsonElement"/>.
/// </summary>
internal static class JsJson
{
    internal static JsonElement Json<T>(T value) => JsonSerializer.SerializeToElement(value, JsonSerializerOptions.Web);

    internal static T Read<T>(JsonElement json) => json.Deserialize<T>(JsonSerializerOptions.Web)!;

    /// <summary>The JSON of a value, to compare with <see cref="Sent"/>.</summary>
    internal static string JsonText<T>(T value) => Json(value).GetRawText();

    /// <summary>The JSON of an argument a component wrote to a <see cref="JsonElement"/> before sending it to JS.</summary>
    internal static string Sent(object? argument) => ((JsonElement)argument!).GetRawText();
}
