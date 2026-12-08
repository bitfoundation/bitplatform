using Bit.Bsync.Tests.Conformance;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.BsqliteStore;

/// <summary>O8: the shared store contract on the Bsqlite store, on Bsqlite's file-system backend (Blazor Hybrid).</summary>
[TestClass]
public sealed class BsqliteLocalStoreConformanceTests : LocalStoreConformanceTests, IDisposable
{
    private readonly BsqliteTestDatabase _database = new();

    protected override async Task<IBsyncLocalStore<BsyncConformanceDocument>> CreateStoreAsync() =>
        await _database.OpenConformanceAsync();

    protected override async Task<IBsyncLocalStore<BsyncConformanceDocument>> CreateIndexedStoreAsync() =>
        await _database.OpenConformanceAsync(BsyncLocalStoreIndexConformance.Indexes);

    public void Dispose() => _database.Dispose();
}
