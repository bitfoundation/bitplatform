using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.TestSupport;

/// <summary>
/// A3: application hooks of which one fails for the document "bad". Every authority must tell a failure that passes (the
/// push is retryable) from a lasting one (the operation is rejected) in each of them.
/// </summary>
public sealed class FailingHooks(string hook)
{
    /// <summary>The hooks an authority calls to decide a push; "Canonical" is the readers of the accepted document.</summary>
    public static IEnumerable<object[]> All => [["CanWrite"], ["Validator"], ["Readers"], ["Canonical"], ["CanChangeReaders"], ["Rules"]];

    private readonly bool _rules = hook == "Rules";
    private int _computed;

    public Func<Exception>? Error { get; set; }

    public Func<BsyncCallContext, string?>? PrincipalKey => _rules ? null : static _ => "alice";

    public Func<Note, IEnumerable<string>>? Readers => _rules ? null : note =>
    {
        // Computed once for the submitted document and once for the canonical one.
        if (note.Id == "bad" && Interlocked.Increment(ref _computed) % 2 == 0)
        {
            Fail("Canonical", note);
        }

        Fail("Readers", note);
        return ["alice"];
    };

    public BsyncRules<Note>? Rules => _rules
        ? new BsyncRules<Note>().Add("project", note =>
        {
            Fail("Rules", note);
            return "p";
        }, static (_, _) => true)
        : null;

    public Func<BsyncCallContext, BsyncReaderChange<Note>, bool>? CanChangeReaders => _rules ? null : (_, change) =>
    {
        Fail("CanChangeReaders", change.Operation.Document);
        return true;
    };

    public bool CanWrite(BsyncCallContext context, BsyncPushOperation<Note> operation, Note? current)
    {
        Fail("CanWrite", operation.Document);
        return true;
    }

    public string? Validate(BsyncCallContext context, BsyncPushOperation<Note> operation, Note? current)
    {
        Fail("Validator", operation.Document);
        return null;
    }

    private void Fail(string name, Note note)
    {
        if (name == hook && note.Id == "bad" && Error is { } error)
        {
            throw error();
        }
    }

    /// <summary>Verifies the authority that has these hooks, with a database error of its provider that is transient.</summary>
    public async Task VerifyAsync(IBsyncAuthority<Note> authority, Func<Exception> transient)
    {
        static BsyncPushOperation<Note> Operation(string id, string document) =>
            new(id, document, null, new Note { Id = document, UpdatedAt = new BsyncHlcTimestamp(BsyncSystemPhysicalClock.Instance.NowMilliseconds(), 0, "n") });

        var push = new BsyncPushRequest<Note>([Operation("o1", "a"), Operation("o2", "bad"), Operation("o3", "b")]);
        Error = () => new InvalidOperationException("The lookup failed.", transient());
        var error = await Assert.ThrowsExactlyAsync<BsyncTransportException>(() => authority.PushAsync(BsyncCallContext.Anonymous, push));
        Assert.AreEqual((BsyncErrorCodes.Unavailable, true), (error.ErrorCode, error.IsTransient));
        Assert.IsNotNull(error.InnerException);

        // A pattern that backtracks for too long on this document does so again on every resend.
        _computed = 0;
        Error = () => new InvalidOperationException("Not checked.", new RegexMatchTimeoutException());
        var outcomes = (await authority.PushAsync(BsyncCallContext.Anonymous, push)).Outcomes;
        Assert.AreSequenceEqual([BsyncPushOutcomeKind.Accepted, BsyncPushOutcomeKind.Rejected, BsyncPushOutcomeKind.Accepted], outcomes.Select(o => o.Kind).ToList());
        Assert.AreSequenceEqual([false, false, false], outcomes.Select(o => o.IsDuplicate).ToList());
        Assert.AreEqual(BsyncPushErrorCodes.ServerError, outcomes[1].ErrorCode);
    }
}
