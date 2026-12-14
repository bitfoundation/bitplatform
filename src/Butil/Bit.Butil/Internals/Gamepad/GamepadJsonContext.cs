using System.Text.Json;
using System.Text.Json.Serialization;

namespace Bit.Butil;

/// <summary>
/// The JSON of the gamepads, generated at compile time: JS interop's reflection has no converter for their axes, an array of doubles in a Native AOT app.
/// </summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(GamepadState[]))]
internal sealed partial class GamepadJsonContext : JsonSerializerContext;
