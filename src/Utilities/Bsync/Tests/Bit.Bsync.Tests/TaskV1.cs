using System.Text.Json;
using System.Text.Json.Serialization;
using Bit.Bsync.Tests.Sqlite;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

/// <summary>Version 1 of an application's document: a "title".</summary>
public sealed class TaskV1 : IBsyncEntity
{
    public string Id { get; set; } = string.Empty;

    public BsyncHlcTimestamp UpdatedAt { get; set; }

    public bool Deleted { get; set; }

    public string Title { get; set; } = string.Empty;

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Unknown { get; set; }
}
