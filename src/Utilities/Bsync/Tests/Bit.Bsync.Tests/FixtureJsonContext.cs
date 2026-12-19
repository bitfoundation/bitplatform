using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(BsyncPullRequest))]
[JsonSerializable(typeof(BsyncPullResult<FixtureDoc>))]
[JsonSerializable(typeof(BsyncPushRequest<FixtureDoc>))]
[JsonSerializable(typeof(BsyncPushResult<FixtureDoc>))]
public sealed partial class FixtureJsonContext : JsonSerializerContext;
