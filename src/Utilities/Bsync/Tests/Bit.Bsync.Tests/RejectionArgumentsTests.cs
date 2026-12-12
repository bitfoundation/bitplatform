using Bit.Bsync.Tests.TestSupport;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

/// <summary>Task C5: a rejection carries a stable code and arguments that complete it, to the record and the UI.</summary>
[TestClass]
public sealed class RejectionArgumentsTests
{
    private sealed class TitleLimit : IBsyncWriteHandler<Note>
    {
        public ValueTask<BsyncWriteDecision<Note>> HandleAsync(BsyncWriteContext<Note> write, CancellationToken cancellationToken) =>
            ValueTask.FromResult(write.Submitted.Title.Length > 5
                ? BsyncWriteDecision<Note>.Reject("title-too-long", new Dictionary<string, string> { ["max"] = "5", ["actual"] = write.Submitted.Title.Length.ToString(System.Globalization.CultureInfo.InvariantCulture) })
                : BsyncWriteDecision<Note>.Accept(write.Submitted));
    }

    [TestMethod(DisplayName = "C5 I19: arguments cross the JSON wire, are kept on the parked record and shown by item status and issues; a replay returns them from the receipt")]
    public async Task ArgumentsReachTheUi()
    {
        var options = NoteJson.ServerOptions(BsyncSystemPhysicalClock.Instance);
        var server = new InMemorySyncServerRef(new BsyncInMemorySyncServer<Note>(new BsyncInMemorySyncServerOptions<Note>
        {
            Cloner = options.Cloner,
            Fingerprint = options.Fingerprint,
            PhysicalClock = options.PhysicalClock,
            WriteHandler = new TitleLimit(),
        }));
        await using var session = new BsyncSession<Note>(new BsyncSessionOptions<Note>
        {
            Cloner = NoteJson.Clone,
            OpenReplica = (_, _) => Task.FromResult(new BsyncLocalReplica<Note>(new BsyncInMemoryLocalStore<Note>(NoteJson.Clone), "n")),
            CreateTransport = _ => new JsonWireTransport<Note>(new ServerRefTransport(server), NoteJsonContext.Default),
            Interval = TimeSpan.FromMinutes(10),
        });
        var notes = new BsyncLocalSyncCollection<Note>(session, _ => Task.FromResult("alice"));
        await notes.SaveAsync(new Note { Id = "long", Title = "far too long" });
        var engine = await session.GetEngineAsync("alice");
        await engine.SyncAsync();

        var status = await notes.GetItemStatusAsync("long");
        var issue = (await notes.GetIssuesAsync()).Items.Single();
        var operation = (await engine.GetAsync("long"))!;

        Assert.AreEqual((BsyncItemState.Rejected, "title-too-long"), (status!.State, status.Detail));
        AssertEx.DictionaryEqual(new Dictionary<string, string> { ["max"] = "5", ["actual"] = "12" }, status.Arguments);
        Assert.AreEqual("5", issue.Arguments!["max"]);
        Assert.AreEqual("12", operation.Rejection!.Arguments!["actual"]);
    }
}
