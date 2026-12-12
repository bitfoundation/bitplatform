using System.Data.Common;

namespace Bit.Bsync;

/// <summary>
/// The orchestration store's tables (schema 1, independent of the document store's <c>PRAGMA user_version</c>) and
/// statements. Compiled into <c>Bit.Bsync.Storage.Sqlite</c> and, as a linked source file, into
/// <c>Bit.Bsync.Storage.Bsqlite</c>. Parameters: <c>$account</c>, <c>$key</c>, <c>$revision</c>, <c>$payload</c>,
/// <c>$expires</c>; pages <c>$prefix</c>, <c>$end</c>, <c>$after</c>, <c>$limit</c>.
/// </summary>
internal static class BsyncSqliteOrchestrationStatements
{
    /// <summary>The feature versions a store of this version reads and writes.</summary>
    public const int MinimumVersion = 1;

    public const int MaximumVersion = 3;

    public const string SchemaExists = "SELECT count(*) FROM sqlite_master WHERE type='table' AND name='bs_orchestration_schema'";

    public const string ReadVersion = "SELECT version FROM bs_orchestration_schema WHERE id=1";

    public const string Create = """
        CREATE TABLE bs_orchestration_schema(id INTEGER PRIMARY KEY CHECK(id=1), version INTEGER NOT NULL);
        INSERT INTO bs_orchestration_schema VALUES(1,1);
        CREATE TABLE bs_orchestration_records(
            account TEXT NOT NULL, key TEXT NOT NULL COLLATE BINARY, revision TEXT NOT NULL,
            payload TEXT NOT NULL, expires_at INTEGER NULL, PRIMARY KEY(account,key));
        """;

    public static string SetVersion(int version) => version == 3
        ? "UPDATE bs_orchestration_schema SET version=3 WHERE id=1"
        : "UPDATE bs_orchestration_schema SET version=2 WHERE id=1";

    public const string Read = "SELECT key,revision,payload,expires_at FROM bs_orchestration_records WHERE account=$account AND key=$key";

    // ASCII key restriction makes this range identical to ordinal prefix matching in every provider.
    public const string ReadPage = """
        SELECT key,revision,payload,expires_at FROM bs_orchestration_records
        WHERE account=$account AND key >= $prefix AND key < $end AND key > $after
        ORDER BY key COLLATE BINARY LIMIT $limit
        """;

    public const string Delete = "DELETE FROM bs_orchestration_records WHERE account=$account AND key=$key";

    public const string Upsert = """
        INSERT INTO bs_orchestration_records(account,key,revision,payload,expires_at) VALUES($account,$key,$revision,$payload,$expires)
        ON CONFLICT(account,key) DO UPDATE SET revision=excluded.revision,payload=excluded.payload,expires_at=excluded.expires_at
        """;

    public const string DeleteAll = "DELETE FROM bs_orchestration_records WHERE account=$account";

    /// <summary>The record of a row of <see cref="Read"/> or <see cref="ReadPage"/>.</summary>
    public static BsyncOrchestrationRecord Record(DbDataReader reader) =>
        new(reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.IsDBNull(3) ? null : reader.GetInt64(3));
}
