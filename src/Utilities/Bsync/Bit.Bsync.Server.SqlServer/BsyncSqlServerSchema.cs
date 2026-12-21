using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;

namespace Bit.Bsync;

/// <summary>Creates and migrates the authority's tables (ADR-011, ADR-014). Safe to run from several processes at once.</summary>
internal static partial class BsyncSqlServerSchema
{
    public const int CurrentVersion = 5;

    /// <summary>
    /// Version 1. Keys are <c>varbinary</c> holding UTF-16BE bytes: exact equality (an <c>nvarchar</c> comparison ignores
    /// trailing spaces even with a binary collation) and UTF-16 ordinal order. <c>varbinary</c> comparison ignores trailing
    /// zero bytes, which cannot make two valid ids equal because <see cref="BsyncIds"/> excludes U+0000.
    /// <c>feed_id</c> is a surrogate key only, never a feed position. Documents are clustered in feed order.
    /// </summary>
    private const string Version1 = """
        CREATE TABLE {0}.[meta] (
            [key] varchar(64) NOT NULL CONSTRAINT [meta_pk] PRIMARY KEY,
            [value] nvarchar(400) NOT NULL
        );

        CREATE TABLE {0}.[feeds] (
            [feed_id] int IDENTITY(1, 1) NOT NULL CONSTRAINT [feeds_pk] PRIMARY KEY,
            [collection_key] varbinary(512) NOT NULL,
            [scope_key] varbinary(512) NOT NULL,
            [collection] nvarchar(256) NOT NULL,
            [scope] nvarchar(256) NOT NULL,
            [sequence] bigint NOT NULL,
            [purged_through] bigint NOT NULL
        );

        CREATE UNIQUE INDEX [feeds_key] ON {0}.[feeds] ([collection_key], [scope_key]);

        CREATE TABLE {0}.[documents] (
            [feed_id] int NOT NULL,
            [id_key] varbinary(512) NOT NULL,
            [id] nvarchar(256) NOT NULL,
            [version] bigint NOT NULL,
            [deleted] bit NOT NULL,
            [document] nvarchar(max) NOT NULL,
            CONSTRAINT [documents_pk] PRIMARY KEY NONCLUSTERED ([feed_id], [id_key])
        );

        -- Feed order is the clustered index: a pull reads one index and holds one row lock at a time, so under locking
        -- READ COMMITTED it can wait for a writer but never deadlock with one (no key lookup).
        CREATE UNIQUE CLUSTERED INDEX [documents_feed] ON {0}.[documents] ([feed_id], [version]);

        CREATE TABLE {0}.[receipts] (
            [feed_id] int NOT NULL,
            [operation_key] varbinary(512) NOT NULL,
            [fingerprint] char(64) NOT NULL,
            [kind] smallint NOT NULL,
            [version] bigint NULL,
            [error_code] nvarchar(256) NULL,
            [message] nvarchar(max) NULL,
            [document] nvarchar(max) NULL,
            CONSTRAINT [receipts_pk] PRIMARY KEY CLUSTERED ([feed_id], [operation_key])
        );

        CREATE INDEX [receipts_accepted] ON {0}.[receipts] ([feed_id], [version]) WHERE [kind] = 0;
        """;

    /// <summary>
    /// Version 2 (ADR-015): one access row per document and principal that can or could read it, at the version of its last
    /// change. Clustered per principal in version order, so a member's pull reads only its own rows.
    /// </summary>
    private const string Version2 = """
        CREATE TABLE {0}.[document_access] (
            [feed_id] int NOT NULL,
            [principal_key] varbinary(512) NOT NULL,
            [version] bigint NOT NULL,
            [id_key] varbinary(512) NOT NULL,
            [id] nvarchar(256) NOT NULL,
            [granted] bit NOT NULL,
            CONSTRAINT [document_access_pk] PRIMARY KEY CLUSTERED ([feed_id], [principal_key], [version])
        );

        CREATE UNIQUE INDEX [document_access_document] ON {0}.[document_access] ([feed_id], [id_key], [principal_key]) INCLUDE ([granted]);
        """;

    /// <summary>Version 3 (task C5): receipts keep the arguments of a rejection, so a replay returns them.</summary>
    private const string Version3 = """
        IF COL_LENGTH(N'{0}.[receipts]', N'arguments') IS NULL
            EXEC(N'ALTER TABLE {0}.[receipts] ADD [arguments] nvarchar(max) NULL');
        """;

