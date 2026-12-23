using System.Text.Json;
using System.Text.Json.Serialization;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

public sealed class Card : IBsyncEntity
{
    public string Id { get; set; } = "c1";

    public BsyncHlcTimestamp UpdatedAt { get; set; }

    public bool Deleted { get; set; }

    public string Title { get; set; } = string.Empty;

    public List<string> Tags { get; set; } = [];

    public Address Address { get; set; } = new();

    public int Views { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Due { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Unknown { get; set; }
}
