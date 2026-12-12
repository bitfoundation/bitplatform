using Microsoft.Extensions.Logging;

namespace Bit.Bsync.Samples.Maui;

/// <summary>Writes Bsync's own log categories (<c>Bsync.*</c>) to logcat under the tag <c>Bsync</c>, for the emulator runs.</summary>
internal sealed class LogcatLoggerProvider : ILoggerProvider
{
    public ILogger CreateLogger(string categoryName) => new Logger(categoryName);

    public void Dispose() { }

    private sealed class Logger(string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Information && category.StartsWith("Bsync", StringComparison.Ordinal);

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel)) return;
            var message = $"{category}: {formatter(state, exception)}{(exception is null ? "" : $" ({exception.GetType().Name}: {exception.Message})")}";
            if (logLevel >= LogLevel.Warning) Android.Util.Log.Warn("Bsync", message);
            else Android.Util.Log.Info("Bsync", message);
        }
    }
}
