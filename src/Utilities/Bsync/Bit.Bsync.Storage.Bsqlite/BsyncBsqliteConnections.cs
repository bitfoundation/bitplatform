using System.Data;
using System.Globalization;
using System.Runtime.CompilerServices;
using Bit.Bsqlite;

namespace Bit.Bsync;

/// <summary>What every Bsync store on one Bsqlite connection shares: the turn they take, and the collection scopes.</summary>
internal static class BsyncBsqliteConnections
{
    // A Bsqlite connection is one SQLite connection shared by everything that uses it, and an ADO.NET command without a
    // transaction joins the one open on its connection. So Bsync's operations on a connection take turns: a read never
    // runs inside another Bsync operation's open transaction, where it would see writes that may still roll back.
    private static readonly ConditionalWeakTable<BsqliteConnection, SemaphoreSlim> Gates = new();

    /// <summary>
    /// Separates the account from the collection in a scope. A control character, so it is never part of a collection
    /// name (<see cref="BsyncIds.IsValid"/>): the collection is what follows the last one, whatever the account holds.
    /// </summary>
    private const char AccountSeparator = '\u001f';

    /// <summary>The turn Bsync's operations on <paramref name="connection"/> take.</summary>
    public static SemaphoreSlim GateOf(BsqliteConnection connection) => Gates.GetValue(connection, static _ => new SemaphoreSlim(1, 1));

    /// <summary>The value of the <c>collection</c> column for a collection's replica of an account (or of none).</summary>
    public static string Scope(string? account, string collection) =>
        account is null ? collection : account + AccountSeparator + collection;

    /// <summary>
    /// Deletes every row of <paramref name="scope"/> (records, index rows, metadata including an account's replica
    /// identity) in one transaction. Nothing to delete is not an error; neither is a database without Bsync's tables.
    /// </summary>
    public static async Task DeleteScopeAsync(BsqliteConnection connection, string scope, CancellationToken cancellationToken)
    {
        var gate = GateOf(connection);
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await using (var exists = connection.CreateCommand())
            {
                exists.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'bs_meta'";
                if (Convert.ToInt64(await exists.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false), CultureInfo.InvariantCulture) == 0)
                {
                    return;
                }
            }

            // Brings an older schema up to date first, so every table the statements name exists.
            await BsyncSqliteSchema.EnsureAsync(connection, walJournal: false, sharedDatabase: true, SchemaError, cancellationToken).ConfigureAwait(false);
            await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken).ConfigureAwait(false);
            await using var batch = connection.CreateBatch();
            batch.Transaction = transaction;
            foreach (var sql in new[] { BsyncSqliteStatements.DeleteScopeRecords, BsyncSqliteStatements.ClearIndexRows, BsyncSqliteStatements.DeleteScopeMeta })
            {
                var command = new BsqliteBatchCommand { CommandText = sql };
                command.Parameters.Add("$c", scope);
                batch.BatchCommands.Add(command);
            }

            await batch.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(CancellationToken.None).ConfigureAwait(false);
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>A database this version cannot use: <c>outdated</c>, and nothing was changed.</summary>
    public static Exception SchemaError(string message) => new BsyncLocalStoreUnavailableException("outdated", message);
}
