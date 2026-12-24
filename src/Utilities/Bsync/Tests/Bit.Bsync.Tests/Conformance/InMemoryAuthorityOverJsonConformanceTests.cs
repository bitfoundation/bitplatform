using Bit.Bsync.Tests.TestSupport;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.Conformance;

/// <summary>The same suite with every message crossing the JSON wire encoding.</summary>
[TestClass]
public sealed class InMemoryAuthorityOverJsonConformanceTests : AuthorityConformanceTests
{
    protected override IBsyncAuthorityConformanceDriver Driver { get; } = new JsonWireDriver(new BsyncInMemoryAuthorityDriver());

    [TestMethod]
    [DynamicData(nameof(CaseNames))]
    public Task Conformance(string name) => RunAsync(name);

    private sealed class JsonWireDriver(IBsyncAuthorityConformanceDriver inner) : IBsyncAuthorityConformanceDriver
    {
        public BsyncAuthorityCapabilities Capabilities => inner.Capabilities;

        public async Task<BsyncAuthorityUnderTest> CreateAsync(BsyncAuthorityConformanceOptions options, CancellationToken cancellationToken = default) =>
            new OverJson(await inner.CreateAsync(options, cancellationToken));
    }

    private sealed class OverJson(BsyncAuthorityUnderTest target) : BsyncAuthorityUnderTest
    {
        public override IBsyncAuthority<BsyncConformanceDocument> Authority => target.Authority;

        public override IBsyncTransport<BsyncConformanceDocument> Connect(BsyncCallContext caller) =>
            new JsonWireTransport<BsyncConformanceDocument>(target.Connect(caller), BsyncConformanceJsonContext.Default);

        public override Task PurgeTombstonesAsync(string scope, long throughVersion, CancellationToken cancellationToken = default) =>
            target.PurgeTombstonesAsync(scope, throughVersion, cancellationToken);

        public override Task PurgeReceiptsAsync(string scope, long throughVersion, CancellationToken cancellationToken = default) =>
            target.PurgeReceiptsAsync(scope, throughVersion, cancellationToken);

        public override Task BeginNewEpochAsync(long versionFloor, CancellationToken cancellationToken = default) =>
            target.BeginNewEpochAsync(versionFloor, cancellationToken);

        public override ValueTask DisposeAsync() => target.DisposeAsync();
    }
}
