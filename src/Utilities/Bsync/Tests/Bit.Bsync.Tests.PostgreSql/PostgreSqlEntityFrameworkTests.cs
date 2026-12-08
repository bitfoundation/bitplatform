using System.Data.Common;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.PostgreSql;

/// <summary>D9 on PostgreSQL: EF Core entity sets as sync collections.</summary>
[TestClass]
public sealed class PostgreSqlEntityFrameworkTests : EntityFrameworkConformance
{
    private PostgresDatabase _database = null!;

    protected override async Task CreateDatabaseAsync() => _database = await PostgresDatabase.CreateAsync();

    protected override async Task DropDatabaseAsync() => await _database.DisposeAsync();

    protected override async Task<IBsyncAuthority<Note>> AuthorityAsync(IBsyncWriteHandler<Note>? handler) =>
        await _database.AuthorityAsync(configure: o => new()
        {
            DataSource = o.DataSource,
            DocumentType = o.DocumentType,
            Collection = o.Collection,
            PhysicalClock = o.PhysicalClock,
            WriteHandler = handler,
        });

    protected override DbContextOptions<NoteDb> Options(DbConnection? connection = null) =>
        connection is null
            ? new DbContextOptionsBuilder<NoteDb>().UseNpgsql(_database.ConnectionString).Options
            : new DbContextOptionsBuilder<NoteDb>().UseNpgsql(connection).Options;
}
