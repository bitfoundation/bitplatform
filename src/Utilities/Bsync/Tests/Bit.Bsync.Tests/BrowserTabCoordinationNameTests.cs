using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

/// <summary>E1: the Web Locks lease and BroadcastChannel name of an account's replica of a collection.</summary>
[TestClass]
public sealed class BrowserTabCoordinationNameTests
{
    [TestMethod(DisplayName = "E1: a collection without '-' keeps the frozen bsync-{account}-{collection} name")]
    public void PlainNamesAreFrozen()
    {
        Assert.AreEqual("bsync-alice-notes", BsyncBrowserTabCoordinationFeature.Name("alice", "notes"));
        Assert.AreEqual("bsync-a-b-c", BsyncBrowserTabCoordinationFeature.Name("a-b", "c"));
    }

    [TestMethod(DisplayName = "E1: two account and collection pairs never share a lease, also when their names hold '-'")]
    public void NamesNeverCollide()
    {
        string[] parts = ["a", "b", "a-b", "b-c", "c", "-", "a-", "-c", "a~1~b", "1~a", "~"];
        var pairs = parts.SelectMany(account => parts.Select(collection => (account, collection))).ToArray();

        var names = pairs.Select(p => BsyncBrowserTabCoordinationFeature.Name(p.account, p.collection)).ToArray();

        Assert.HasCount(pairs.Length, names.Distinct(StringComparer.Ordinal));
        Assert.AreNotEqual(BsyncBrowserTabCoordinationFeature.Name("a-b", "c"), BsyncBrowserTabCoordinationFeature.Name("a", "b-c"));
    }
}
