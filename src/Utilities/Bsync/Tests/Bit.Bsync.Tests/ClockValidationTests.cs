using Bit.Bsync.Tests.TestSupport;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

/// <summary>HLC field validation, canonical encoding, overflow and restart behaviour (I12).</summary>
[TestClass]
public sealed class ClockValidationTests
{
    [TestMethod(DisplayName = "T22 I12: malformed encodings are rejected")]
    [DataRow("")]
    [DataRow("1:2:3")]
    [DataRow("00000000000100:000001:node")]      // 14-digit wall
    [DataRow("000000000001000:00001:node")]      // 5-digit counter
    [DataRow("+00000000001000:000001:node")]
    [DataRow(" 00000000001000:000001:node")]
    [DataRow("000000000001000:000001:no de")]
    [DataRow("000000000001000:000001:nöde")]
    [DataRow("000000000001000:-00001:node")]
    public void MalformedEncodingsRejected(string encoded)
    {
        Assert.IsFalse(BsyncHlcTimestamp.TryParse(encoded, out _));
        Assert.ThrowsExactly<FormatException>(() => BsyncHlcTimestamp.Parse(encoded));
    }

    [TestMethod(DisplayName = "T22 I12: out-of-range fields are rejected")]
    [DataRow(-1L, 0, "n")]
    [DataRow(BsyncHlcTimestamp.MaxWallTime + 1, 0, "n")]
    [DataRow(0L, -1, "n")]
    [DataRow(0L, BsyncHlcTimestamp.MaxCounter + 1, "n")]
    public void OutOfRangeFieldsRejected(long wall, int counter, string node)
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new BsyncHlcTimestamp(wall, counter, node));
    }

    [TestMethod(DisplayName = "T22 I12: invalid node ids are rejected")]
    [DataRow("has space")]
    [DataRow("colon:node")]
    [DataRow("ünïcode")]
    public void InvalidNodesRejected(string node)
    {
        Assert.ThrowsExactly<ArgumentException>(() => new BsyncHlcTimestamp(1, 0, node));
        Assert.ThrowsExactly<ArgumentException>(() => new BsyncHybridLogicalClock(node));
    }

    [TestMethod(DisplayName = "I12: an empty node is valid only for timestamps, and default equals MinValue")]
    public void DefaultEqualsMinValue()
    {
        Assert.AreEqual(BsyncHlcTimestamp.MinValue, default);
        Assert.AreEqual(BsyncHlcTimestamp.MinValue, new BsyncHlcTimestamp(0, 0, string.Empty));
        Assert.AreEqual(BsyncHlcTimestamp.MinValue, BsyncHlcTimestamp.Parse(default(BsyncHlcTimestamp).Encode()));
        Assert.ThrowsExactly<ArgumentException>(() => new BsyncHybridLogicalClock(string.Empty));
    }

    [TestMethod(DisplayName = "T24 I12: encoded ordinal order equals numeric order (seeded property)")]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(3)]
    public void EncodedOrderMatchesCompareTo(int seed)
    {
        var random = new Random(seed);
        string[] nodes = ["a", "a-b", "a.b", "A", "z", "0", "~", "node-01", "node-1"];
        var stamps = Enumerable.Range(0, 400).Select(_ => new BsyncHlcTimestamp(
            random.Next(3) == 0 ? random.NextInt64(0, BsyncHlcTimestamp.MaxWallTime + 1) : random.Next(1_000, 1_004),
            random.Next(3) == 0 ? random.Next(0, BsyncHlcTimestamp.MaxCounter + 1) : random.Next(0, 3),
            nodes[random.Next(nodes.Length)])).ToList();

        foreach (var x in stamps)
        {
            Assert.AreEqual(x, BsyncHlcTimestamp.Parse(x.Encode()));
            foreach (var y in stamps.Take(40))
            {
                Assert.AreEqual(Math.Sign(x.CompareTo(y)), Math.Sign(string.CompareOrdinal(x.Encode(), y.Encode())));
            }
        }
    }

    [TestMethod(DisplayName = "T21 I12: Now stays monotonic across counter overflow with a frozen physical clock")]
    public void NowCarriesOverflowIntoWallTime()
    {
        var clock = new BsyncHybridLogicalClock("a", new ManualClock(1_000), highWaterMark: new BsyncHlcTimestamp(1_000, BsyncHlcTimestamp.MaxCounter - 1, "a"));

        var a = clock.Now();
        var b = clock.Now();

        Assert.AreEqual(new BsyncHlcTimestamp(1_000, BsyncHlcTimestamp.MaxCounter, "a"), a);
        Assert.AreEqual(new BsyncHlcTimestamp(1_001, 0, "a"), b);
    }

    [TestMethod(DisplayName = "T23 I12: a seeded clock issues timestamps above its high-water mark")]
    public void SeededClockIsAboveHighWater()
    {
        var seed = new BsyncHlcTimestamp(5_000, 7, "a");
        var clock = new BsyncHybridLogicalClock("a", new ManualClock(1_000), highWaterMark: seed);
        Assert.IsTrue(clock.Now() > seed);
        Assert.IsTrue(clock.Last > seed);
    }

    [TestMethod(DisplayName = "T21 I12: a configured drift bound rejects far-future remote timestamps")]
    public void DriftBound()
    {
        var clock = new BsyncHybridLogicalClock("a", new ManualClock(1_000), maxForwardDrift: TimeSpan.FromSeconds(1));

        Assert.ThrowsExactly<BsyncClockDriftException>(() => clock.Update(new BsyncHlcTimestamp(10_000, 0, "b")));
        Assert.AreEqual(0, clock.Last.WallTime); // state unchanged
        Assert.AreEqual(1_500, clock.Update(new BsyncHlcTimestamp(1_500, 0, "b")).WallTime);
    }

    [TestMethod(DisplayName = "T21 I12: a backward physical jump does not regress")]
    public void BackwardJump()
    {
        var physical = new ManualClock(5_000);
        var clock = new BsyncHybridLogicalClock("a", physical);
        var first = clock.Now();
        physical.Set(1);
        Assert.IsTrue(clock.Now() > first);
    }

    [TestMethod(DisplayName = "I12: timestamps round-trip through the default JSON cloner")]
    public void JsonRoundTrip()
    {
        var note = new Note { Id = "n", UpdatedAt = new BsyncHlcTimestamp(123, 4, "node-x") };
#pragma warning disable IL2026, IL3050
        var copy = BsyncDocumentCloner.JsonClone(note);
#pragma warning restore IL2026, IL3050
        Assert.AreEqual(note.UpdatedAt, copy.UpdatedAt);
    }
}
