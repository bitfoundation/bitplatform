using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Bit.Bsync.Tests.TestSupport;

/// <summary>An application context whose model has the Bsync server tables (O2).</summary>
public sealed class BsyncTablesDb(DbContextOptions<BsyncTablesDb> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.AddBitBsync();
}

/// <summary>An application context without the Bsync tables: the authority must refuse it.</summary>
public sealed class NoBsyncDb(DbContextOptions<NoBsyncDb> options) : DbContext(options);

/// <summary>A SQLite database file for the EF Core authority (O1), in a folder of its own that is deleted on dispose.</summary>
public sealed class EntityFrameworkSqliteFile : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("bsync-ef-").FullName;

    public EntityFrameworkSqliteFile() => Path = System.IO.Path.Combine(_directory, "authority.db");

    public string Path { get; }

    public string ConnectionString => $"Data Source={Path}";

    public DbContextOptions<BsyncTablesDb> Options => new DbContextOptionsBuilder<BsyncTablesDb>().UseSqlite(ConnectionString).Options;

    public BsyncTablesDb Create() => new(Options);

    /// <summary>Creates the tables from the model, as a migration would, optionally in WAL mode.</summary>
    public async Task CreateTablesAsync(bool wal = false)
    {
        await using var db = Create();
        await db.Database.EnsureCreatedAsync();
        if (wal)
        {
            await db.Database.ExecuteSqlRawAsync("PRAGMA journal_mode=WAL;");
        }
    }

    /// <summary>The database's tables and indexes, from <c>sqlite_master</c>.</summary>
    public async Task<List<string>> SchemaAsync()
    {
        await using var connection = new SqliteConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT type || ' ' || name FROM sqlite_master ORDER BY name";
        var names = new List<string>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            names.Add(reader.GetString(0));
        }

        return names;
    }

    public void Dispose()
    {
        using (var connection = new SqliteConnection(ConnectionString))
        {
            SqliteConnection.ClearPool(connection);
        }

        TestDirectory.Delete(_directory);
    }
}