    /// <summary>
    /// Version 4 (P1, P3, P4, P5): table types for set-based pushes, receipt timestamps (age-based purging of every kind),
    /// a <c>rowversion</c> on feeds so commit polling reads only the feeds that changed, and persisted head samples for
    /// retention. Each statement runs on its own, so later ones see the columns earlier ones add.
    /// </summary>
    private static readonly string[] Version4 =
    [
        "IF TYPE_ID(N'{0}.[key_list]') IS NULL EXEC(N'CREATE TYPE {0}.[key_list] AS TABLE ([k] varbinary(512) NOT NULL PRIMARY KEY)')",
        "IF TYPE_ID(N'{0}.[document_rows]') IS NULL EXEC(N'CREATE TYPE {0}.[document_rows] AS TABLE ([id_key] varbinary(512) NOT NULL PRIMARY KEY, [id] nvarchar(256) NOT NULL, [version] bigint NOT NULL, [deleted] bit NOT NULL, [document] nvarchar(max) NOT NULL)')",
        "IF TYPE_ID(N'{0}.[access_rows]') IS NULL EXEC(N'CREATE TYPE {0}.[access_rows] AS TABLE ([id_key] varbinary(512) NOT NULL, [principal_key] varbinary(512) NOT NULL, [id] nvarchar(256) NOT NULL, [version] bigint NOT NULL, [granted] bit NOT NULL, PRIMARY KEY ([id_key], [principal_key]))')",
        "IF TYPE_ID(N'{0}.[receipt_rows]') IS NULL EXEC(N'CREATE TYPE {0}.[receipt_rows] AS TABLE ([operation_key] varbinary(512) NOT NULL PRIMARY KEY, [fingerprint] char(64) NOT NULL, [kind] smallint NOT NULL, [version] bigint NULL, [error_code] nvarchar(256) NULL, [message] nvarchar(max) NULL, [document] nvarchar(max) NULL, [arguments] nvarchar(max) NULL)')",
        "IF COL_LENGTH(N'{0}.[receipts]', N'created_at') IS NULL EXEC(N'ALTER TABLE {0}.[receipts] ADD [created_at] datetime2(3) NOT NULL CONSTRAINT [receipts_created_at] DEFAULT SYSUTCDATETIME()')",
        "IF INDEXPROPERTY(OBJECT_ID(N'{0}.[receipts]'), N'receipts_age', 'IndexID') IS NULL EXEC(N'CREATE INDEX [receipts_age] ON {0}.[receipts] ([created_at])')",
        "IF COL_LENGTH(N'{0}.[feeds]', N'changed') IS NULL EXEC(N'ALTER TABLE {0}.[feeds] ADD [changed] rowversion')",
        "IF INDEXPROPERTY(OBJECT_ID(N'{0}.[feeds]'), N'feeds_changed', 'IndexID') IS NULL EXEC(N'CREATE INDEX [feeds_changed] ON {0}.[feeds] ([collection_key], [changed]) INCLUDE ([scope])')",
        "IF OBJECT_ID(N'{0}.[head_samples]', N'U') IS NULL EXEC(N'CREATE TABLE {0}.[head_samples] ([feed_id] int NOT NULL, [recorded_at] datetime2(3) NOT NULL, [version] bigint NOT NULL, CONSTRAINT [head_samples_pk] PRIMARY KEY ([feed_id], [recorded_at]))')",
    ];

