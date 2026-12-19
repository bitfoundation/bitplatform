using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

[TestClass]
public sealed class LocalKeyAccessTests
{
    [TestMethod]
    public void KeyOwnershipIsCopiedAndDisposalZeroesRetainedViews()
    {
        var reference = new BsyncLocalKeyReference(new("app", "test", "alice"), "replica", 2);
        var original = Enumerable.Repeat((byte)7, 32).ToArray();
        var access = BsyncLocalKeyAccess.Available(reference, original);
        var retained = access.Key;
        original[0] = 42;
        Assert.AreEqual(7, retained.Span[0]);
        Assert.AreEqual(reference, access.Reference);
        access.Dispose(); access.Dispose();
        AssertEx.All(retained.ToArray(), value => Assert.AreEqual(0, value));
        Assert.AreEqual(42, original[0]);
        Assert.ThrowsExactly<ObjectDisposedException>(() => access.Key);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void MissingKeyReportsExplicitStateWithoutReplacement(bool locked)
    {
        var reference = new BsyncLocalKeyReference(new("app", "test", "alice"), "replica", 1);
        using var access = locked ? BsyncLocalKeyAccess.Locked(reference) : BsyncLocalKeyAccess.Unavailable(reference);
        Assert.AreEqual(locked ? BsyncLocalKeyState.Locked : BsyncLocalKeyState.Unavailable, access.State);
        Assert.AreEqual(locked, Assert.ThrowsExactly<BsyncReplicaKeyUnavailableException>(() => access.Key).Locked);
        Assert.ThrowsExactly<ArgumentException>(() => BsyncLocalKeyAccess.Available(reference, new byte[31]));
    }
}
