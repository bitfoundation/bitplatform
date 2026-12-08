using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.Conformance;

[TestClass]
public sealed class InMemoryLocalStoreConformanceTests : LocalStoreConformanceTests
{
    protected override Task<IBsyncLocalStore<BsyncConformanceDocument>> CreateStoreAsync() =>
        Task.FromResult<IBsyncLocalStore<BsyncConformanceDocument>>(new BsyncInMemoryLocalStore<BsyncConformanceDocument>(BsyncDocumentCloner.Json(BsyncConformanceJsonContext.Default.BsyncConformanceDocument)));

    protected override Task<IBsyncLocalStore<BsyncConformanceDocument>> CreateIndexedStoreAsync() =>
        Task.FromResult<IBsyncLocalStore<BsyncConformanceDocument>>(new BsyncInMemoryLocalStore<BsyncConformanceDocument>(BsyncDocumentCloner.Json(BsyncConformanceJsonContext.Default.BsyncConformanceDocument), BsyncLocalStoreIndexConformance.Indexes));
}