    /// <summary>
    /// Version 5: feed ids are <c>bigint</c>, so a database that creates more than 2^31 feeds (scopes times collections, or
    /// identity values lost to rolled-back inserts) never runs out. A key column cannot change type under its indexes, so
    /// each table drops the indexes on <c>feed_id</c>, changes the column (the identity stays) and recreates them as
    /// version 1, 2 and 4 created them. Every statement checks the column first, so a half-applied script can run again;
    /// a new database converts empty tables. The authority applies each table's statement in a transaction of its own.
    /// </summary>
    private static readonly string[] Version5 =
    [
        WhenFeedIdIsInt("feeds", """
            ALTER TABLE {0}.[feeds] DROP CONSTRAINT [feeds_pk];
            ALTER TABLE {0}.[feeds] ALTER COLUMN [feed_id] bigint NOT NULL;
            ALTER TABLE {0}.[feeds] ADD CONSTRAINT [feeds_pk] PRIMARY KEY ([feed_id]);
            """),
        WhenFeedIdIsInt("documents", """
            DROP INDEX [documents_feed] ON {0}.[documents];
            ALTER TABLE {0}.[documents] DROP CONSTRAINT [documents_pk];
            ALTER TABLE {0}.[documents] ALTER COLUMN [feed_id] bigint NOT NULL;
            CREATE UNIQUE CLUSTERED INDEX [documents_feed] ON {0}.[documents] ([feed_id], [version]);
            ALTER TABLE {0}.[documents] ADD CONSTRAINT [documents_pk] PRIMARY KEY NONCLUSTERED ([feed_id], [id_key]);
            """),
        WhenFeedIdIsInt("receipts", """
            DROP INDEX [receipts_accepted] ON {0}.[receipts];
            ALTER TABLE {0}.[receipts] DROP CONSTRAINT [receipts_pk];
            ALTER TABLE {0}.[receipts] ALTER COLUMN [feed_id] bigint NOT NULL;
            ALTER TABLE {0}.[receipts] ADD CONSTRAINT [receipts_pk] PRIMARY KEY CLUSTERED ([feed_id], [operation_key]);
            CREATE INDEX [receipts_accepted] ON {0}.[receipts] ([feed_id], [version]) WHERE [kind] = 0;
            """),
        WhenFeedIdIsInt("document_access", """
            DROP INDEX [document_access_document] ON {0}.[document_access];
            ALTER TABLE {0}.[document_access] DROP CONSTRAINT [document_access_pk];
            ALTER TABLE {0}.[document_access] ALTER COLUMN [feed_id] bigint NOT NULL;
            ALTER TABLE {0}.[document_access] ADD CONSTRAINT [document_access_pk] PRIMARY KEY CLUSTERED ([feed_id], [principal_key], [version]);
            CREATE UNIQUE INDEX [document_access_document] ON {0}.[document_access] ([feed_id], [id_key], [principal_key]) INCLUDE ([granted]);
            """),
        WhenFeedIdIsInt("head_samples", """
            ALTER TABLE {0}.[head_samples] DROP CONSTRAINT [head_samples_pk];
            ALTER TABLE {0}.[head_samples] ALTER COLUMN [feed_id] bigint NOT NULL;
            ALTER TABLE {0}.[head_samples] ADD CONSTRAINT [head_samples_pk] PRIMARY KEY ([feed_id], [recorded_at]);
            """),
    ];

    // Runs the statements only while the table's feed_id is still int (system type 56); {0} stays the schema placeholder.
    private static string WhenFeedIdIsInt(string table, string statements) =>
        $"IF EXISTS (SELECT 1 FROM sys.columns WHERE [object_id] = OBJECT_ID(N'{{0}}.[{table}]') AND [name] = N'feed_id' AND [system_type_id] = 56)\nBEGIN\n{statements}\nEND";

    /// <summary>Validates and quotes a schema name.</summary>
    public static string Quote(string schema)
    {
        if (!SchemaName().IsMatch(schema))
        {
            throw new ArgumentException("The schema name must be 1-64 letters, digits or underscores, starting with a letter or underscore.", nameof(schema));
        }

        return $"[{schema}]";
    }

    /// <summary>
    /// The statements that bring <paramref name="schema"/> from <paramref name="fromVersion"/> (0: no Bsync tables) to
    /// <see cref="CurrentVersion"/>, each one batch, for an application that manages its schema with migrations (O2). A new
    /// database gets its own epoch.
    /// </summary>
    public static IReadOnlyList<string> Script(string schema, int fromVersion)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(fromVersion);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(fromVersion, CurrentVersion);
        var quoted = Quote(schema);
        var script = new List<string>();
        for (var version = fromVersion; version < CurrentVersion; version++)
        {
            switch (version)
            {
                case 0:
                    script.Add($"IF SCHEMA_ID(N'{schema}') IS NULL EXEC (N'CREATE SCHEMA {quoted}')");
                    script.Add(string.Format(CultureInfo.InvariantCulture, Version1, quoted));
                    break;
                case 1:
                    script.Add(string.Format(CultureInfo.InvariantCulture, Version2, quoted));
                    break;
                case 2:
                    script.Add(string.Format(CultureInfo.InvariantCulture, Version3, quoted));
                    break;
                case 3:
                    script.AddRange(Version4.Select(statement => string.Format(CultureInfo.InvariantCulture, statement, quoted)));
                    break;
                default:
                    script.AddRange(Version5.Select(statement => string.Format(CultureInfo.InvariantCulture, statement, quoted)));
                    break;
            }
        }

