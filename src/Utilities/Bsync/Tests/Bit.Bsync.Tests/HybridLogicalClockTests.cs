using Bit.Bsync.Tests.TestSupport;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

[TestClass]
public sealed class HybridLogicalClockTests
{
    [TestMethod]
    public void Now_IsStrictlyMonotonic_EvenWhenPhysicalClockIsFrozen()
    {
        var physical = new ManualClock(1_000);
        var clock = new BsyncHybridLogicalClock("node-a", physical);

        var first = clock.Now();
        var second = clock.Now();
        var third = clock.Now();

        // Physical time frozen, so the logical counter must advance to preserve monotonicity.
        Assert.IsTrue(first < second);
        Assert.IsTrue(second < third);
        Assert.AreEqual(1_000, first.WallTime);
        Assert.AreEqual(0, first.Counter);
        Assert.AreEqual(1, second.Counter);
        Assert.AreEqual(2, third.Counter);
    }

    [TestMethod]
    public void Now_ResetsCounter_WhenPhysicalClockAdvances()
    {
        var physical = new ManualClock(1_000);
        var clock = new BsyncHybridLogicalClock("node-a", physical);

        var first = clock.Now();
        physical.Advance(5);
        var second = clock.Now();

        Assert.AreEqual(0, first.Counter);
        Assert.AreEqual(1_005, second.WallTime);
        Assert.AreEqual(0, second.Counter);
    }

    [TestMethod]
    public void Now_DoesNotGoBackwards_WhenPhysicalClockJumpsBack()
    {
        var physical = new ManualClock(1_000);
        var clock = new BsyncHybridLogicalClock("node-a", physical);

        var first = clock.Now();
        physical.Set(500); // clock skew backwards
        var second = clock.Now();

        Assert.IsTrue(second > first);
        Assert.AreEqual(1_000, second.WallTime); // never regresses below the high-water mark
    }

    [TestMethod]
    public void Update_CausallyFollowsRemoteTimestamp()
    {
        var physical = new ManualClock(1_000);
        var clock = new BsyncHybridLogicalClock("node-a", physical);

        var remote = new BsyncHlcTimestamp(9_999, 3, "node-b");
        var local = clock.Update(remote);

        Assert.IsTrue(local > remote);
        Assert.AreEqual(9_999, local.WallTime);
        Assert.AreEqual(4, local.Counter);
        Assert.AreEqual("node-a", local.Node);
    }

    [TestMethod]
    public void Encode_RoundTrips_AndSortsChronologically()
    {
        var early = new BsyncHlcTimestamp(1_000, 5, "z-node");
        var late = new BsyncHlcTimestamp(1_001, 0, "a-node");

        Assert.AreEqual(early, BsyncHlcTimestamp.Parse(early.Encode()));
        Assert.IsTrue(string.CompareOrdinal(early.Encode(), late.Encode()) < 0);
    }

    [TestMethod]
    public void CompareTo_BreaksTiesByNode_ForDeterministicTotalOrder()
    {
        var a = new BsyncHlcTimestamp(1_000, 1, "node-a");
        var b = new BsyncHlcTimestamp(1_000, 1, "node-b");

        Assert.IsTrue(a < b);
    }
}
