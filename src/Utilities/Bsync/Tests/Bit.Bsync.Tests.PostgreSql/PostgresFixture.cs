using Bit.Bsync.Tests.TestSupport;
using Npgsql;

namespace Bit.Bsync.Tests.PostgreSql;

/// <summary>One database per test class, created in [ClassInitialize] and dropped in [ClassCleanup].</summary>
public sealed class PostgresFixture
{
    public PostgresDatabase Database { get; private set; } = null!;

    public async Task InitializeAsync() => Database = await PostgresDatabase.CreateAsync();

    public async Task DisposeAsync() => await Database.DisposeAsync();
}
