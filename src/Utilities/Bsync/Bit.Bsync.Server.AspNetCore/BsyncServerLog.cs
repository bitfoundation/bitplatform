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

    [LoggerMessage(EventId = 5, EventName = "SyncHintsBypassReadFilter", Level = LogLevel.Warning, Message = "Hints for '{Collection}' wake every hint stream of a scope on every commit: the authority filters reads with CanRead but has no read membership (Readers and PrincipalKey), so each caller learns when anyone in its scope writes, though never what. If that timing is sensitive, express the read rule as read membership or sync rules, or set BsyncEndpointOptions.Hints to false.")]
    public static partial void HintsBypassReadFilter(ILogger logger, string collection);

    [LoggerMessage(EventId = 6, EventName = "SyncHintsWithoutSubscriptions", Level = LogLevel.Warning, Message = "Hint streams of '{Collection}' (sync rules) that name no subscriptions wake on every commit of the caller's scope, so the caller learns when anyone in its scope writes, though never what. Clients of releases before hint subscriptions name none. Once every client is of a release that sends them, set BsyncEndpointOptions.RequireHintSubscriptions to true; or set Hints to false.")]
    public static partial void HintsWithoutSubscriptions(ILogger logger, string collection);
}
