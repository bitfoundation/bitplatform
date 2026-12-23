using System.Data;
using System.Data.Common;
using System.Globalization;

namespace Bit.Bsync;

/// <summary>
/// The SQLite store's schema: creation, forward migration and the version check (ADR-004, I17). Compiled into
/// <c>Bit.Bsync.Storage.Sqlite</c> (Microsoft.Data.Sqlite) and, as a linked source file, into
/// <c>Bit.Bsync.Storage.Bsqlite</c> (Bit.Bsqlite), so both stores keep the same tables. The schema version is the
/// <see cref="SchemaVersionKey"/> row of the database scope in Bsync's metadata table; the SQLite store, which owns its
/// file, also mirrors it in <c>PRAGMA user_version</c>, which the Bsqlite store leaves to the application.
/// </summary>
internal static class BsyncSqliteSchema
{
    public const int CurrentVersion = 7;

    public const string DatabaseScope = "";

    /// <summary>The metadata key (database scope) of the schema version. Databases written before it kept the version only in <c>PRAGMA user_version</c>.</summary>
    public const string SchemaVersionKey = "schema_version";

    private const string MetaTable = "bs_meta";

    /// <summary>The <c>bs_records</c> columns of schema 1, in declaration order.</summary>
    public const string Version1Columns =
        "collection, id, id_key, current, updated_at, deleted, base, base_version, is_dirty, local_revision, pending_id, " +
        "pending_revision, pending_base_version, pending_payload, rejection_revision, rejection_code, rejection_message, " +
        "observed, observed_version, generation, missing";

    /// <summary>The columns schema 2 added.</summary>
    public const string Version2Columns = "conflict_server, conflict_server_version, conflict_local, conflict_base";

    /// <summary>The columns schema 3 added.</summary>
    public const string Version3Columns = "group_id, group_members, pending_group, pending_group_size";

    public const string Version4Columns = "base_same";

    /// <summary>The record columns schema 5 added.</summary>
    public const string Version5Columns = "rejection_arguments";

    /// <summary>The record columns schema 6 added.</summary>
    public const string Version6Columns = "conflict_earlier";

    /// <summary>The record columns schema 7 added.</summary>
    public const string Version7Columns = "sent_generation, confirmed_revision";

    private const string Version1 = """
        CREATE TABLE bs_meta (
            collection TEXT NOT NULL,
            key TEXT NOT NULL,
            value TEXT NOT NULL,
            PRIMARY KEY (collection, key)
        ) WITHOUT ROWID;

        CREATE TABLE bs_records (
            collection TEXT NOT NULL,
            id TEXT NOT NULL,
            id_key BLOB NOT NULL,
            current TEXT NOT NULL,
            updated_at TEXT NOT NULL,
            deleted INTEGER NOT NULL,
            base TEXT,
            base_version INTEGER,
            is_dirty INTEGER NOT NULL,
            local_revision INTEGER NOT NULL,
            pending_id TEXT,
            pending_revision INTEGER,
            pending_base_version INTEGER,
            pending_payload TEXT,
            rejection_revision INTEGER,
            rejection_code TEXT,
            rejection_message TEXT,
            observed TEXT,
            observed_version INTEGER,
            generation INTEGER NOT NULL,
            missing INTEGER NOT NULL,
            PRIMARY KEY (collection, id)
        );

        CREATE INDEX bs_records_pending ON bs_records (collection, updated_at, id_key)
            WHERE is_dirty = 1 AND rejection_code IS NULL;
        CREATE INDEX bs_records_dirty ON bs_records (collection) WHERE is_dirty = 1;
        CREATE INDEX bs_records_stale ON bs_records (collection, id_key) WHERE is_dirty = 0 AND missing = 0;
        CREATE INDEX bs_records_visible ON bs_records (collection, id_key) WHERE missing = 0;
        """;

    // 1 -> 2: unresolved conflicts. Additive only.
    private const string MigrationTo2 = """
        ALTER TABLE bs_records ADD COLUMN conflict_server TEXT;
        ALTER TABLE bs_records ADD COLUMN conflict_server_version INTEGER;
        ALTER TABLE bs_records ADD COLUMN conflict_local TEXT;
        ALTER TABLE bs_records ADD COLUMN conflict_base TEXT;
        CREATE INDEX bs_records_conflicts ON bs_records (collection, id_key) WHERE conflict_local IS NOT NULL;
        """;

