
namespace Bit.Bsync.Tests.TestSupport;

/// <summary>Holds a server so replicas can share it, and lets tests replace it (restore from backup).</summary>
public sealed class InMemorySyncServerRef(BsyncInMemorySyncServer<Note> server)
{
    public BsyncInMemorySyncServer<Note> Server { get; private set; } = server;

    /// <summary>
    /// Replaces the server with one restored from <paramref name="backup"/>, with a new epoch and a version
    /// floor above everything the replaced server issued.
    /// </summary>
    public void Restore(BsyncInMemorySyncServerBackup<Note> backup, IBsyncPhysicalClock? clock = null)
    {
        var options = NoteJson.ServerOptions(clock);
        Server = new BsyncInMemorySyncServer<Note>(new BsyncInMemorySyncServerOptions<Note>
        {
            Cloner = options.Cloner,
            Fingerprint = options.Fingerprint,
            PhysicalClock = options.PhysicalClock,
            RestoreFrom = backup,
            VersionFloor = Server.HighestVersion,
        });
    }

    public static InMemorySyncServerRef Create(IBsyncPhysicalClock? clock = null) =>
        new(new BsyncInMemorySyncServer<Note>(NoteJson.ServerOptions(clock)));

    public Note Get(string id) => Server.Snapshot().Single(n => n.Id == id);
}
