
namespace Bit.Bsync.Tests.TestSupport;

/// <summary>A local replica wired to a shared in-memory server with fault-injecting doubles.</summary>
public sealed class TestReplica
{
    public TestReplica(
        InMemorySyncServerRef server,
        string node,
        IBsyncConflictHandler<Note>? conflictHandler = null,
        BsyncOptions<Note>? options = null,
        IBsyncPhysicalClock? physicalClock = null,
        IBsyncLocalStore<Note>? store = null,
        Func<IBsyncTransport<Note>, IBsyncTransport<Note>>? transport = null)
    {
        Physical = physicalClock ?? new ManualClock(1_000);
        Store = new InterceptingStore<Note>(store ?? new BsyncInMemoryLocalStore<Note>(NoteJson.Clone));
        IBsyncTransport<Note> wire = new ServerRefTransport(server);
        Transport = new FaultyTransport<Note>(transport is null ? wire : transport(wire));
        Clock = new BsyncHybridLogicalClock(node, Physical);
        Engine = new BsyncEngine<Note>(Store, Transport, Clock, NoteJson.Clone, conflictHandler, options);
    }

    public IBsyncPhysicalClock Physical { get; }

    public InterceptingStore<Note> Store { get; }

    public FaultyTransport<Note> Transport { get; }

    public BsyncHybridLogicalClock Clock { get; }

    public BsyncEngine<Note> Engine { get; }

    public async Task<BsyncRecord<Note>> RecordAsync(string id) =>
        await Engine.GetAsync(id) ?? throw new InvalidOperationException($"No record '{id}'.");
}