    // 2 -> 3: dependency groups. Additive only.
    // Schema 4 (D8): a clean record's base equals its current state; base_same = 1 stores it once (base is NULL).
    private const string MigrationTo4 = """
        ALTER TABLE bs_records ADD COLUMN base_same INTEGER NOT NULL DEFAULT 0;
        """;

    // Schema 5 (ADR-018): declared secondary indexes. Rows exist for live, visible records of indexes the writing store
    // declared; the bs_meta key 'indexes' names the set the rows were built for.
    private const string MigrationTo5 = """
        ALTER TABLE bs_records ADD COLUMN rejection_arguments TEXT;
        CREATE TABLE bs_index (
            collection TEXT NOT NULL,
            name TEXT NOT NULL,
            key BLOB NOT NULL,
            id_key BLOB NOT NULL,
            PRIMARY KEY (collection, name, key, id_key)
        ) WITHOUT ROWID;
        CREATE INDEX bs_index_record ON bs_index (collection, id_key);
        """;

    // Schema 6: undecided local changes of earlier conflicts of a record (BsyncConflict.Earlier). Additive only.
    private const string MigrationTo6 = """
        ALTER TABLE bs_records ADD COLUMN conflict_earlier TEXT;
        """;

    // Schema 7: whether a record's unconfirmed change was sent (BsyncRecord.SentGeneration) and the newest accepted local
    // revision (BsyncRecord.ConfirmedRevision). Additive only: a pending operation stored before has neither and counts as
    // sent; a record stored before has no confirmed revision until its next accepted upload.
    private const string MigrationTo7 = """
        ALTER TABLE bs_records ADD COLUMN sent_generation INTEGER;
        ALTER TABLE bs_records ADD COLUMN confirmed_revision INTEGER;
        """;

    private const string MigrationTo3 = """
        ALTER TABLE bs_records ADD COLUMN group_id TEXT;
        ALTER TABLE bs_records ADD COLUMN group_members TEXT;
        ALTER TABLE bs_records ADD COLUMN pending_group TEXT;
        ALTER TABLE bs_records ADD COLUMN pending_group_size INTEGER;
        """;

    /// <summary>Creates the current schema, or upgrades an older one in place, in one transaction.</summary>
    /// <param name="connection">An open connection.</param>
    /// <param name="walJournal">
    /// Whether to switch the file to WAL journaling first: the SQLite store does; Bsqlite cannot (no web VFS has the
    /// shared memory WAL needs, so it refuses the statement everywhere) and keeps its rollback journal.
    /// </param>
    /// <param name="sharedDatabase">
    /// Whether the database may hold an application's own tables (Bsqlite): <c>PRAGMA user_version</c> is then the
    /// application's. Bsync reads it only once, from a database an earlier Bsync wrote (its tables exist but their
    /// metadata holds no version), copies it into its metadata and sets it back to 0, and never writes it otherwise. The
    /// SQLite store owns its file and keeps mirroring the version in <c>user_version</c>.
    /// </param>
    /// <param name="schemaError">Creates the exception for a database this version cannot use (the store's own type).</param>
    /// <param name="cancellationToken">Cancels before the commit.</param>
    /// <exception cref="Exception">From <paramref name="schemaError"/>: the database uses a newer schema, or its version is unreadable; it is left untouched.</exception>
    public static async Task EnsureAsync(DbConnection connection, bool walJournal, bool sharedDatabase, Func<string, Exception> schemaError, CancellationToken cancellationToken)
    {
        if (walJournal)
        {
            await ExecuteAsync(connection, null, "PRAGMA journal_mode = WAL", cancellationToken).ConfigureAwait(false);
        }

        // Serializable is BEGIN IMMEDIATE for both providers.
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken).ConfigureAwait(false);
        var (version, recorded) = await ReadStoredVersionAsync(connection, transaction, sharedDatabase, schemaError, cancellationToken).ConfigureAwait(false);
        if (version > CurrentVersion)
        {
            throw schemaError(
                $"The database uses Bsync SQLite schema {version}; this version supports up to {CurrentVersion}. Upgrade the application.");
        }

