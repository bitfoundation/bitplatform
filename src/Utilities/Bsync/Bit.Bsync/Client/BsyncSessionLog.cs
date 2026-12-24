using Microsoft.Extensions.Logging;

namespace Bit.Bsync;

/// <summary>Structured, allocation-free log messages for <see cref="BsyncSession{TDocument}"/>.</summary>
internal static partial class BsyncSessionLog
{
    [LoggerMessage(EventId = 1, EventName = "SyncStateChanged", Message = "Sync ({Host}) {Previous} -> {State}; {Pending} pending. {Detail}")]
    public static partial void StateChanged(ILogger logger, LogLevel level, string host, BsyncState previous, BsyncState state, int pending, string? detail);

    [LoggerMessage(EventId = 2, EventName = "SyncProtocolError", Level = LogLevel.Error, Message = "Sync ({Host}) stopped: the server sent an invalid response.")]
    public static partial void ProtocolError(ILogger logger, string host, Exception error);

    [LoggerMessage(EventId = 3, EventName = "SyncUnexpectedError", Level = LogLevel.Error, Message = "Sync ({Host}) stopped by an unexpected error.")]
    public static partial void UnexpectedError(ILogger logger, string host, Exception error);

    // EventId 4 is BsyncHandlers.HandlerFailed, which logs through the same loggers.

    [LoggerMessage(EventId = 5, EventName = "SyncStatusFailed", Level = LogLevel.Error, Message = "Sync ({Host}) could not update its status; replication goes on.")]
    public static partial void StatusFailed(ILogger logger, string host, Exception error);

    [LoggerMessage(EventId = 6, EventName = "SyncLoopFaulted", Level = LogLevel.Error, Message = "Sync ({Host}): a replication task had failed when it was stopped; its lease and replica are released anyway.")]
    public static partial void LoopFaulted(ILogger logger, string host, Exception error);

    [LoggerMessage(EventId = 7, EventName = "SyncNotifyFailed", Level = LogLevel.Warning, Message = "Sync ({Host}) could not record a committed local write; the write is kept and the next sync uploads it.")]
    public static partial void NotifyFailed(ILogger logger, string host, Exception error);
}
