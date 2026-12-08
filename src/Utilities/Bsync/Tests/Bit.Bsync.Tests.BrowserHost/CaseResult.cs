using System.Text.Json.Serialization;
using Microsoft.JSInterop;

namespace Bit.Bsync.Tests.BrowserHost;

public sealed record CaseResult(string Name, bool Passed, string? Error);