        if (version == CurrentVersion && recorded)
        {
            // A file the Bsqlite store upgraded (it leaves user_version to the application), or whose user_version was
            // changed, mirrors the recorded version again: recovery falls back to the mirror when the metadata is damaged.
            if (!sharedDatabase && await UserVersionAsync(connection, transaction, cancellationToken).ConfigureAwait(false) != CurrentVersion)
            {
                await ExecuteAsync(connection, transaction, $"PRAGMA user_version = {CurrentVersion}", cancellationToken).ConfigureAwait(false);
                await transaction.CommitAsync(CancellationToken.None).ConfigureAwait(false);
            }

            return;
        }

        // Read from user_version (an earlier Bsync's database): moved into the metadata below, in this transaction.
        var fromUserVersion = version != 0 && !recorded;

        if (version == 0)
        {
            await ExecuteAsync(connection, transaction, Version1, cancellationToken).ConfigureAwait(false);
            await SetMetaAsync(connection, transaction, DatabaseScope, "replica_id", NewId(), cancellationToken).ConfigureAwait(false);
            await SetMetaAsync(connection, transaction, DatabaseScope, "incarnation", NewId(), cancellationToken).ConfigureAwait(false);
        }

        // Existing records, pending operations and metadata are untouched; every step commits or rolls back with the
        // version change.
        if (version < 2)
        {
            await ExecuteAsync(connection, transaction, MigrationTo2, cancellationToken).ConfigureAwait(false);
        }

        if (version < 3)
        {
            await ExecuteAsync(connection, transaction, MigrationTo3, cancellationToken).ConfigureAwait(false);
        }

        if (version < 4)
        {
            await ExecuteAsync(connection, transaction, MigrationTo4, cancellationToken).ConfigureAwait(false);
        }

        if (version < 5)
        {
            await ExecuteAsync(connection, transaction, MigrationTo5, cancellationToken).ConfigureAwait(false);
        }

        if (version < 6)
        {
            await ExecuteAsync(connection, transaction, MigrationTo6, cancellationToken).ConfigureAwait(false);
        }

        if (version < 7)
        {
            await ExecuteAsync(connection, transaction, MigrationTo7, cancellationToken).ConfigureAwait(false);
        }

        await SetMetaAsync(connection, transaction, DatabaseScope, SchemaVersionKey, CurrentVersion.ToString(CultureInfo.InvariantCulture), cancellationToken).ConfigureAwait(false);
        if (!sharedDatabase)
        {
            await ExecuteAsync(connection, transaction, $"PRAGMA user_version = {CurrentVersion}", cancellationToken).ConfigureAwait(false);
        }
        else if (fromUserVersion)
        {
            // The one write of a shared database's user_version: hands it back to the application. An earlier Bsync that
            // opens the database now finds 0 and fails to create tables that exist (rolled back, nothing changed) instead
            // of misreading a later schema as the one it last wrote.
            await ExecuteAsync(connection, transaction, "PRAGMA user_version = 0", cancellationToken).ConfigureAwait(false);
        }

