using System.Text;
using System.Text.Json.Serialization;
using Bit.BlazeDb;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.BlazeDbStore;

/// <summary>The second collection of <see cref="BlazeDbEncryptionTests"/>.</summary>
[JsonSerializable(typeof(Card))]
[JsonSerializable(typeof(BsyncPullRequest))]
[JsonSerializable(typeof(BsyncPullResult<Card>))]
[JsonSerializable(typeof(BsyncPushRequest<Card>))]
[JsonSerializable(typeof(BsyncPushResult<Card>))]
internal sealed partial class BlazeDbCardJsonContext : JsonSerializerContext;

/// <summary>
/// #16054: encrypted BlazeDb replicas whose key may be locked or gone: the locked state, deletion without the key, a wrong
/// key told from damage, encrypting a plain replica and changing a key in place.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class BlazeDbEncryptionTests
{
    private static readonly byte[] Key = [.. Enumerable.Range(0, 32).Select(i => (byte)(i * 7))];
    private static readonly byte[] OtherKey = [.. Enumerable.Range(0, 32).Select(i => (byte)(i * 5 + 1))];

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "bsync-blazedb-tests", Guid.NewGuid().ToString("N"));

    [TestCleanup]
    public void DeleteFolder()
    {
        try
        {
            if (Directory.Exists(_folder))
            {
                Directory.Delete(_folder, recursive: true);
            }
        }
        catch (IOException)
        {
        }
    }

    private string Database(string account = "alice") => Path.Combine(_folder, BitBsyncStorageBlazeDb.DatabaseName(account));

    private ServiceProvider Client(Func<byte[]?>? key, BsyncCoordinator? coordinator = null, bool coordinateTasks = true)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddBitBsyncServices(bsync =>
        {
            bsync.UseHttp(new Uri("http://localhost/"))
                .UseBlazeDb(options =>
                {
                    options.Directory = _folder;
                    options.LockTimeout = TimeSpan.FromMilliseconds(200);
                    options.EncryptionKey = key is null ? null : (_, _, _) => Task.FromResult(key());
                })
                .AddCollection<Note>("notes", NoteJsonContext.Default, configure: options => options with
                {
                    StartReplication = false,
                    Coordination = coordinator is null ? null : new BsyncCoordination(coordinator, "notes"),
                });
            if (coordinator is not null)
            {
                bsync.AddCollection<Card>("tasks", BlazeDbCardJsonContext.Default, configure: options => options with
                {
                    StartReplication = false,
                    Coordination = coordinateTasks ? new BsyncCoordination(coordinator, "tasks") : null,
                });
            }
        });
        return services.BuildServiceProvider();
    }

    private async Task WriteAsync(Func<byte[]?>? key, string id, string title)
    {
        await using var provider = Client(key);
        await (await provider.GetRequiredService<BsyncSession<Note>>().GetEngineAsync("alice")).WriteAsync(new Note { Id = id, Title = title });
    }

    private async Task<string?> ReadAsync(Func<byte[]?>? key, string id)
    {
        await using var provider = Client(key);
        var record = await (await provider.GetRequiredService<BsyncSession<Note>>().GetEngineAsync("alice")).GetAsync(id);
        Assert.IsTrue(record is null or { IsDirty: true }, "A change that was never uploaded is still pending.");
        return record?.Current.Title;
    }

    private async Task<string> ReasonAsync(Func<byte[]?>? key)
    {
        await using var provider = Client(key);
        return (await Assert.ThrowsExactlyAsync<BsyncLocalStoreUnavailableException>(() => provider.GetRequiredService<BsyncSession<Note>>().GetEngineAsync("alice"))).Reason;
    }

    private bool FilesContain(string text) =>
        Directory.EnumerateFiles(Database()).Where(file => Path.GetFileName(file) != "writer.lock").Any(file => File.ReadAllBytes(file).AsSpan().IndexOf(Encoding.UTF8.GetBytes(text)) >= 0);

    [TestMethod(DisplayName = "#16054: a locked key puts the session in Locked, and using the collection after the unlock opens it")]
    public async Task LockedKeyIsAState()
    {
        await WriteAsync(() => Key, "n1", "sealed");
        byte[]? unlocked = null;
        await using var provider = Client(() => unlocked ?? throw new BsyncReplicaKeyUnavailableException(locked: true));
        var session = provider.GetRequiredService<BsyncSession<Note>>();
        var states = new List<BsyncState>();
        session.Changed += () => states.Add(session.Status.State);

        var error = await Assert.ThrowsExactlyAsync<BsyncReplicaKeyUnavailableException>(() => session.GetEngineAsync("alice"));
        Assert.IsTrue(error.Locked);
        Assert.AreEqual(BsyncState.Locked, session.Status.State);
        Assert.IsNotNull(session.Status.Detail);

        unlocked = Key;
        Assert.AreEqual("sealed", (await (await session.GetEngineAsync("alice")).GetAsync("n1"))!.Current.Title);
        Assert.AreNotEqual(BsyncState.Locked, session.Status.State);
        Assert.AreEqual(BsyncState.Locked, states[0], "The UI is told.");
    }

    [TestMethod(DisplayName = "#16054: a key that is gone, and a wrong key, need attention instead of leaving the session Starting")]
    public async Task UnavailableKeyNeedsAttention()
    {
        await WriteAsync(() => Key, "n1", "sealed");
        await using (var gone = Client(() => throw new BsyncReplicaKeyUnavailableException(locked: false)))
        {
            var session = gone.GetRequiredService<BsyncSession<Note>>();
            await Assert.ThrowsExactlyAsync<BsyncReplicaKeyUnavailableException>(() => session.GetEngineAsync("alice"));
            Assert.AreEqual(BsyncState.AttentionRequired, session.Status.State);
            await session.StopAsync();
            Assert.AreEqual(BsyncState.Stopped, session.Status.State);
        }

        await using var wrong = Client(() => OtherKey);
        var refused = wrong.GetRequiredService<BsyncSession<Note>>();
        await Assert.ThrowsExactlyAsync<BsyncLocalStoreUnavailableException>(() => refused.GetEngineAsync("alice"));
        Assert.AreEqual(BsyncState.AttentionRequired, refused.Status.State);
        Assert.Contains("key", refused.Status.Detail!);
    }

    [TestMethod(DisplayName = "#16054: the coordinator reports Locked, and deletes the account's replicas without the key")]
    public async Task CoordinatorDeletesWithoutTheKey()
    {
        await using (var coordinator = new BsyncCoordinator(new BsyncCoordinatorOptions()))
        {
            await using var writing = Client(() => Key, coordinator);
            await (await writing.GetRequiredService<BsyncSession<Note>>().GetEngineAsync("alice")).WriteAsync(new Note { Id = "n1", Title = "sealed" });
            await (await writing.GetRequiredService<BsyncSession<Card>>().GetEngineAsync("alice")).WriteAsync(new Card { Id = "t1", Title = "sealed too" });
        }

        var asked = 0;
        byte[]? unlocked = null;
        await using var shared = new BsyncCoordinator(new BsyncCoordinatorOptions());
        await using var provider = Client(() =>
        {
            asked++;
            return unlocked ?? throw new BsyncReplicaKeyUnavailableException(locked: true);
        }, shared);
        var notes = provider.GetRequiredService<BsyncSession<Note>>();
        var tasks = provider.GetRequiredService<BsyncSession<Card>>();
        await Assert.ThrowsExactlyAsync<BsyncReplicaKeyUnavailableException>(() => notes.GetEngineAsync("alice"));
        Assert.AreEqual(BsyncState.Locked, shared.Status.State);
        Assert.Contains("notes", shared.Status.Detail!);

        asked = 0;
        await shared.DeleteReplicasAsync("alice");
        Assert.AreEqual(1, asked, "The key would have told what else is in the database; it is looked for once, not needed.");
        Assert.IsFalse(Directory.Exists(Database()));
        Assert.AreEqual(BsyncState.Stopped, notes.Status.State);

        unlocked = OtherKey; // a new key: nothing of the old database is left
        Assert.AreEqual(0, (await (await notes.GetEngineAsync("alice")).QueryAsync(includeDeleted: true)).Count);
        Assert.AreEqual(0, (await (await tasks.GetEngineAsync("alice")).QueryAsync(includeDeleted: true)).Count);
        await shared.DeleteReplicasAsync("alice");
        await shared.DeleteReplicasAsync("alice"); // nothing to delete
    }

    [TestMethod(DisplayName = "#16054: a locked database that also holds a collection not being deleted stays")]
    public async Task OtherCollectionsKeepALockedDatabase()
    {
        await using (var writing = Client(() => Key, new BsyncCoordinator(new BsyncCoordinatorOptions())))
        {
            await (await writing.GetRequiredService<BsyncSession<Card>>().GetEngineAsync("alice")).WriteAsync(new Card { Id = "t1", Title = "unsynced" });
        }

        await using var coordinator = new BsyncCoordinator(new BsyncCoordinatorOptions());
        byte[]? unlocked = null;
        await using var provider = Client(() => unlocked ?? throw new BsyncReplicaKeyUnavailableException(locked: true), coordinator, coordinateTasks: false);
        var notes = provider.GetRequiredService<BsyncSession<Note>>();
        await Assert.ThrowsExactlyAsync<BsyncReplicaKeyUnavailableException>(() => coordinator.DeleteReplicasAsync("alice"));
        await Assert.ThrowsExactlyAsync<BsyncReplicaKeyUnavailableException>(() => notes.DeleteReplicaAsync("alice"));

        unlocked = Key;
        await coordinator.DeleteReplicasAsync("alice");
        Assert.AreEqual("unsynced", (await (await provider.GetRequiredService<BsyncSession<Card>>().GetEngineAsync("alice")).GetAsync("t1"))!.Current.Title);
    }

    [TestMethod(DisplayName = "#16054: the only collection of the application is deleted without its key by its session too")]
    public async Task OnlyCollectionIsDeletedWithoutItsKey()
    {
        await WriteAsync(() => Key, "n1", "sealed");
        await using var provider = Client(() => throw new BsyncReplicaKeyUnavailableException(locked: true));
        await provider.GetRequiredService<BsyncSession<Note>>().DeleteReplicaAsync("alice");
        Assert.IsFalse(Directory.Exists(Database()));
    }

    [TestMethod(DisplayName = "#16054: account deletion interrupted before the replicas were deleted completes without the key")]
    public async Task AccountDeletionResumesWithoutTheKey()
    {
        var account = new BsyncAccountScope("tests", "encryption", "alice");
        var catalog = new BsyncInMemoryOrchestrationStore();
        await using (var coordinator = new BsyncCoordinator(new BsyncCoordinatorOptions()))
        {
            await using var provider = Client(() => Key, coordinator);
            _ = provider.GetRequiredService<BsyncSession<Card>>();
            var notes = provider.GetRequiredService<BsyncSession<Note>>();
            Assert.AreEqual(BsyncAccountOpenState.Opened, (await coordinator.OpenAccountAsync(account)).State);
            await (await notes.GetEngineAsync(account.StorageKey)).WriteAsync(new Note { Id = "n1", Title = "sealed" });
            await coordinator.CloseAccountAsync();
        }

        // The journal of a deletion that stopped before its first resource.
        var journal = System.Text.Json.JsonSerializer.Serialize(new BsyncAccountDeletionJournal(1, ["collection/tasks", "collection/notes"], []), BsyncAccountLifecycleJson.Default.BsyncAccountDeletionJournal);
        Assert.IsTrue(await catalog.TryWriteAsync([new BsyncOrchestrationMutation("deleting/" + account.StorageKey, null, journal)]));
        await using var retrying = new BsyncCoordinator(new BsyncCoordinatorOptions { AccountCatalog = catalog });
        await using var locked = Client(() => throw new BsyncReplicaKeyUnavailableException(locked: true), retrying);
        _ = locked.GetRequiredService<BsyncSession<Card>>();
        _ = locked.GetRequiredService<BsyncSession<Note>>();
        Assert.IsTrue(await retrying.DeleteAccountAsync(account));
        Assert.IsFalse(Directory.Exists(Database(account.StorageKey)));
    }

    [TestMethod(DisplayName = "#16054: a wrong or missing key is reported as key, a damaged database as error")]
    public async Task WrongKeyIsNotDamage()
    {
        await WriteAsync(() => Key, "n1", "sealed");
        Assert.AreEqual("key", await ReasonAsync(() => OtherKey));
        Assert.AreEqual("key", await ReasonAsync(null));

        // A damaged check does not lock the right key out, and is written again.
        var check = Path.Combine(Database(), "bsync-key.blz");
        var bytes = await File.ReadAllBytesAsync(check);
        bytes[^1] ^= 1;
        await File.WriteAllBytesAsync(check, bytes);
        Assert.AreEqual("sealed", await ReadAsync(() => Key, "n1"));
        Assert.AreEqual("key", await ReasonAsync(() => OtherKey));

        // A database of an earlier version has no check, and gets one.
        File.Delete(check);
        Assert.AreEqual("sealed", await ReadAsync(() => Key, "n1"));
        Assert.IsTrue(File.Exists(check));

        var manifest = Path.Combine(Database(), "manifest.blz");
        bytes = await File.ReadAllBytesAsync(manifest);
        bytes[^1] ^= 1;
        await File.WriteAllBytesAsync(manifest, bytes);
        Assert.AreEqual("error", await ReasonAsync(() => Key));
    }

    [TestMethod(DisplayName = "#16054: a plain replica opened with a key is encrypted in place, pending changes included")]
    public async Task PlainReplicaIsEncryptedInPlace()
    {
        await WriteAsync(null, "n1", "unmistakable");
        Assert.IsTrue(FilesContain("unmistakable"));

        Assert.AreEqual("unmistakable", await ReadAsync(() => Key, "n1"));
        Assert.IsFalse(FilesContain("unmistakable"));
        Assert.IsFalse(Directory.EnumerateFiles(Database(), "bsync-staged-*").Any());
        await WriteAsync(() => Key, "n2", "second");
        Assert.AreEqual("unmistakable", await ReadAsync(() => Key, "n1"));
        Assert.AreEqual("second", await ReadAsync(() => Key, "n2"));
        Assert.AreEqual("key", await ReasonAsync(null));
    }

    [TestMethod(DisplayName = "#16054: a key change keeps the replica and its pending changes, and only the new key opens it")]
    public async Task KeyChangesInPlace()
    {
        await WriteAsync(() => Key, "n1", "sealed");
        await using (var provider = Client(() => Key))
        {
            var session = provider.GetRequiredService<BsyncSession<Note>>();
            await session.GetEngineAsync("alice");
            Assert.AreEqual("blocked", (await Assert.ThrowsExactlyAsync<BsyncLocalStoreUnavailableException>(() => provider.RotateBlazeDbKeyAsync("alice", Key, OtherKey))).Reason);
            await session.StopAsync();
            Assert.AreEqual("key", (await Assert.ThrowsExactlyAsync<BsyncLocalStoreUnavailableException>(() => provider.RotateBlazeDbKeyAsync("alice", OtherKey, [.. new byte[32]]))).Reason);
            await provider.RotateBlazeDbKeyAsync("alice", Key, OtherKey);
            await provider.RotateBlazeDbKeyAsync("alice", Key, OtherKey); // repeated after an interruption: nothing left to do
            await provider.RotateBlazeDbKeyAsync("nobody", Key, OtherKey);
            Assert.IsFalse(Directory.Exists(Database("nobody")));
        }

        Assert.AreEqual("key", await ReasonAsync(() => Key));
        Assert.AreEqual("sealed", await ReadAsync(() => OtherKey, "n1"));

        await WriteAsync(null, "b1", "plain", "bob");
        await using var plain = Client(null);
        Assert.AreEqual("key", (await Assert.ThrowsExactlyAsync<BsyncLocalStoreUnavailableException>(() => plain.RotateBlazeDbKeyAsync("bob", Key, OtherKey))).Reason);
    }

    private async Task WriteAsync(Func<byte[]?>? key, string id, string title, string account)
    {
        await using var provider = Client(key);
        await (await provider.GetRequiredService<BsyncSession<Note>>().GetEngineAsync(account)).WriteAsync(new Note { Id = id, Title = title });
    }

    [TestMethod(DisplayName = "#16054: a key change stopped after any of its steps leaves a database that opens with exactly one of the two keys")]
    public async Task InterruptedKeyChange()
    {
        var original = new BlazeDbInMemoryStorage();
        var sealedOriginal = await BsyncBlazeDbEncryption.SealAsync(original, Key);
        await using (var database = await OpenAsync(sealedOriginal))
        {
            var store = await StoreAsync(database);
            await store.UpdateAsync([new("n1", _ => new BsyncRecord<Note>(new Note { Id = "n1", Title = "kept" }, null, IsDirty: true) { LocalRevision = 1 })]);
        }

        await BsyncBlazeDbEncryption.WriteCheckAsync(sealedOriginal, CancellationToken.None);
        var (before, after) = (0, 0);
        for (var steps = 0; ; steps++)
        {
            var files = original.Clone();
            var failing = new FailingStorage(files, steps);
            var completed = false;
            try
            {
                await BsyncBlazeDbEncryption.ChangeKeyAsync(failing, await BsyncBlazeDbEncryption.SealAsync(files, Key), OtherKey, CancellationToken.None);
                completed = true;
            }
            catch (IOException)
            {
            }

            // The next writer, first stopped as well, then running through.
            try
            {
                await BsyncBlazeDbEncryption.RecoverAsync(new FailingStorage(files, 1));
            }
            catch (IOException)
            {
            }

            await BsyncBlazeDbEncryption.RecoverAsync(files);
            Assert.IsFalse(files.FileNames.Any(name => name.StartsWith("bsync-staged-", StringComparison.Ordinal) || name == BsyncBlazeDbEncryption.StateFile));
            var changed = false;
            try
            {
                Assert.IsTrue(await BsyncBlazeDbEncryption.VerifyAsync(files, OtherKey, CancellationToken.None));
                changed = true;
            }
            catch (BsyncLocalStoreUnavailableException)
            {
                Assert.IsTrue(await BsyncBlazeDbEncryption.VerifyAsync(files, Key, CancellationToken.None));
            }

            await using (var database = await OpenAsync(await BsyncBlazeDbEncryption.SealAsync(files, changed ? OtherKey : Key)))
            {
                Assert.AreEqual("kept", (await (await StoreAsync(database)).GetAsync("n1"))!.Current.Title);
            }

            _ = changed ? after++ : before++;
            if (completed)
            {
                Assert.IsTrue(changed);
                break;
            }
        }

        Assert.IsTrue(before > 1 && after > 1, $"Both outcomes were exercised ({before} old, {after} new).");

        static async Task<BlazeDbDatabase> OpenAsync(IBlazeDbStorage storage) =>
            await BlazeDbDatabase.OpenAsync(new BlazeDbDatabaseOptions { Storage = storage }.AddBsyncReplicaTables());

        static Task<BsyncBlazeDbLocalStore<Note>> StoreAsync(BlazeDbDatabase database) =>
            BsyncBlazeDbLocalStore<Note>.OpenAsync(new BsyncBlazeDbLocalStoreOptions { Database = database, Collection = "notes" }, NoteJsonContext.Default.Note, []);
    }

    [TestMethod(DisplayName = "#16054: a key change completes with the room its second copy took, and leaves nothing readable behind")]
    [DataRow(true)]
    [DataRow(false)]
    public async Task KeyChangeNeedsNoThirdCopy(bool plain)
    {
        var files = new BlazeDbInMemoryStorage();
        IBlazeDbStorage current = plain ? files : await BsyncBlazeDbEncryption.SealAsync(files, Key);
        await using (var database = await BlazeDbDatabase.OpenAsync(new BlazeDbDatabaseOptions { Storage = current }.AddBsyncReplicaTables()))
        {
            var store = await BsyncBlazeDbLocalStore<Note>.OpenAsync(new BsyncBlazeDbLocalStoreOptions { Database = database, Collection = "notes" }, NoteJsonContext.Default.Note, []);
            await store.UpdateAsync([new("n1", _ => new BsyncRecord<Note>(new Note { Id = "n1", Title = new string('x', 200_000) }, null, IsDirty: true) { LocalRevision = 1 })]);
        }

        await files.WriteAtomicAsync("snapshot-1-1.blz.tmp", "readable"u8.ToArray());
        var limited = new LimitedStorage(files);
        limited.Quota = limited.Used + limited.Used + limited.Used / 2;
        await BsyncBlazeDbEncryption.ChangeKeyAsync(limited, current, OtherKey, CancellationToken.None);
        Assert.IsTrue(await BsyncBlazeDbEncryption.VerifyAsync(files, OtherKey, CancellationToken.None));
        Assert.IsFalse(files.FileNames.Any(name => name.EndsWith(".tmp", StringComparison.Ordinal) || name.StartsWith("bsync-staged-", StringComparison.Ordinal)));
        await using var changed = await BlazeDbDatabase.OpenAsync(new BlazeDbDatabaseOptions { Storage = await BsyncBlazeDbEncryption.SealAsync(files, OtherKey) }.AddBsyncReplicaTables());
        Assert.IsNotNull(await (await BsyncBlazeDbLocalStore<Note>.OpenAsync(new BsyncBlazeDbLocalStoreOptions { Database = changed, Collection = "notes" }, NoteJsonContext.Default.Note, [])).GetAsync("n1"));
    }

    [TestMethod(DisplayName = "#16054: a storage that cannot list its files opens as before, and refuses a key change")]
    public async Task StorageWithoutAListing()
    {
        var storage = new UnlistedStorage(new BlazeDbInMemoryStorage());
        await BsyncBlazeDbEncryption.RecoverAsync(storage);
        await Assert.ThrowsExactlyAsync<BsyncLocalStoreUnavailableException>(() => BsyncBlazeDbEncryption.ChangeKeyAsync(storage, storage, Key, CancellationToken.None));
        await storage.WriteAtomicAsync(BsyncBlazeDbEncryption.StateFile, "committed"u8.ToArray());
        await Assert.ThrowsExactlyAsync<BsyncLocalStoreUnavailableException>(() => BsyncBlazeDbEncryption.RecoverAsync(storage));
    }

    private ServiceProvider LockedPair(BsyncCoordinator? coordinator, Func<byte[]?> key, Func<string, BsyncCoordination?>? coordination = null, Action<string>? deleted = null)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        coordination ??= name => coordinator is null ? null : new BsyncCoordination(coordinator, name);
        services.AddBitBsyncServices(bsync => bsync.UseHttp(new Uri("http://localhost/"))
            .UseBlazeDb(options =>
            {
                options.Directory = _folder;
                options.LockTimeout = TimeSpan.FromMilliseconds(200);
                options.EncryptionKey = (_, _, _) => Task.FromResult(key());
            })
            .AddCollection<Note>("notes", NoteJsonContext.Default, configure: options => options with
            {
                StartReplication = false,
                Coordination = coordination("notes"),
                DeleteReplica = deleted is null ? options.DeleteReplica : async (account, ct) =>
                {
                    await options.DeleteReplica!(account, ct);
                    deleted(account);
                },
            })
            .AddCollection<Card>("tasks", BlazeDbCardJsonContext.Default, configure: options => options with { StartReplication = false, Coordination = coordination("tasks") }));
        return services.BuildServiceProvider();
    }

    private static byte[]? Locked() => throw new BsyncReplicaKeyUnavailableException(locked: true);

    private async Task WriteBothAsync()
    {
        await using var writing = LockedPair(null, () => Key);
        await (await writing.GetRequiredService<BsyncSession<Note>>().GetEngineAsync("alice")).WriteAsync(new Note { Id = "n1", Title = "private" });
        await (await writing.GetRequiredService<BsyncSession<Card>>().GetEngineAsync("alice")).WriteAsync(new Card { Id = "t1", Title = "unsynced" });
    }

    [TestMethod(DisplayName = "#16054: without the key, a database that may hold a collection this version does not register, or does not say, stays")]
    [DataRow("another collection")]
    [DataRow("no roster")]
    [DataRow("damaged roster")]
    public async Task UnregisteredCollectionKeepsALockedDatabase(string held)
    {
        var roster = Path.Combine(Database(), BsyncBlazeDbCollectionRoster.FileName);
        await WriteBothAsync();
        if (held == "no roster")
        {
            File.Delete(roster); // written before there was one
        }
        else if (held == "damaged roster")
        {
            await File.WriteAllTextAsync(roster, (await File.ReadAllTextAsync(roster)).Replace("\ntasks", "", StringComparison.Ordinal));
        }

        byte[]? unlocked = null;
        await using (var coordinator = new BsyncCoordinator(new BsyncCoordinatorOptions()))
        {
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddBitBsyncServices(bsync => bsync.UseHttp(new Uri("http://localhost/"))
                .UseBlazeDb(options =>
                {
                    options.Directory = _folder;
                    options.EncryptionKey = (_, _, _) => Task.FromResult(unlocked ?? Locked());
                })
                .AddCollection<Note>("notes", NoteJsonContext.Default, configure: options => options with { StartReplication = false, Coordination = new BsyncCoordination(coordinator, "notes") }));
            await using var newer = services.BuildServiceProvider();
            var notes = newer.GetRequiredService<BsyncSession<Note>>();
            await Assert.ThrowsExactlyAsync<BsyncReplicaKeyUnavailableException>(() => coordinator.DeleteReplicasAsync("alice"));
            await Assert.ThrowsExactlyAsync<BsyncReplicaKeyUnavailableException>(() => notes.DeleteReplicaAsync("alice"));

            // Opening it records what is really in there, which still includes the other collection.
            unlocked = Key;
            await notes.GetEngineAsync("alice");
            await notes.StopAsync();
            unlocked = null;
            await Assert.ThrowsExactlyAsync<BsyncReplicaKeyUnavailableException>(() => coordinator.DeleteReplicasAsync("alice"));
        }

        await using var again = LockedPair(null, () => Key);
        Assert.AreEqual("unsynced", (await (await again.GetRequiredService<BsyncSession<Card>>().GetEngineAsync("alice")).GetAsync("t1"))!.Current.Title);
    }

    [TestMethod(DisplayName = "#16054: a roster that cannot be written says nothing, instead of too little")]
    public async Task UnwritableRosterIsRemoved()
    {
        var files = new BlazeDbInMemoryStorage();
        var limited = new LimitedStorage(files);
        var roster = await BsyncBlazeDbCollectionRoster.CreateAsync(limited, ["notes"], CancellationToken.None);
        Assert.AreSequenceEqual(["notes"], (await BsyncBlazeDbCollectionRoster.ReadAsync(files, CancellationToken.None))!);
        limited.Quota = limited.Used;
        await roster.AddAsync(["notes"], CancellationToken.None);
        Assert.IsNotNull(await BsyncBlazeDbCollectionRoster.ReadAsync(files, CancellationToken.None));
        await roster.AddAsync(["tasks"], CancellationToken.None);
        Assert.IsNull(await BsyncBlazeDbCollectionRoster.ReadAsync(files, CancellationToken.None));
    }

    [TestMethod(DisplayName = "#16054: deleting an account whose key is at hand keeps a collection this build does not register")]
    public async Task UnregisteredCollectionSurvivesADeletion()
    {
        await WriteBothAsync();
        var coordinator = new BsyncCoordinator(new BsyncCoordinatorOptions());
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddBitBsyncServices(bsync => bsync.UseHttp(new Uri("http://localhost/"))
            .UseBlazeDb(options =>
            {
                options.Directory = _folder;
                options.EncryptionKey = (_, _, _) => Task.FromResult<byte[]?>(Key);
            })
            .AddCollection<Note>("notes", NoteJsonContext.Default, configure: options => options with { StartReplication = false, Coordination = new BsyncCoordination(coordinator, "notes") }));
        await using (var older = services.BuildServiceProvider())
        {
            _ = older.GetRequiredService<BsyncSession<Note>>();
            await coordinator.DeleteReplicasAsync("alice");
        }

        await using var again = LockedPair(null, () => Key);
        Assert.IsNull(await (await again.GetRequiredService<BsyncSession<Note>>().GetEngineAsync("alice")).GetAsync("n1"));
        Assert.AreEqual("unsynced", (await (await again.GetRequiredService<BsyncSession<Card>>().GetEngineAsync("alice")).GetAsync("t1"))!.Current.Title);
    }

    [TestMethod(DisplayName = "#16054: an account is deleted when its key callback fails for another reason, such as being offline")]
    public async Task FailingKeyCallbackDoesNotStopADeletion()
    {
        await WriteBothAsync();
        await using var coordinator = new BsyncCoordinator(new BsyncCoordinatorOptions());
        await using var offline = LockedPair(coordinator, () => throw new HttpRequestException("offline"));
        _ = offline.GetRequiredService<BsyncSession<Note>>();
        _ = offline.GetRequiredService<BsyncSession<Card>>();
        await coordinator.DeleteReplicasAsync("alice");
        Assert.IsFalse(Directory.Exists(Database()));
    }

    [TestMethod(DisplayName = "#16054: a deletion the application changed runs for an encrypted account too, whatever its collections are coordinated as")]
    public async Task ChangedDeletionRuns()
    {
        await WriteBothAsync();
        await using var coordinator = new BsyncCoordinator(new BsyncCoordinatorOptions());
        var deleted = new List<string>();
        await using var provider = LockedPair(coordinator, Locked, name => new BsyncCoordination(coordinator, "my-" + name), deleted.Add);
        _ = provider.GetRequiredService<BsyncSession<Note>>();
        _ = provider.GetRequiredService<BsyncSession<Card>>();
        await coordinator.DeleteReplicasAsync("alice");
        Assert.AreSequenceEqual(["alice"], deleted);
        Assert.IsFalse(Directory.Exists(Database()));
    }

    [TestMethod(DisplayName = "#16054: without a coordinator, a locked database goes with the last of its collections; using it meanwhile starts over")]
    public async Task SessionsDeleteALockedDatabaseTogether()
    {
        await WriteBothAsync();
        byte[]? unlocked = null;
        await using var provider = LockedPair(null, () => unlocked ?? Locked());
        var notes = provider.GetRequiredService<BsyncSession<Note>>();
        var tasks = provider.GetRequiredService<BsyncSession<Card>>();
        await Assert.ThrowsExactlyAsync<BsyncReplicaKeyUnavailableException>(() => notes.DeleteReplicaAsync("alice"));

        unlocked = Key;
        Assert.IsNotNull(await (await notes.GetEngineAsync("alice")).GetAsync("n1"));
        await notes.StopAsync();
        unlocked = null;
        await Assert.ThrowsExactlyAsync<BsyncReplicaKeyUnavailableException>(() => tasks.DeleteReplicaAsync("alice"));
        Assert.IsTrue(Directory.Exists(Database()), "The notes were used since, so only the tasks were asked to go.");
        await notes.DeleteReplicaAsync("alice");
        Assert.IsFalse(Directory.Exists(Database()));
    }

    [TestMethod(DisplayName = "#16054: unlocking one collection opens the others that were locked, and their readers are told")]
    public async Task UnlockingOneCollectionOpensAll()
    {
        await WriteBothAsync();
        byte[]? unlocked = null;
        await using var coordinator = new BsyncCoordinator(new BsyncCoordinatorOptions());
        await using var provider = LockedPair(coordinator, () => unlocked ?? Locked());
        var notes = provider.GetRequiredService<BsyncSession<Note>>();
        var tasks = provider.GetRequiredService<BsyncSession<Card>>();
        var changes = 0;
        tasks.DocumentsChanged += change => Interlocked.Add(ref changes, change.IsUnknown ? 1 : 0);
        await Assert.ThrowsExactlyAsync<BsyncReplicaKeyUnavailableException>(() => notes.GetEngineAsync("alice"));
        await Assert.ThrowsExactlyAsync<BsyncReplicaKeyUnavailableException>(() => tasks.GetEngineAsync("alice"));
        Assert.AreEqual(BsyncState.Locked, coordinator.Status.State);

        // Another account's failure is not this one's.
        await notes.DeleteReplicaAsync("bob");
        Assert.AreEqual(BsyncState.Locked, notes.Status.State);

        unlocked = Key;
        await notes.GetEngineAsync("alice");
        await EventuallyAsync(() => tasks.Account == "alice" && Volatile.Read(ref changes) == 1, "The other collection stayed locked.");
        Assert.AreNotEqual(BsyncState.Locked, coordinator.Status.State);

        await notes.StopAsync();
        await tasks.StopAsync();
        unlocked = null;
        await Assert.ThrowsExactlyAsync<BsyncReplicaKeyUnavailableException>(() => notes.GetEngineAsync("alice"));
        await Assert.ThrowsExactlyAsync<BsyncReplicaKeyUnavailableException>(() => tasks.GetEngineAsync("alice"));
        await coordinator.DeleteReplicasAsync("alice");
        Assert.AreEqual(BsyncState.Stopped, coordinator.Status.State);
    }

    [TestMethod(DisplayName = "#16054: opening an account whose key is locked leaves the collection Locked, and closing it clears that")]
    public async Task OpenAccountKeepsTheReason()
    {
        var account = new BsyncAccountScope("tests", "encryption", "alice");
        await using var coordinator = new BsyncCoordinator(new BsyncCoordinatorOptions());
        byte[]? unlocked = null;
        await using var provider = LockedPair(coordinator, () => unlocked ?? Locked());
        var notes = provider.GetRequiredService<BsyncSession<Note>>();
        _ = provider.GetRequiredService<BsyncSession<Card>>();
        Assert.AreEqual(BsyncAccountOpenState.Locked, (await coordinator.OpenAccountAsync(account)).State);
        Assert.AreEqual(BsyncState.Locked, notes.Status.State);
        Assert.AreEqual(BsyncState.Locked, coordinator.Status.State);
        await coordinator.CloseAccountAsync();
        Assert.AreEqual(BsyncState.Stopped, notes.Status.State);
        Assert.AreNotEqual(BsyncState.Locked, coordinator.Status.State);
        unlocked = Key;
        Assert.AreEqual(BsyncAccountOpenState.Opened, (await coordinator.OpenAccountAsync(account)).State);
    }

    [TestMethod(DisplayName = "#16054: LockAsync leaves nothing open although lists reload whenever their collection changes")]
    public async Task LockingWithListsShown()
    {
        await WriteBothAsync();
        for (var round = 0; round < 10; round++)
        {
            byte[]? key = Key;
            await using var coordinator = new BsyncCoordinator(new BsyncCoordinatorOptions());
            await using var provider = LockedPair(coordinator, () => key ?? Locked());
            var notes = provider.GetRequiredService<BsyncSession<Note>>();
            var tasks = provider.GetRequiredService<BsyncSession<Card>>();
            notes.Changed += () => Reload(notes);
            tasks.Changed += () => Reload(tasks);
            await notes.GetEngineAsync("alice");
            await tasks.GetEngineAsync("alice");

            await coordinator.LockAsync(() => key = null);
            await EventuallyAsync(() => notes.Status.State == BsyncState.Locked && tasks.Status.State == BsyncState.Locked, "The lists found the replica open.");
            Assert.IsNull(notes.Account);
            Assert.IsNull(tasks.Account);
        }

        static void Reload<T>(BsyncSession<T> session)
            where T : class, IBsyncEntity
        {
            _ = Task.Run(async () =>
            {
                try
                {
                    await session.GetEngineAsync("alice");
                }
                catch (Exception error) when (error is BsyncReplicaKeyUnavailableException or ObjectDisposedException)
                {
                }
            });
        }
    }

    [TestMethod(DisplayName = "#16054: a live query that failed while the replica was locked runs again when it opens")]
    public async Task LiveQueryRecoversFromTheLock()
    {
        await WriteAsync(() => Key, "n1", "sealed");
        byte[]? unlocked = null;
        await using var provider = Client(() => unlocked ?? Locked());
        var notes = provider.GetRequiredService<IBsyncCollection<Note>>();
        await using var live = new BsyncLiveQuery<Note>(notes);
        await Assert.ThrowsExactlyAsync<BsyncReplicaKeyUnavailableException>(() => live.StartAsync());
        unlocked = Key;
        await notes.GetAsync("another reader");
        await EventuallyAsync(() => live.Runs > 0 && live.Error is null, "The query stayed as it was.");
    }

    [TestMethod(DisplayName = "#16054: a key change reaches the databases of every UseBlazeDb call")]
    public async Task KeyChangesInEveryRegistration()
    {
        byte[] key = Key;
        var services = new ServiceCollection();
        services.AddLogging();
        void Add<T>(string name, System.Text.Json.Serialization.JsonSerializerContext json)
            where T : class, IBsyncEntity =>
            services.AddBitBsyncServices(bsync => bsync.UseHttp(new Uri("http://localhost/"))
                .UseBlazeDb(options =>
                {
                    options.Directory = Path.Combine(_folder, name);
                    options.EncryptionKey = (_, _, _) => Task.FromResult<byte[]?>(key);
                })
                .AddCollection<T>(name, json, configure: options => options with { StartReplication = false }));
        Add<Note>("notes", NoteJsonContext.Default);
        Add<Card>("tasks", BlazeDbCardJsonContext.Default);
        await using var provider = services.BuildServiceProvider();
        var notes = provider.GetRequiredService<BsyncSession<Note>>();
        var tasks = provider.GetRequiredService<BsyncSession<Card>>();
        await (await notes.GetEngineAsync("alice")).WriteAsync(new Note { Id = "n1", Title = "kept" });
        await (await tasks.GetEngineAsync("alice")).WriteAsync(new Card { Id = "t1", Title = "kept" });
        await notes.StopAsync();
        await tasks.StopAsync();
        await provider.RotateBlazeDbKeyAsync("alice", Key, OtherKey);
        key = OtherKey;
        Assert.IsNotNull(await (await notes.GetEngineAsync("alice")).GetAsync("n1"));
        Assert.IsNotNull(await (await tasks.GetEngineAsync("alice")).GetAsync("t1"));
    }

    private static async Task EventuallyAsync(Func<bool> condition, string because)
    {
        for (var attempt = 0; attempt < 400; attempt++)
        {
            if (condition())
            {
                return;
            }

            await Task.Delay(10);
        }

        Assert.Fail(because);
    }

    /// <summary>A storage that keeps the old content of a file until its new one is complete, within a quota, as OPFS does.</summary>
    private sealed class LimitedStorage(BlazeDbInMemoryStorage inner) : IBlazeDbEnumerableStorage
    {
        public long Quota { get; set; } = long.MaxValue;

        public long Used => inner.FileNames.Sum(name => (long)(inner.GetFile(name)?.Length ?? 0));

        private void Need(long bytes)
        {
            if (Used + bytes > Quota)
            {
                throw new BlazeDbStorageQuotaExceededException(new BlazeDbStorageQuota(Used, Quota), bytes);
            }
        }

        public ValueTask<byte[]?> ReadAsync(string name, CancellationToken cancellationToken = default) => inner.ReadAsync(name, cancellationToken);

        public ValueTask WriteAtomicAsync(string name, ReadOnlyMemory<byte> data, CancellationToken cancellationToken = default)
        {
            Need(data.Length);
            return inner.WriteAtomicAsync(name, data, cancellationToken);
        }

        public ValueTask AppendAsync(string name, ReadOnlyMemory<byte> data, CancellationToken cancellationToken = default)
        {
            Need(data.Length);
            return inner.AppendAsync(name, data, cancellationToken);
        }

        public ValueTask DeleteAsync(string name, CancellationToken cancellationToken = default) => inner.DeleteAsync(name, cancellationToken);

        public ValueTask<IReadOnlyCollection<string>> ListAsync(CancellationToken cancellationToken = default) => inner.ListAsync(cancellationToken);
    }

    private sealed class UnlistedStorage(BlazeDbInMemoryStorage inner) : IBlazeDbEnumerableStorage
    {
        public ValueTask<byte[]?> ReadAsync(string name, CancellationToken cancellationToken = default) => inner.ReadAsync(name, cancellationToken);

        public ValueTask WriteAtomicAsync(string name, ReadOnlyMemory<byte> data, CancellationToken cancellationToken = default) => inner.WriteAtomicAsync(name, data, cancellationToken);

        public ValueTask AppendAsync(string name, ReadOnlyMemory<byte> data, CancellationToken cancellationToken = default) => inner.AppendAsync(name, data, cancellationToken);

        public ValueTask DeleteAsync(string name, CancellationToken cancellationToken = default) => inner.DeleteAsync(name, cancellationToken);

        public ValueTask<IReadOnlyCollection<string>> ListAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    /// <summary>Fails every write and deletion after the first <paramref name="steps"/>.</summary>
    private sealed class FailingStorage(BlazeDbInMemoryStorage inner, int steps) : IBlazeDbEnumerableStorage
    {
        private int _left = steps;

        private void Step()
        {
            if (_left-- <= 0)
            {
                throw new IOException("The process stopped here.");
            }
        }

        public ValueTask<byte[]?> ReadAsync(string name, CancellationToken cancellationToken = default) => inner.ReadAsync(name, cancellationToken);

        public ValueTask WriteAtomicAsync(string name, ReadOnlyMemory<byte> data, CancellationToken cancellationToken = default)
        {
            Step();
            return inner.WriteAtomicAsync(name, data, cancellationToken);
        }

        public ValueTask AppendAsync(string name, ReadOnlyMemory<byte> data, CancellationToken cancellationToken = default)
        {
            Step();
            return inner.AppendAsync(name, data, cancellationToken);
        }

        public ValueTask DeleteAsync(string name, CancellationToken cancellationToken = default)
        {
            Step();
            return inner.DeleteAsync(name, cancellationToken);
        }

        public ValueTask<IReadOnlyCollection<string>> ListAsync(CancellationToken cancellationToken = default) => inner.ListAsync(cancellationToken);
    }
}
