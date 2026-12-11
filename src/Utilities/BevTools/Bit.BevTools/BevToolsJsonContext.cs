using System.Text.Json;
using System.Text.Json.Serialization;

namespace Bit.BevTools;

/// <summary>BevTools' own types it writes as JSON: the panel's preferences and the prerendering summary.</summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(BevToolsPanel.Prefs))]
[JsonSerializable(typeof(BevToolsPrerenderSummary))]
internal sealed partial class BevToolsJsonContext : JsonSerializerContext;
