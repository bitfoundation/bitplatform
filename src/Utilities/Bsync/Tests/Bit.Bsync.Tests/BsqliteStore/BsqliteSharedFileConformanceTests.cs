using Bit.Bsync.Tests.Conformance;
using Bit.Bsync.Tests.Sqlite;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.BsqliteStore;

/// <summary>
/// O8: the shared store contract with two Bsqlite sessions on one file (two windows of a Blazor Hybrid app): writes go
/// through one, reads through the other.
/// </summary>
[TestClass]
public sealed class BsqliteSharedFileConformanceTests : LocalStoreConformanceTests, IDisposable
{
    private readonly BsqliteTestDatabase _database = new();

    protected override async Task<IBsyncLocalStore<BsyncConformanceDocument>> CreateStoreAsync() =>
        new SplitStore<BsyncConformanceDocument>(
            await _database.OpenConformanceAsync(connection: await _database.ConnectAsync()),
            await _database.OpenConformanceAsync(connection: await _database.ConnectAsync()));

    protected override async Task<IBsyncLocalStore<BsyncConformanceDocument>> CreateIndexedStoreAsync() =>
        new SplitStore<BsyncConformanceDocument>(
            await _database.OpenConformanceAsync(BsyncLocalStoreIndexConformance.Indexes, connection: await _database.ConnectAsync()),
            await _database.OpenConformanceAsync(BsyncLocalStoreIndexConformance.Indexes, connection: await _database.ConnectAsync()));

    public void Dispose() => _database.Dispose();
}
