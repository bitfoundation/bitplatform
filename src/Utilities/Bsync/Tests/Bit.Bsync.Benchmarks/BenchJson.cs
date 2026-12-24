using System.Text.Json.Serialization;
using BenchmarkDotNet.Engines;
using BenchmarkDotNet.Running;
using Bit.Bsync;

[JsonSerializable(typeof(BenchDocument))]
public sealed partial class BenchJson : JsonSerializerContext;
