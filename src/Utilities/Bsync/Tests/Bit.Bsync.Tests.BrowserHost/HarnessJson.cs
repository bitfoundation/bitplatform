using System.Text.Json.Serialization;
using Microsoft.JSInterop;

namespace Bit.Bsync.Tests.BrowserHost;

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(List<CaseResult>))]
[JsonSerializable(typeof(SyncSummary))]
[JsonSerializable(typeof(List<DocumentView>))]
internal sealed partial class HarnessJson : JsonSerializerContext;
