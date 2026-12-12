using Bit.Bsync.Tests.TestSupport;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

[TestClass]
public sealed class ConflictHandlerTests
{
    private static BsyncConflictContext<Note> Context(string forkBody, string masterBody, long forkTime, long masterTime)
    {
        var fork = new Note { Id = "n1", Body = forkBody, UpdatedAt = new BsyncHlcTimestamp(forkTime, 0, "client") };
        var master = new Note { Id = "n1", Body = masterBody, UpdatedAt = new BsyncHlcTimestamp(masterTime, 0, "server") };
        var assumed = new Note { Id = "n1", Body = "original", UpdatedAt = new BsyncHlcTimestamp(1, 0, "server") };
        return new BsyncConflictContext<Note>(master, assumed, fork);
    }

    [TestMethod]
    public void ClientWins_KeepsTheFork()
    {
        var handler = new BsyncClientWinsConflictHandler<Note>();

        var resolution = handler.Resolve(Context("local edit", "remote edit", 10, 20));

        Assert.AreEqual(BsyncConflictOutcome.UseResolved, resolution.Outcome);
        Assert.AreEqual("local edit", resolution.Resolved!.Body);
    }

    [TestMethod]
    public void ServerWins_DiscardsTheFork()
    {
        var handler = new BsyncServerWinsConflictHandler<Note>();

        var resolution = handler.Resolve(Context("local edit", "remote edit", 10, 20));

        Assert.AreEqual(BsyncConflictOutcome.UseMaster, resolution.Outcome);
        Assert.IsNull(resolution.Resolved);
    }

    [TestMethod]
    public void LastWriteWins_PrefersTheNewerTimestamp()
    {
        var handler = new BsyncLastWriteWinsConflictHandler<Note>();

        var forkNewer = handler.Resolve(Context("local", "remote", forkTime: 30, masterTime: 20));
        var masterNewer = handler.Resolve(Context("local", "remote", forkTime: 10, masterTime: 20));

        // The winning fork is kept with its original authoring timestamp rather than re-stamped.
        Assert.AreEqual(BsyncConflictOutcome.KeepFork, forkNewer.Outcome);
        Assert.AreEqual(BsyncConflictOutcome.UseMaster, masterNewer.Outcome);
    }

    [TestMethod]
    public void DelegateHandler_CanMergeFields()
    {
        var handler = new BsyncDelegateConflictHandler<Note>(ctx =>
        {
            var merged = ctx.Fork;
            merged.Body = $"{ctx.RealMaster.Body}|{ctx.Fork.Body}";
            return BsyncConflictResolution<Note>.Resolve(merged);
        });

        var resolution = handler.Resolve(Context("mine", "theirs", 10, 20));

        Assert.AreEqual("theirs|mine", resolution.Resolved!.Body);
    }
}
