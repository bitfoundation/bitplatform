using Bit.Bsync.Tests.TestSupport;
using Microsoft.Extensions.Time.Testing;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

/// <summary>
/// Retry and backoff delays are measured on the monotonic timestamp of the <see cref="TimeProvider"/>: a wall clock set
/// back or forward (by the user, or by time synchronization) neither stalls nor skips a retry.
/// </summary>
[TestClass]
public sealed class MonotonicRetryTests
{
    /// <summary>A wall clock that goes one hour back every time it is read; its timestamps run normally.</summary>
    private sealed class RewindingClock : TimeProvider
    {
        private long _reads;

        public override DateTimeOffset GetUtcNow() => base.GetUtcNow() - TimeSpan.FromHours(Interlocked.Increment(ref _reads));
    }

    /// <summary>Fails its first pull as the server would with Retry-After, then serves the in-memory server.</summary>
    private sealed class RetryAfterOnce(IBsyncTransport<Note> inner, TimeSpan retryAfter) : IBsyncTransport<Note>
    {
        public int Pulls;

        public Task<BsyncPullResult<Note>> PullAsync(BsyncPullRequest request, CancellationToken cancellationToken = default) =>
            Interlocked.Increment(ref Pulls) == 1
                ? throw new BsyncTransportException(BsyncErrorCodes.Unavailable, "busy", isTransient: true, retryAfter: retryAfter)
                : inner.PullAsync(request, cancellationToken);

        public Task<BsyncPushResult<Note>> PushAsync(BsyncPushRequest<Note> request, CancellationToken cancellationToken = default) => inner.PushAsync(request, cancellationToken);

        public IAsyncEnumerable<BsyncStreamEvent<Note>> StreamAsync(BsyncCheckpoint since, CancellationToken cancellationToken = default) => inner.StreamAsync(since, cancellationToken);
    }

    [TestMethod(DisplayName = "A session retries after Retry-After even when the wall clock goes back meanwhile")]
    public async Task RetryAfterIsNotStalledByAWallClockGoingBack()
    {
        var server = InMemorySyncServerRef.Create();
        var transport = new RetryAfterOnce(new BsyncInProcessTransport<Note>(server.Server), TimeSpan.FromMilliseconds(100));
        await using var session = new BsyncSession<Note>(new()
        {
            OpenReplica = (_, _) => Task.FromResult(new BsyncLocalReplica<Note>(new BsyncInMemoryLocalStore<Note>(NoteJson.Clone), "node")),
            CreateTransport = _ => transport,
            Cloner = NoteJson.Clone,
            Interval = TimeSpan.FromHours(1),
            TimeProvider = new RewindingClock(),
        });

        await session.GetEngineAsync("account");
        for (var attempt = 0; attempt < 250 && Volatile.Read(ref transport.Pulls) < 2; attempt++)
        {
            await Task.Delay(20);
        }

        Assert.IsGreaterThanOrEqualTo(2, Volatile.Read(ref transport.Pulls));
    }

    [TestMethod(DisplayName = "I08: a Retry-After that ends late (a suspended device) counts all the time that passed against the rest of the backoff")]
    public async Task LateRetryAfterCountsAgainstTheBackoff()
    {
        var server = InMemorySyncServerRef.Create();
        var transport = new RetryAfterOnce(new BsyncInProcessTransport<Note>(server.Server), TimeSpan.FromSeconds(1));
        var time = new FakeTimeProvider();
        await using var session = new BsyncSession<Note>(new()
        {
            OpenReplica = (_, _) => Task.FromResult(new BsyncLocalReplica<Note>(new BsyncInMemoryLocalStore<Note>(NoteJson.Clone), "node")),
            CreateTransport = _ => transport,
            Cloner = NoteJson.Clone,
            Interval = TimeSpan.FromHours(1),
            MinBackoff = TimeSpan.FromMinutes(1),
            MaxBackoff = TimeSpan.FromMinutes(1),
            TimeProvider = time,
        });

        await session.GetEngineAsync("account");
        for (var attempt = 0; attempt < 250 && session.Status.State != BsyncState.Offline; attempt++)
        {
            await Task.Delay(20);
        }

        await Task.Delay(100); // the session is waiting now
        time.Advance(TimeSpan.FromMinutes(2)); // past the Retry-After and the whole backoff at once
        for (var attempt = 0; attempt < 250 && Volatile.Read(ref transport.Pulls) < 2; attempt++)
        {
            await Task.Delay(20);
        }

        Assert.AreEqual(2, Volatile.Read(ref transport.Pulls));
    }

    [TestMethod(DisplayName = "C3: the coordinator's shared backoff ends after its duration even when the wall clock went back")]
    public async Task SharedBackoffIsNotStalledByAWallClockGoingBack()
    {
        await using var coordinator = new BsyncCoordinator(new() { SharedBackoff = TimeSpan.FromMilliseconds(50), TimeProvider = new RewindingClock() });
        await using var session = new BsyncSession<Note>(new()
        {
            Coordination = new(coordinator, "notes"),
            OpenReplica = (_, _) => Task.FromResult(new BsyncLocalReplica<Note>(new BsyncInMemoryLocalStore<Note>(NoteJson.Clone), "node")),
            CreateTransport = _ => throw new InvalidOperationException(),
            Cloner = NoteJson.Clone,
        });

        await Assert.ThrowsExactlyAsync<BsyncTransportException>(() => coordinator.RunAsync(
            "notes", _ => throw new BsyncTransportException(BsyncErrorCodes.Unavailable, "down", isTransient: true), CancellationToken.None));
        await Task.Delay(200);

        var result = await coordinator.RunAsync("notes", _ => Task.FromResult(default(BsyncResult)), CancellationToken.None);

        Assert.AreEqual(default(BsyncResult), result);
    }
}
