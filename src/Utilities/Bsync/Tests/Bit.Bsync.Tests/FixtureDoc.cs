using System.Text.Json;
using System.Text.Json.Serialization;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

/// <summary>A document type exercising the JSON rules of docs/protocol.md.</summary>
public sealed class FixtureDoc : IBsyncEntity
{
    public string Id { get; set; } = string.Empty;

    public BsyncHlcTimestamp UpdatedAt { get; set; }

    public bool Deleted { get; set; }

    public string? Title { get; set; }

    public decimal Amount { get; set; }

    public DateTimeOffset? Due { get; set; }

    public List<string> Tags { get; set; } = [];

    /// <summary>Fields unknown to this client; preserved so a full-document write does not erase them (I17).</summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Unknown { get; set; }
}
