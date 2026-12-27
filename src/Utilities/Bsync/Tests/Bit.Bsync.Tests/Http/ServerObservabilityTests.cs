using System.Collections.Concurrent;
using System.Diagnostics.Metrics;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.Http;

/// <summary>Phase 10: server-side logs and metrics (docs/guide.md#observability).</summary>
[TestClass]
public sealed class ServerObservabilityTests
{
    private sealed class Logs : ILoggerProvider, ILogger
    {
        public ConcurrentQueue<(LogLevel Level, string Category, string Message, Exception? Error)> Entries { get; } = new();

        private string _category = string.Empty;

        public ILogger CreateLogger(string categoryName) => new Logs { _category = categoryName, Sink = Entries };

        private ConcurrentQueue<(LogLevel, string, string, Exception?)>? Sink { get; init; }

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Sink?.Enqueue((logLevel, _category, formatter(state, exception), exception));

        public void Dispose()
        {
        }
    }

    /// <summary>An authority whose push fails unexpectedly (a database outage, a bug).</summary>
    private sealed class Broken(InMemorySyncServerRef inner) : IBsyncAuthority<Note>
    {
        public BsyncAuthorityLimits Limits => inner.Server.Limits;

        public Task<BsyncPullResult<Note>> PullAsync(BsyncCallContext context, BsyncPullRequest request, CancellationToken cancellationToken = default) =>
            inner.Server.PullAsync(context, request, cancellationToken);

        public Task<BsyncPushResult<Note>> PushAsync(BsyncCallContext context, BsyncPushRequest<Note> request, CancellationToken cancellationToken = default) =>
            throw Error;

        public Exception Error { get; init; } = new InvalidOperationException("connection to the database lost: secret connection string");
    }

    [TestMethod(DisplayName = "I08: the cause of an outage that the authority reports as unavailable is logged as an authority failure")]
    public async Task CauseOfAnOutageIsLogged()
    {
        var logs = new Logs();
        var cause = new TimeoutException("secret server name");
        await using var host = await SyncTestHost.StartAsync(new Broken(InMemorySyncServerRef.Create())
        {
            Error = new BsyncTransportException(BsyncErrorCodes.Unavailable, "The database is temporarily unavailable.", isTransient: true, innerException: cause),
        }, logs: logs);

        var error = await Assert.ThrowsExactlyAsync<BsyncTransportException>(() => host.Transport().PushAsync(new BsyncPushRequest<Note>(
            [new BsyncPushOperation<Note>(Guid.NewGuid().ToString("N"), "n1", null, new Note { Id = "n1" })])));

        Assert.AreEqual(BsyncErrorCodes.Unavailable, error.ErrorCode);
        Assert.DoesNotContain("secret", error.Message, StringComparison.Ordinal);
        Assert.AreSame(cause, Assert.ContainsSingle(e => e.Level == LogLevel.Error, logs.Entries).Error);
    }

    [TestMethod(DisplayName = "I08: an unexpected authority failure is logged and answered as a retryable 503, without leaking details")]
    public async Task AuthorityFailureIsRetryable()
    {
        var logs = new Logs();
        await using var host = await SyncTestHost.StartAsync(new Broken(InMemorySyncServerRef.Create()), logs: logs);

        var error = await Assert.ThrowsExactlyAsync<BsyncTransportException>(() => host.Transport().PushAsync(new BsyncPushRequest<Note>(
            [new BsyncPushOperation<Note>(Guid.NewGuid().ToString("N"), "n1", null, new Note { Id = "n1", Title = "body text" })])));

        Assert.AreEqual((BsyncErrorCodes.Unavailable, true, 503), (error.ErrorCode, error.IsTransient, error.StatusCode));
        Assert.DoesNotContain("secret", error.Message, StringComparison.Ordinal);
        var failure = Assert.ContainsSingle(e => e.Level == LogLevel.Error, logs.Entries);
        Assert.AreEqual("Bsync.Server", failure.Category);
        Assert.IsExactInstanceOfType<InvalidOperationException>(failure.Error);
        Assert.DoesNotContain(e => e.Message.Contains("body text", StringComparison.Ordinal) || e.Message.Contains("n1", StringComparison.Ordinal), logs.Entries);
    }

    [TestMethod(DisplayName = "Requests and push outcomes are counted by collection, endpoint and code; refusals are logged with their code")]
    public async Task RequestsAreCounted()
    {
        var measurements = new ConcurrentQueue<(string Instrument, Dictionary<string, object?> Tags)>();
        using var listener = new MeterListener
        {
            InstrumentPublished = (instrument, l) =>
            {
                if (instrument.Meter.Name == BsyncEndpoints.MeterName)
                {
                    l.EnableMeasurementEvents(instrument);
                }
            },
        };
        listener.SetMeasurementEventCallback<long>((instrument, _, tags, _) =>
        {
            var copy = new Dictionary<string, object?>(StringComparer.Ordinal);
            foreach (var tag in tags)
            {
                copy[tag.Key] = tag.Value;
            }

            measurements.Enqueue((instrument.Name, copy));
        });
        listener.Start();

        var logs = new Logs();
        var collection = "notes";
        await using var host = await SyncTestHost.StartAsync(new RefAuthority(InMemorySyncServerRef.Create(BsyncSystemPhysicalClock.Instance)), logs: logs);
        var engine = new BsyncEngine<Note>(new BsyncInMemoryLocalStore<Note>(NoteJson.Clone), host.Transport(), new BsyncHybridLogicalClock("c"), NoteJson.Clone);
        await engine.WriteAsync(new Note { Id = "n1" });
        await engine.SyncAsync();
        await Assert.ThrowsExactlyAsync<BsyncTransportException>(() => host.Transport(schemaId: "notes-v0").PullAsync(new BsyncPullRequest(BsyncCheckpoint.Start, 1)));

        // The listener is process-wide: other tests' hosts also map "notes", so look for at least these measurements.
        Assert.Contains(m => m.Instrument == "bsync.server.requests" && Equals(m.Tags["bsync.endpoint"], "pull") && Equals(m.Tags["bsync.result"], "ok") && Equals(m.Tags["bsync.collection"], collection), measurements);
        Assert.Contains(m => m.Instrument == "bsync.server.requests" && Equals(m.Tags["bsync.endpoint"], "push") && Equals(m.Tags["bsync.result"], "ok"), measurements);
        Assert.Contains(m => m.Instrument == "bsync.server.requests" && Equals(m.Tags["bsync.result"], BsyncErrorCodes.UpgradeRequired), measurements);
        Assert.Contains(m => m.Instrument == "bsync.server.push.operations" && Equals(m.Tags["bsync.outcome"], nameof(BsyncPushOutcomeKind.Accepted)), measurements);
        Assert.Contains(e => e.Level == LogLevel.Information && e.Message.Contains(BsyncErrorCodes.UpgradeRequired, StringComparison.Ordinal), logs.Entries);
    }
}
