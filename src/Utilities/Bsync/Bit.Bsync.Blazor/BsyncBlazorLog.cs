using Microsoft.Extensions.Logging;

namespace Bit.Bsync;

/// <summary>Structured log messages of the Blazor integration.</summary>
internal static partial class BsyncBlazorLog
{
    [LoggerMessage(EventId = 1, EventName = "SyncSharedScope", Level = LogLevel.Warning, Message = "Every user of the server-connected {Collection} collection shares the scope '{Scope}' (anonymous users allowed: {AllowAnonymous}). Resolve the scope from a tenant or user claim unless all users may read and write the same data.")]
    public static partial void SharedScope(ILogger logger, string collection, string scope, bool allowAnonymous);
}
