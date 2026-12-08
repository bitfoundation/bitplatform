using System.Text.Json.Serialization;
using Microsoft.JSInterop;

namespace Bit.Bsync.Tests.BrowserHost;

public sealed record SyncSummary(int Pulled, int Pushed, int Conflicts, bool Complete, bool Reset, int Missing);
