using System.Text.Json;
using System.Text.Json.Serialization;

namespace Bit.Bsync.SizeProbes;

/// <summary>The one synchronized document of the Bsync probes.</summary>
public sealed class ProbeNote : IBsyncEntity
{
    public string Id { get; set; } = Guid.CreateVersion7().ToString("N");

    public BsyncHlcTimestamp UpdatedAt { get; set; }

    public bool Deleted { get; set; }

    public string Text { get; set; } = string.Empty;

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Unknown { get; set; }
}
