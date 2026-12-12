using System.Text.Json;
using System.Text.Json.Serialization;

namespace Bit.BevTools;

/// <summary>
/// What the panel sends to and reads from the page hub that JS interop can't serialize by reflection in a Native AOT app:
/// a list of structs and a dictionary of numbers.
/// </summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(BevToolsDomLocation))]
[JsonSerializable(typeof(BevToolsAppStorage))]
internal sealed partial class BevToolsPanelJsonContext : JsonSerializerContext;
