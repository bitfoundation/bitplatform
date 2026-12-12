using System.Data.Common;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

/// <summary>
/// D9 and O3 on the EF Core authority (O1) on SQLite: the authority's tables are in one context's model and the
/// application's notes in another, on the same database file.
/// </summary>
[TestClass]
public sealed class EntityFrameworkSqliteTests : EntityFrameworkConformance
{
    private EntityFrameworkSqliteFile _file = null!;

    protected override async Task CreateDatabaseAsync()
    {
        _file = new EntityFrameworkSqliteFile();
        await _file.CreateTablesAsync();
    }

    protected override Task DropDatabaseAsync()
    {
        _file.Dispose();
        return Task.CompletedTask;
    }

    protected override async Task<IBsyncAuthority<Note>> AuthorityAsync(IBsyncWriteHandler<Note>? handler) =>
        await BsyncEntityFrameworkSyncAuthority<Note, BsyncTablesDb>.CreateAsync(new BsyncEntityFrameworkSyncAuthorityOptions<Note, BsyncTablesDb>
        {
            CreateContext = _file.Create,
            DocumentType = NoteJsonContext.Default.Note,
            Collection = "notes",
            WriteHandler = handler,
        });

    protected override DbContextOptions<NoteDb> Options(DbConnection? connection = null) =>
        connection is null
            ? new DbContextOptionsBuilder<NoteDb>().UseSqlite(_file.ConnectionString).Options
            : new DbContextOptionsBuilder<NoteDb>().UseSqlite(connection).Options;
}
