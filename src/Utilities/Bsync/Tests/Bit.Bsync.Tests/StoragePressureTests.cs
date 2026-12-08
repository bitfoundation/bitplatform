using Bit.Bsync.Tests.TestSupport;
using Microsoft.Extensions.Time.Testing;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

/// <summary>
/// E3: a session reports the platform's storage estimate and warns when the origin is nearly full, and asks again for
/// persistent storage on an interval after a refusal, since browsers grant it later.
/// </summary>
[TestClass]
public sealed class StoragePressureTests
{
    [TestMethod(DisplayName = "E3: the status carries the storage estimate, warns near the quota, and persistence is asked for again after its interval")]
    public async Task StoragePressureIsReported()
    {
        var server = InMemorySyncServerRef.Create(BsyncSystemPhysicalClock.Instance);
        var time = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var asked = 0;
        await using var session = new BsyncSession<Note>(new BsyncSessionOptions<Note>
        {
            Cloner = NoteJson.Clone,
            OpenReplica = (account, _) => Task.FromResult(new BsyncLocalReplica<Note>(new BsyncInMemoryLocalStore<Note>(NoteJson.Clone), account)
            {
                PersistentStorage = false,
                EstimateStorage = _ => Task.FromResult<BsyncStorageEstimate?>(new BsyncStorageEstimate(90, 100)),
                RequestPersistence = _ => Task.FromResult(Interlocked.Increment(ref asked) >= 1),
            }),
            CreateTransport = _ => new ServerRefTransport(server),
            Interval = TimeSpan.FromMinutes(10),
            PersistenceRetryInterval = TimeSpan.FromHours(1),
            TimeProvider = time,
        });

        await session.GetEngineAsync("alice");
        await WaitAsync(() => session.Status.Storage is not null);
        Assert.AreEqual(new BsyncStorageEstimate(90, 100), session.Status.Storage);
        Assert.IsTrue(session.Status.StorageNearlyFull);
        Assert.AreEqual((false, 0), (session.Status.PersistentStorage, Volatile.Read(ref asked))); // opening already asked

        for (var i = 0; i < 7 && session.Status.PersistentStorage != true; i++)
        {
            time.Advance(TimeSpan.FromMinutes(10)); // idle runs; the seventh is past the retry interval
            await Task.Delay(100);
        }

        await WaitAsync(() => session.Status.PersistentStorage == true);
        Assert.AreEqual(1, Volatile.Read(ref asked));
    }

    private static async Task WaitAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (!condition())
        {
            Assert.IsTrue(DateTime.UtcNow < deadline, "Timed out waiting for the session.");
            await Task.Delay(20);
        }
    }
}
