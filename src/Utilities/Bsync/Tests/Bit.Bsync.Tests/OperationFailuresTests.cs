using System.Data.Common;
using System.Text.RegularExpressions;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

/// <summary>A3: which failures of application code are lasting, and what the in-memory server does with each.</summary>
[TestClass]
public sealed class OperationFailuresTests
{
    private sealed class DatabaseFault(string? state, bool transient) : DbException("fault")
    {
        public override string? SqlState => state;

        public override bool IsTransient => transient;
    }

    public static IEnumerable<object[]> Failures =>
    [
        [new InvalidOperationException("a bug"), true],
        [new RegexMatchTimeoutException(), true],
        [new InvalidOperationException("wrapped", new RegexMatchTimeoutException()), true],
        [new TimeoutException(), false],
        [new InvalidOperationException("wrapped", new TimeoutException()), false],
        [new TaskCanceledException(), false],
        [new InvalidOperationException("wrapped", new TaskCanceledException()), false],
        [new IOException(), false],
        [new DatabaseFault("23505", transient: false), false],
        [new InvalidOperationException("wrapped", new DatabaseFault("23505", transient: false)), true],
        [new InvalidOperationException("wrapped", new DatabaseFault("40001", transient: true)), false],
        [new InvalidOperationException("wrapped", new DatabaseFault("55000", transient: true)), true],
        [new BsyncTransportException(BsyncErrorCodes.Unavailable, "later", isTransient: true, innerException: new RegexMatchTimeoutException()), false],
    ];

    [TestMethod(DisplayName = "A3: a failure is lasting unless it is, or wraps, an outage, a time limit or a cancellation")]
    [DynamicData(nameof(Failures))]
    public void LastingFailures(Exception error, bool lasting) => Assert.AreEqual(lasting, BsyncOperationFailures.IsDeterministic(error));

    private static BsyncPushOperation<Note> Operation(string id) => new("op-" + id, id, null, new Note { Id = id });

    [TestMethod(DisplayName = "A3: when a transient failure aborts an in-memory push, the operations applied before it are announced and the resend completes it")]
    public void AbortedInMemoryPushAnnouncesWhatItApplied()
    {
        var failing = true;
        var options = NoteJson.ServerOptions();
        var server = new BsyncInMemorySyncServer<Note>(new BsyncInMemorySyncServerOptions<Note>
        {
            Cloner = options.Cloner,
            Fingerprint = options.Fingerprint,
            Validator = (_, operation, _) => failing && operation.DocumentId == "b" ? throw new InvalidOperationException("lookup", new TimeoutException()) : null,
        });
        var commits = new List<string>();
        server.Committed += commit => commits.AddRange(commit.Ids);
        var push = new BsyncPushRequest<Note>([Operation("a"), Operation("b")]);

        Assert.ThrowsExactly<InvalidOperationException>(() => server.Push(push));
        Assert.AreSequenceEqual(["a"], commits);
        failing = false;
        var outcomes = server.Push(push).Outcomes;

        Assert.AreSequenceEqual([(BsyncPushOutcomeKind.Accepted, true), (BsyncPushOutcomeKind.Accepted, false)], outcomes.Select(o => (o.Kind, o.IsDuplicate)).ToList());
        Assert.AreSequenceEqual(["a", "b"], commits);
    }
}
