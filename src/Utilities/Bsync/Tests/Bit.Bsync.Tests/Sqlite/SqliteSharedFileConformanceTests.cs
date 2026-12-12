using Bit.Bsync.Tests.Conformance;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.Sqlite;

/// <summary>The shared store contract with two store instances on one file (writes through one, reads through the other).</summary>
[TestClass]
public sealed class SqliteSharedFileConformanceTests : LocalStoreConformanceTests, IDisposable
{
    private readonly SqliteTestDatabase _database = new();

    protected override async Task<IBsyncLocalStore<BsyncConformanceDocument>> CreateStoreAsync() =>
        new SplitStore<BsyncConformanceDocument>(await _database.OpenConformanceAsync(), await _database.OpenConformanceAsync());

    protected override async Task<IBsyncLocalStore<BsyncConformanceDocument>> CreateIndexedStoreAsync() =>
        new SplitStore<BsyncConformanceDocument>(await _database.OpenConformanceAsync(BsyncLocalStoreIndexConformance.Indexes), await _database.OpenConformanceAsync(BsyncLocalStoreIndexConformance.Indexes));

    public void Dispose() => _database.Dispose();
}
