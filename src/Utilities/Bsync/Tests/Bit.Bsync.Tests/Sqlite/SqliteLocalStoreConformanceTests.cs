using Bit.Bsync.Tests.Conformance;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.Sqlite;

/// <summary>The shared store contract, run against a real SQLite file.</summary>
[TestClass]
public sealed class SqliteLocalStoreConformanceTests : LocalStoreConformanceTests, IDisposable
{
    private readonly SqliteTestDatabase _database = new();

    protected override async Task<IBsyncLocalStore<BsyncConformanceDocument>> CreateStoreAsync() =>
        await _database.OpenConformanceAsync();

    protected override async Task<IBsyncLocalStore<BsyncConformanceDocument>> CreateIndexedStoreAsync() =>
        await _database.OpenConformanceAsync(BsyncLocalStoreIndexConformance.Indexes);

    public void Dispose() => _database.Dispose();
}
