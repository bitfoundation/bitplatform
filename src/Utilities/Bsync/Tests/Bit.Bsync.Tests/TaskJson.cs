using System.Text.Json.Serialization;
using Bit.Bsync.Tests.Sqlite;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

[JsonSerializable(typeof(TaskV1))]
[JsonSerializable(typeof(TaskV2))]
public sealed partial class TaskJson : JsonSerializerContext;
