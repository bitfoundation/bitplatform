using System.Text.Json.Serialization;
using Microsoft.JSInterop;

namespace Bit.Bsync.Tests.BrowserHost;

public sealed record DocumentView(string Id, string Title, bool Deleted, bool Dirty);