        await transaction.CommitAsync(CancellationToken.None).ConfigureAwait(false);
    }

    /// <summary>
    /// Throws <paramref name="schemaError"/>'s exception when another process upgraded the database to a newer schema since
    /// this store opened it, so a store never writes rows of a schema it does not know (an older store's
    /// <c>INSERT OR REPLACE</c> would leave the newer columns NULL). Call it first in every write transaction: one
    /// primary-key read of the metadata row, under the transaction's write lock, so no upgrade can follow before the commit.
    /// </summary>
    public static async Task EnsureNotUpgradedAsync(DbConnection connection, DbTransaction transaction, Func<string, Exception> schemaError, CancellationToken cancellationToken)
    {
        if (await GetMetaAsync(connection, transaction, DatabaseScope, SchemaVersionKey, cancellationToken).ConfigureAwait(false) is { } stored
            && (!int.TryParse(stored, NumberStyles.None, CultureInfo.InvariantCulture, out var version) || version > CurrentVersion))
        {
            throw schemaError(
                $"Another process upgraded the database to Bsync SQLite schema {stored} while this version of the application (schema {CurrentVersion}) had it open; nothing was written. Upgrade the application.");
        }
    }

    /// <summary>
    /// The schema version of a database (0 when it holds no Bsync tables): the <see cref="SchemaVersionKey"/> metadata row,
    /// or <c>PRAGMA user_version</c> for a database written before that row existed.
    /// </summary>
    public static async Task<int> ReadVersionAsync(DbConnection connection, DbTransaction? transaction, CancellationToken cancellationToken)
    {
        if (await TableExistsAsync(connection, transaction, MetaTable, cancellationToken).ConfigureAwait(false)
            && await GetMetaAsync(connection, transaction, DatabaseScope, SchemaVersionKey, cancellationToken).ConfigureAwait(false) is { } stored
            && int.TryParse(stored, NumberStyles.None, CultureInfo.InvariantCulture, out var version))
        {
            return version;
        }

        return await UserVersionAsync(connection, transaction, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>The version <see cref="EnsureAsync"/> starts from, and whether the metadata row recorded it.</summary>
    private static async Task<(int Version, bool Recorded)> ReadStoredVersionAsync(DbConnection connection, DbTransaction transaction, bool sharedDatabase,
        Func<string, Exception> schemaError, CancellationToken cancellationToken)
    {
        if (!await TableExistsAsync(connection, transaction, MetaTable, cancellationToken).ConfigureAwait(false))
        {
            // No Bsync tables. In a shared database user_version is the application's; the SQLite store's own file keeps
            // its earlier behaviour (a foreign version is upgraded from, or refused as newer).
            return (sharedDatabase ? 0 : await UserVersionAsync(connection, transaction, cancellationToken).ConfigureAwait(false), false);
        }

        if (await GetMetaAsync(connection, transaction, DatabaseScope, SchemaVersionKey, cancellationToken).ConfigureAwait(false) is { } stored)
        {
            return int.TryParse(stored, NumberStyles.None, CultureInfo.InvariantCulture, out var version) && version > 0
                ? (version, true)
                : throw schemaError($"The database's Bsync schema version '{stored}' is not readable; the database was not changed.");
        }

        // Bsync's tables without the row: an earlier Bsync kept the version in user_version, which was its own then.
        var legacy = await UserVersionAsync(connection, transaction, cancellationToken).ConfigureAwait(false);
        return legacy > 0
            ? (legacy, false)
            : throw schemaError("The database holds Bsync's tables but no Bsync schema version (PRAGMA user_version was reset before Bsync moved its version into its own table); the database was not changed.");
    }

    private static async Task<int> UserVersionAsync(DbConnection connection, DbTransaction? transaction, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "PRAGMA user_version";
        return Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false), CultureInfo.InvariantCulture);
    }

    private static async Task<bool> TableExistsAsync(DbConnection connection, DbTransaction? transaction, string table, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = $name";
        BsyncSqliteStatements.Bind(command, "$name", table);
        return Convert.ToInt64(await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false), CultureInfo.InvariantCulture) != 0;
    }

    public static async Task ExecuteAsync(DbConnection connection, DbTransaction? transaction, string sql, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    public static async Task<string?> GetMetaAsync(DbConnection connection, DbTransaction? transaction, string scope, string key, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = BsyncSqliteStatements.GetMeta;
        BsyncSqliteStatements.Bind(command, "$c", scope);
        BsyncSqliteStatements.Bind(command, "$k", key);
        return await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false) as string;
    }

    public static async Task SetMetaAsync(DbConnection connection, DbTransaction transaction, string scope, string key, string value, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = BsyncSqliteStatements.SetMeta;
        BsyncSqliteStatements.Bind(command, "$c", scope);
        BsyncSqliteStatements.Bind(command, "$k", key);
        BsyncSqliteStatements.Bind(command, "$v", value);
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    public static async Task DeleteMetaAsync(DbConnection connection, DbTransaction transaction, string scope, string key, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = BsyncSqliteStatements.DeleteMeta;
        BsyncSqliteStatements.Bind(command, "$c", scope);
        BsyncSqliteStatements.Bind(command, "$k", key);
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    public static string NewId() => Guid.NewGuid().ToString("N");
}
