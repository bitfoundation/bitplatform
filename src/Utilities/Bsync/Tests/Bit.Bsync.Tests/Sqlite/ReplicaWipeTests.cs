using Bit.Bsync.Tests.TestSupport;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.Sqlite;

/// <summary>Task G3: deleting an account's replica from the device (sign-out on a shared device), and storage persistence.</summary>
[TestClass]
public sealed class ReplicaWipeTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("bsync-wipe-").FullName;

    public void Dispose()
    {
        foreach (var path in Directory.EnumerateFiles(_directory, "*.db")) BsyncSqliteStorePool.Release(path);
        Directory.Delete(_directory, recursive: true);
    }

    private BsyncSession<Note> Session(InMemorySyncServerRef server, string collection, BsyncCoordinator? coordinator = null, Func<string, CancellationToken, Task>? delete = null) =>
        new(new BsyncSessionOptions<Note>
        {
            Cloner = NoteJson.Clone,
            OpenReplica = async (account, cancellationToken) =>
            {
                var store = await BsyncSqliteLocalStore<Note>.OpenAsync(
                    new BsyncSqliteLocalStoreOptions { DataSource = DatabasePath(account), Collection = collection },
                    NoteJsonContext.Default.Note,
                    cancellationToken);
                return new BsyncLocalReplica<Note>(store, $"{account}-{collection}");
            },
            CreateTransport = _ => new ServerRefTransport(server),
            DeleteReplica = delete ?? ((account, cancellationToken) => BsyncSqliteStorePool.DeleteDatabaseAsync(DatabasePath(account), cancellationToken)),
            Coordination = coordinator is null ? null : new BsyncCoordination(coordinator, collection),
            Interval = TimeSpan.FromMinutes(10),
        });

    private string DatabasePath(string account) => Path.Combine(_directory, $"{account}.db");

    [TestMethod(DisplayName = "G3 I07: two collections in one database are closed together and the account's files are removed; other accounts and the server are untouched")]
    public async Task CoordinatedWipeRemovesFiles()
    {
        var server = InMemorySyncServerRef.Create(BsyncSystemPhysicalClock.Instance);
        await using var coordinator = new BsyncCoordinator();
        await using var notes = Session(server, "notes", coordinator);
        await using var drafts = Session(server, "drafts", coordinator);
        var notesEngine = await notes.GetEngineAsync("alice");
        await notesEngine.WriteAsync(new Note { Id = "n1" });
        await (await drafts.GetEngineAsync("alice")).WriteAsync(new Note { Id = "d1" });
        await notesEngine.SyncAsync();
        await using (var bobs = Session(server, "notes"))
        {
            await (await bobs.GetEngineAsync("bob")).WriteAsync(new Note { Id = "b1" });
        }

        await coordinator.DeleteReplicasAsync("alice");

        Assert.IsEmpty(Directory.EnumerateFiles(_directory, "alice.db*"));
        Assert.IsTrue(File.Exists(DatabasePath("bob")));
        Assert.AreEqual(BsyncState.Stopped, notes.Status.State);
        var reopened = await BsyncSqliteLocalStore<Note>.OpenAsync(new BsyncSqliteLocalStoreOptions { DataSource = DatabasePath("alice"), Collection = "drafts" }, NoteJsonContext.Default.Note);
        Assert.IsEmpty(await reopened.QueryAsync(includeDeleted: true)); // a new, empty database
        Assert.IsNotNull(server.Server.GetVersion("n1")); // never deleted from the server
    }

    [TestMethod(DisplayName = "G3: deleting the replica of the open account stops replication first; deleting another account's leaves the open one running")]
    public async Task WipeWhileRunning()
    {
        var server = InMemorySyncServerRef.Create(BsyncSystemPhysicalClock.Instance);
        var deleted = new List<string>();
        await using var session = Session(server, "notes", delete: (account, cancellationToken) =>
        {
            deleted.Add(account);
            return BsyncSqliteStorePool.DeleteDatabaseAsync(DatabasePath(account), cancellationToken);
        });
        await (await session.GetEngineAsync("carol")).WriteAsync(new Note { Id = "c1" });

        await session.DeleteReplicaAsync("dave");
        Assert.AreEqual("carol", session.Account);

        await session.DeleteReplicaAsync("carol");

        Assert.AreSequenceEqual(["dave", "carol"], deleted);
        Assert.IsNull(session.Account);
        Assert.IsFalse(File.Exists(DatabasePath("carol")));
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => new BsyncSession<Note>(new BsyncSessionOptions<Note>
        {
            Cloner = NoteJson.Clone,
            OpenReplica = (_, _) => Task.FromResult(new BsyncLocalReplica<Note>(new BsyncInMemoryLocalStore<Note>(NoteJson.Clone), "n")),
            CreateTransport = _ => new ServerRefTransport(server),
        }).DeleteReplicaAsync("carol"));
    }

    [TestMethod(DisplayName = "G3: the status reports whether the platform granted persistent storage")]
    public async Task PersistenceIsReported()
    {
        var server = InMemorySyncServerRef.Create(BsyncSystemPhysicalClock.Instance);
        await using var session = new BsyncSession<Note>(new BsyncSessionOptions<Note>
        {
            Cloner = NoteJson.Clone,
            OpenReplica = (account, _) => Task.FromResult(new BsyncLocalReplica<Note>(new BsyncInMemoryLocalStore<Note>(NoteJson.Clone), account) { PersistentStorage = account == "granted" }),
            CreateTransport = _ => new ServerRefTransport(server),
            Interval = TimeSpan.FromMinutes(10),
        });

        Assert.IsNull(session.Status.PersistentStorage);
        await session.GetEngineAsync("refused");
        Assert.IsFalse(session.Status.PersistentStorage);
        await session.GetEngineAsync("granted");
        Assert.IsTrue(session.Status.PersistentStorage);
        await session.StopAsync();
        Assert.IsNull(session.Status.PersistentStorage);
    }
}
