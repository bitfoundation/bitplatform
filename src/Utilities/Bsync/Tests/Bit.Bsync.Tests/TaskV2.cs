using System.Text.Json;
using System.Text.Json.Serialization;
using Bit.Bsync.Tests.Sqlite;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

/// <summary>Version 2 renamed "title" to "heading" and added "done"; it upgrades version 1 documents when reading them.</summary>
public sealed class TaskV2 : IBsyncEntity, IJsonOnDeserialized
{
    public string Id { get; set; } = string.Empty;

    public BsyncHlcTimestamp UpdatedAt { get; set; }

    public bool Deleted { get; set; }

    public string Heading { get; set; } = string.Empty;

    public bool Done { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Unknown { get; set; }

    void IJsonOnDeserialized.OnDeserialized()
    {
        if (BsyncDocumentUpgrade.TryTake(Unknown, "Title", out var title) && Heading.Length == 0)
        {
            Heading = title.GetString() ?? string.Empty;
        }
    }
}
