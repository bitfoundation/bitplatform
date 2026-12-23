using System.Diagnostics;
using Microsoft.Data.Sqlite;

namespace Bit.Bsync.Tests.TestSupport;

/// <summary>
/// Kills a helper process mid-write and waits until its SQLite databases can be opened again, as a restarted app would
/// find them. Windows signals a killed process's exit before it has released the process's file locks and unmapped its
/// <c>-shm</c> views ("the time it takes for the operating system to unlock these locks depends upon available system
/// resources", <c>LockFileEx</c>); until then the first opener's WAL recovery fails with <c>SQLITE_IOERR</c> or
/// <c>SQLITE_BUSY</c>. On a slow CI runner that window is long enough to fail a test that reopens at once.
/// </summary>
/// <remarks>
/// The recovering connection stays open until the returned handle is disposed. Closing it would make it the last
/// connection, which checkpoints and deletes the <c>-wal</c> and <c>-shm</c> files; on Windows a file the dead process
/// still maps is then only marked for deletion, and the test's next open cannot recreate it (<c>SQLITE_IOERR</c> again).
/// While it is open, the store under test joins an already recovered database.
/// </remarks>
internal static class CrashedProcess
{
    /// <summary>
    /// Kills the process tree, waits for its exit, then recovers each database. Dispose the result once the test no
    /// longer uses the databases (before deleting them).
    /// </summary>
    public static async Task<Recovered> KillAsync(Process process, CancellationToken cancellationToken, params string[] databases)
    {
        process.Kill(entireProcessTree: true);
        await process.WaitForExitAsync(cancellationToken);
        var recovered = new Recovered();
        try
        {
            foreach (var database in databases)
            {
                if (await RecoverAsync(database, cancellationToken) is { } connection)
                {
                    recovered.Connections.Add(connection);
                }
            }

            return recovered;
        }
        catch
        {
            await recovered.DisposeAsync();
            throw;
        }
    }

    /// <summary>
    /// Opens <paramref name="path"/> once the dead process no longer holds it and runs its WAL recovery. Only the
    /// transient errors of a release in progress are retried, for at most 15 seconds; corruption or any other error fails
    /// the test as before.
    /// </summary>
    private static async Task<SqliteConnection?> RecoverAsync(string path, CancellationToken cancellationToken)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        var connectionString = new SqliteConnectionStringBuilder { DataSource = path, Mode = SqliteOpenMode.ReadWrite, Pooling = false }.ToString();
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (true)
        {
            var connection = new SqliteConnection(connectionString);
            try
            {
                await connection.OpenAsync(cancellationToken);
                await using var command = connection.CreateCommand();
                command.CommandText = "PRAGMA schema_version";
                await command.ExecuteScalarAsync(cancellationToken);
                return connection;
            }
            catch (SqliteException error) when (error.SqliteErrorCode is 5 or 10 && DateTime.UtcNow < deadline)
            {
                // SQLITE_BUSY or SQLITE_IOERR while the operating system finishes releasing the dead process's handles.
                await connection.DisposeAsync();
                await Task.Delay(50, cancellationToken);
            }
            catch
            {
                await connection.DisposeAsync();
                throw;
            }
        }
    }

    /// <summary>The open recovering connections; disposing closes them.</summary>
    public sealed class Recovered : IAsyncDisposable, IDisposable
    {
        internal List<SqliteConnection> Connections { get; } = [];

        public async ValueTask DisposeAsync()
        {
            foreach (var connection in Connections)
            {
                await connection.DisposeAsync();
            }

            Connections.Clear();
        }

        public void Dispose()
        {
            foreach (var connection in Connections)
            {
                connection.Dispose();
            }

            Connections.Clear();
        }
    }
}
