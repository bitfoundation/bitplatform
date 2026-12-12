using System.Text.Json;
using System.Text.Json.Serialization;

namespace Bit.BevTools;

/// <summary>
/// BevTools' own types it writes or reads as JSON: the panel's preferences, the prerendering summary, and what the panel
/// sends to and reads from the page hub that JS interop can't serialize by reflection in a Native AOT app (a list of
/// structs, a dictionary of numbers).
/// </summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(BevToolsPanel.Prefs))]
[JsonSerializable(typeof(BevToolsPrerenderSummary))]
[JsonSerializable(typeof(BevToolsDomLocation))]
[JsonSerializable(typeof(BevToolsAppStorage))]
internal sealed partial class BevToolsJsonContext : JsonSerializerContext;
