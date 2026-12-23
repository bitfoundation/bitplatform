using System.Text.Json.Serialization;
using Bit.Bsync;

[JsonSerializable(typeof(CrashNote))]
public sealed partial class CrashJson : JsonSerializerContext;
