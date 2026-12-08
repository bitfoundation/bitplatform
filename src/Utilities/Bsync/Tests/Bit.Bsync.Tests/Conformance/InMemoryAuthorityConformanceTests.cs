using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.Conformance;

[TestClass]
public sealed class InMemoryAuthorityConformanceTests : AuthorityConformanceTests
{
    protected override IBsyncAuthorityConformanceDriver Driver { get; } = new BsyncInMemoryAuthorityDriver();

    [TestMethod]
    [DynamicData(nameof(CaseNames))]
    public Task Conformance(string name) => RunAsync(name);
}
