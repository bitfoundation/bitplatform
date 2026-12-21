using System;
using System.Collections.Generic;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Bit.BlazorUI.Tests;

/// <summary>
/// A logger factory that keeps the warnings it is handed, so a test of a component used in a way it cannot work with
/// can tell that it reported the misuse (BitDiagnostics.ReportMisuse) rather than throw, and that it did so only once.
/// </summary>
public sealed class TestMisuseLog : ILoggerFactory
{
    public List<string> Warnings { get; } = [];

    /// <summary>
    /// Registers a new log as the <see cref="ILoggerFactory"/> of the given services, before the first render.
    /// </summary>
    public static TestMisuseLog AddTo(BunitServiceProvider services)
    {
        var log = new TestMisuseLog();

        services.AddSingleton<ILoggerFactory>(log);

        return log;
    }

    public ILogger CreateLogger(string categoryName) => new Logger(this);

    public void AddProvider(ILoggerProvider provider) { }

    public void Dispose() { }

    private sealed class Logger(TestMisuseLog log) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (logLevel != LogLevel.Warning) return;

            lock (log.Warnings)
            {
                log.Warnings.Add(formatter(state, exception));
            }
        }
    }
}
