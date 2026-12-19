using Microsoft.Extensions.Logging;

namespace Bit.Bsync;

/// <summary>Structured log messages for the endpoints. Bodies, document ids and principals are never logged.</summary>
internal static partial class BsyncServerLog
{
    [LoggerMessage(EventId = 1, EventName = "SyncRequestRefused", Message = "Sync {Endpoint} for '{Collection}' refused: {Status} {Code} {Reason}")]
    public static partial void Refused(ILogger logger, LogLevel level, string collection, string endpoint, int status, string code, string? reason);

    [LoggerMessage(EventId = 2, EventName = "SyncAuthorityFailed", Level = LogLevel.Error, Message = "Sync {Endpoint} for '{Collection}' failed in the authority.")]
    public static partial void AuthorityFailed(ILogger logger, string collection, string endpoint, Exception error);

    [LoggerMessage(EventId = 4, EventName = "SyncPushRepeatedlyUnavailable", Level = LogLevel.Warning, Message = "The same push for '{Collection}' (request {Request}) was answered 503 {Count} times in a row; a replica keeps resending it. Find the cause in the earlier authority errors.")]
    public static partial void RepeatedlyUnavailable(ILogger logger, string collection, string request, int count);

    [LoggerMessage(EventId = 3, EventName = "SyncSharedScope", Level = LogLevel.Warning, Message = "Every caller of the Bsync routes '{Route}' shares the scope '{Scope}' (anonymous callers allowed: {AllowAnonymous}). Resolve the scope from a tenant or user claim unless all callers may read and write the same data.")]
    public static partial void SharedScope(ILogger logger, string route, string scope, bool allowAnonymous);
}
