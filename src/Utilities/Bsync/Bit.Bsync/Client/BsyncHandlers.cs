using Microsoft.Extensions.Logging;

namespace Bit.Bsync;

/// <summary>
/// Raises application-facing events one handler at a time: a handler that throws (for example a UI update off its
/// dispatcher) is logged and skipped, so the other handlers still run and the sync loop never sees the exception.
/// </summary>
internal static partial class BsyncHandlers
{
    public static void Raise(Action? handlers, ILogger logger, string source, string name)
    {
        if (handlers is null) return;
        foreach (var handler in Delegate.EnumerateInvocationList(handlers))
        {
            try
            {
                handler();
            }
            catch (Exception error)
            {
                HandlerFailed(logger, name, source, error);
            }
        }
    }

    public static void Raise<T>(Action<T>? handlers, T argument, ILogger logger, string source, string name)
    {
        if (handlers is null) return;
        foreach (var handler in Delegate.EnumerateInvocationList(handlers))
        {
            try
            {
                handler(argument);
            }
            catch (Exception error)
            {
                HandlerFailed(logger, name, source, error);
            }
        }
    }

    [LoggerMessage(EventId = 4, EventName = "SyncHandlerFailed", Level = LogLevel.Error, Message = "Sync ({Source}): a {Event} handler threw; the other handlers and replication go on.")]
    private static partial void HandlerFailed(ILogger logger, string @event, string source, Exception error);
}