        if (fromVersion < CurrentVersion)
        {
            script.Add(fromVersion == 0
                ? $"INSERT INTO {quoted}.[meta] ([key], [value]) VALUES ('schema_version', '{CurrentVersion}'), ('epoch', 'mssql-' + LOWER(REPLACE(CONVERT(nvarchar(36), NEWID()), '-', ''))), ('version_floor', '0')"
                : $"UPDATE {quoted}.[meta] SET [value] = '{CurrentVersion}' WHERE [key] = 'schema_version'");
        }

        return script;
    }

    /// <summary>
    /// Returns the epoch of a database whose schema the application manages (O2): nothing is created or upgraded, and a
    /// missing or older schema is refused with the statements to apply.
    /// </summary>
    public static async Task<string> VerifyAsync(Func<SqlConnection> createConnection, string schema, CancellationToken cancellationToken)
    {
        var quoted = Quote(schema);
        await using var connection = createConnection();
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
        await using (var exists = new SqlCommand("SELECT OBJECT_ID(@meta, N'U')", connection))
        {
            exists.Parameters.AddWithValue("@meta", $"{quoted}.[meta]");
            if (await exists.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false) is DBNull or null)
            {
                throw new BsyncSqlServerSchemaException(
                    $"The database has no Bsync tables in schema {quoted}. Apply BitBsyncServerSqlServer.GetSchemaScript() in a migration, or let the authority create them (createSchema: true).");
            }
        }

        var meta = new Dictionary<string, string>(StringComparer.Ordinal);
        await using (var read = new SqlCommand($"SELECT [key], [value] FROM {quoted}.[meta] WHERE [key] IN ('schema_version', 'epoch')", connection))
        await using (var reader = await read.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false))
        {
            while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                meta[reader.GetString(0)] = reader.GetString(1);
            }
        }

        var version = int.Parse(meta["schema_version"], CultureInfo.InvariantCulture);
        if (version > CurrentVersion)
        {
            throw new BsyncSqlServerSchemaException($"The database uses Bsync SQL Server schema {version}; this version supports up to {CurrentVersion}. Upgrade the application.");
        }

        if (version < CurrentVersion)
        {
            throw new BsyncSqlServerSchemaException(
                $"The database uses Bsync SQL Server schema {version}; this version needs {CurrentVersion}. Apply BitBsyncServerSqlServer.GetSchemaScript(\"{schema}\", {version}) in a migration.");
        }

        return meta["epoch"];
    }

    /// <summary>Ensures the schema exists at the current version and returns the epoch.</summary>
    /// <remarks>
    /// An upgrade can rewrite large tables, so its statements run without a command timeout: a timeout would roll the
    /// upgrade back on every start. Versions 1 to 4 are applied in one transaction; version 5 converts each table in a
    /// transaction of its own (each step checks the column first), so the log never holds more than one table's rewrite
    /// and an interrupted upgrade resumes with the tables still left. Every transaction holds the schema lock.
    /// </remarks>
    public static async Task<string> EnsureAsync(Func<SqlConnection> createConnection, string schema, CancellationToken cancellationToken)
    {
        var quoted = Quote(schema);
        await using var connection = createConnection();
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
        var version = await LockedAsync(connection, schema, async transaction =>
        {
            var version = await ReadVersionAsync(connection, transaction, quoted, cancellationToken).ConfigureAwait(false);
            if (version > CurrentVersion)
            {
                throw new BsyncSqlServerSchemaException($"The database uses Bsync SQL Server schema {version}; this version supports up to {CurrentVersion}. Upgrade the application.");
            }

            if (version == 0)
            {
                await using (var createSchema = Command("IF SCHEMA_ID(@schema) IS NULL EXEC (N'CREATE SCHEMA ' + @quoted)", connection, transaction))
                {
                    createSchema.Parameters.AddWithValue("@schema", schema);
                    createSchema.Parameters.AddWithValue("@quoted", quoted);
                    await createSchema.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
                }

                await ExecuteAsync(connection, transaction, string.Format(CultureInfo.InvariantCulture, Version1, quoted), cancellationToken).ConfigureAwait(false);
                await using var meta = Command($"INSERT INTO {quoted}.[meta] ([key], [value]) VALUES ('schema_version', '1'), ('epoch', @epoch), ('version_floor', '0')", connection, transaction);
                meta.Parameters.AddWithValue("@epoch", NewEpoch());
                await meta.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
                version = 1;
            }

            // Forward, in place, under the lock; existing feeds, documents and receipts are kept.
            if (version == 1)
            {
                await ExecuteAsync(connection, transaction, string.Format(CultureInfo.InvariantCulture, Version2, quoted), cancellationToken).ConfigureAwait(false);
                version = await MarkAsync(connection, transaction, quoted, 2, cancellationToken).ConfigureAwait(false);
            }

            if (version == 2)
            {
                await ExecuteAsync(connection, transaction, string.Format(CultureInfo.InvariantCulture, Version3, quoted), cancellationToken).ConfigureAwait(false);
                version = await MarkAsync(connection, transaction, quoted, 3, cancellationToken).ConfigureAwait(false);
            }

            if (version == 3)
            {
                foreach (var statement in Version4)
                {
                    await ExecuteAsync(connection, transaction, string.Format(CultureInfo.InvariantCulture, statement, quoted), cancellationToken).ConfigureAwait(false);
                }

                version = await MarkAsync(connection, transaction, quoted, 4, cancellationToken).ConfigureAwait(false);
            }

            return version;
        }, cancellationToken).ConfigureAwait(false);

        if (version == 4)
        {
            // One table per transaction. Another process may finish the upgrade in between: each step reads the version again.
            foreach (var statement in Version5)
            {
                await LockedAsync(connection, schema, async transaction =>
                {
                    if (await ReadVersionAsync(connection, transaction, quoted, cancellationToken).ConfigureAwait(false) == 4)
                    {
                        await ExecuteAsync(connection, transaction, string.Format(CultureInfo.InvariantCulture, statement, quoted), cancellationToken).ConfigureAwait(false);
                    }

                    return 0;
                }, cancellationToken).ConfigureAwait(false);
            }

            await LockedAsync(connection, schema, async transaction =>
                await ReadVersionAsync(connection, transaction, quoted, cancellationToken).ConfigureAwait(false) == 4
                    ? await MarkAsync(connection, transaction, quoted, 5, cancellationToken).ConfigureAwait(false)
                    : 5,
                cancellationToken).ConfigureAwait(false);
        }

        await using var readEpoch = Command($"SELECT [value] FROM {quoted}.[meta] WHERE [key] = 'epoch'", connection, null);
        return (string)(await readEpoch.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false))!;
    }

    // Runs one step in a transaction that holds the schema lock, which serializes creation and upgrades across processes.
    private static async Task<int> LockedAsync(SqlConnection connection, string schema, Func<SqlTransaction, Task<int>> step, CancellationToken cancellationToken)
    {
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        await using (var applock = Command("EXEC sp_getapplock @Resource = @resource, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 60000", connection, transaction))
        {
            applock.Parameters.AddWithValue("@resource", $"bsync-schema-{schema}");
            await applock.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }

        var result = await step(transaction).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        return result;
    }

    // 0 when the schema has no meta table yet.
    private static async Task<int> ReadVersionAsync(SqlConnection connection, SqlTransaction transaction, string quoted, CancellationToken cancellationToken)
    {
        await using (var exists = Command("SELECT OBJECT_ID(@meta, N'U')", connection, transaction))
        {
            exists.Parameters.AddWithValue("@meta", $"{quoted}.[meta]");
            if (await exists.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false) is DBNull or null)
            {
                return 0;
            }
        }

        await using var read = Command($"SELECT [value] FROM {quoted}.[meta] WHERE [key] = 'schema_version'", connection, transaction);
        return int.Parse((string)(await read.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false))!, CultureInfo.InvariantCulture);
    }

    private static async Task<int> MarkAsync(SqlConnection connection, SqlTransaction transaction, string quoted, int version, CancellationToken cancellationToken)
    {
        await ExecuteAsync(connection, transaction, string.Create(CultureInfo.InvariantCulture, $"UPDATE {quoted}.[meta] SET [value] = '{version}' WHERE [key] = 'schema_version'"), cancellationToken).ConfigureAwait(false);
        return version;
    }

    private static async Task ExecuteAsync(SqlConnection connection, SqlTransaction transaction, string sql, CancellationToken cancellationToken)
    {
        await using var command = Command(sql, connection, transaction);
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    // A schema statement: no client-side timeout (SqlClient's default is 30 seconds), since an upgrade may rewrite tables.
    private static SqlCommand Command(string sql, SqlConnection connection, SqlTransaction? transaction) =>
        new(sql, connection, transaction) { CommandTimeout = 0 };

    public static string NewEpoch() => $"mssql-{Guid.NewGuid():N}";

    [GeneratedRegex("^[A-Za-z_][A-Za-z0-9_]{0,63}$")]
    private static partial Regex SchemaName();
}
