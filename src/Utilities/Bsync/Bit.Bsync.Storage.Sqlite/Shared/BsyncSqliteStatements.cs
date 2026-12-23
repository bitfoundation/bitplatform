using System.Data.Common;
using System.Text;

namespace Bit.Bsync;

/// <summary>
/// The statements of the SQLite store over the schema of <see cref="BsyncSqliteSchema"/>. Compiled into
/// <c>Bit.Bsync.Storage.Sqlite</c> and, as a linked source file, into <c>Bit.Bsync.Storage.Bsqlite</c>, so both stores read
/// and write the same rows the same way. Parameters are named with <c>$</c>, which Microsoft.Data.Sqlite and Bit.Bsqlite
/// both bind; <c>$c</c> is always the collection scope.
/// </summary>
internal static class BsyncSqliteStatements
{
    // A pending payload or observed document equal to the current one (the common case) is compared by SQLite and read
    // as '' instead of a second copy of the text (P13); a stored document is never empty JSON.
    /// <summary>The record columns, in the ordinals <see cref="BsyncSqliteRecordReader"/> reads.</summary>
    public const string Columns =
        "id, current, base, base_version, is_dirty, local_revision, pending_id, pending_revision, pending_base_version, " +
        "CASE WHEN pending_payload = current THEN '' ELSE pending_payload END, rejection_revision, rejection_code, rejection_message, " +
        "CASE WHEN observed = current THEN '' ELSE observed END, observed_version, generation, missing, " +
        "conflict_server, conflict_server_version, conflict_local, conflict_base, group_id, group_members, pending_group, pending_group_size, base_same, " +
        "rejection_arguments, conflict_earlier, sent_generation, confirmed_revision";

    /// <summary>The number of <see cref="Columns"/>: a query that selects more columns after them reads them from this ordinal on.</summary>
    public const int ColumnCount = 30;

    /// <summary>One record by id (<c>$c</c>, <c>$id</c>: parameters 1 and 2).</summary>
    public const string SelectRecord = "SELECT " + Columns + " FROM bs_records WHERE collection = $c AND id = $id";

    /// <summary>
    /// Writes one record. <c>$payloadSame</c>/<c>$observedSame</c> = 1 store the current document's text in those columns
    /// without sending it twice; <c>$baseSame</c> = 1 stores a base equal to the current document once (schema 4).
    /// </summary>
    public const string WriteRecord = """
        INSERT OR REPLACE INTO bs_records (
            collection, id, id_key, current, updated_at, deleted, base, base_version, is_dirty, local_revision,
            pending_id, pending_revision, pending_base_version, pending_payload,
            rejection_revision, rejection_code, rejection_message, observed, observed_version, generation, missing,
            conflict_server, conflict_server_version, conflict_local, conflict_base,
            group_id, group_members, pending_group, pending_group_size, base_same, rejection_arguments, conflict_earlier,
            sent_generation, confirmed_revision)
        VALUES ($c, $id, $key, $current, $updated, $deleted, $base, $baseVersion, $dirty, $revision,
            $pendingId, $pendingRevision, $pendingBase, CASE WHEN $payloadSame = 1 THEN $current ELSE $pendingPayload END,
            $rejectionRevision, $rejectionCode, $rejectionMessage, CASE WHEN $observedSame = 1 THEN $current ELSE $observed END,
            $observedVersion, $generation, $missing,
            $conflictServer, $conflictServerVersion, $conflictLocal, $conflictBase,
            $groupId, $groupMembers, $pendingGroup, $pendingGroupSize, $baseSame, $rejectionArguments, $conflictEarlier,
            $sentGeneration, $confirmedRevision)
        """;

    public const string CountDirty = "SELECT COUNT(*) FROM bs_records WHERE collection = $c AND is_dirty = 1";

    public const string PurgeTombstones = """
        DELETE FROM bs_records
        WHERE collection = $c AND deleted = 1 AND is_dirty = 0 AND conflict_local IS NULL AND base_version <= $v AND generation = $g
        """;

    public const string CountIssues = """
        SELECT
            COALESCE(SUM(CASE WHEN conflict_local IS NOT NULL THEN 1 ELSE 0 END), 0),
            COALESCE(SUM(CASE WHEN is_dirty = 1 AND rejection_code IS NOT NULL THEN 1 ELSE 0 END), 0),
            COALESCE(SUM(CASE WHEN is_dirty = 1 AND rejection_code = 'group-failed' THEN 1 ELSE 0 END), 0)
        FROM bs_records WHERE collection = $c AND (conflict_local IS NOT NULL OR (is_dirty = 1 AND rejection_code IS NOT NULL))
        """;

    // The partial index bs_records_stale (collection, id_key) serves the continuation and the order.
    public const string Stale =
        "SELECT " + Columns + " FROM bs_records WHERE collection = $c AND is_dirty = 0 AND missing = 0 AND generation < $g " +
        "AND ($after IS NULL OR id_key > $after) ORDER BY id_key LIMIT $n";

    public const string CountLive = "SELECT COUNT(*) FROM bs_records WHERE collection = $c AND missing = 0 AND deleted = 0";

    public const string Conflicts = "SELECT " + Columns + " FROM bs_records WHERE collection = $c AND conflict_local IS NOT NULL ORDER BY id_key LIMIT $n";

    // Rejected records are dirty, so the partial dirty index bounds the scan.
    public const string Rejected = "SELECT " + Columns + " FROM bs_records WHERE collection = $c AND is_dirty = 1 AND rejection_code IS NOT NULL ORDER BY id_key LIMIT $n";

    public const string PurgeRecord = "DELETE FROM bs_records WHERE collection = $c AND id = $id AND is_dirty = 0 AND conflict_local IS NULL AND generation < $g";

    /// <summary>A record's index rows (<c>$key</c>: its ordinal id key).</summary>
    public const string DeleteRecordIndexRows = "DELETE FROM bs_index WHERE collection = $c AND id_key = $key";

    public const string Query =
        "SELECT current FROM bs_records WHERE collection = $c AND missing = 0 AND ($all = 1 OR deleted = 0) ORDER BY id_key";

    // The partial index bs_records_visible (collection, id_key) WHERE missing = 0 serves the range and the order.
    public const string QueryPage =
        "SELECT current FROM bs_records WHERE collection = $c AND missing = 0 AND ($all = 1 OR deleted = 0) AND ($after IS NULL OR id_key > $after) ORDER BY id_key LIMIT $n";

    public const string GetMeta = "SELECT value FROM bs_meta WHERE collection = $c AND key = $k";

    public const string SetMeta = "INSERT INTO bs_meta (collection, key, value) VALUES ($c, $k, $v) ON CONFLICT (collection, key) DO UPDATE SET value = excluded.value";

    public const string DeleteMeta = "DELETE FROM bs_meta WHERE collection = $c AND key = $k";

    public const string ClearIndexRows = "DELETE FROM bs_index WHERE collection = $c";

    /// <summary>The live, visible records an index rebuild reads (id key, document).</summary>
    public const string IndexSource = "SELECT id_key, current FROM bs_records WHERE collection = $c AND missing = 0 AND deleted = 0";

    public const string InsertIndexRow = "INSERT OR REPLACE INTO bs_index (collection, name, key, id_key) VALUES ($c, $name, $key, $id)";

    /// <summary>
    /// The live, visible records an index rebuild reads, a page at a time in id order (after <c>$after</c>, at most
    /// <c>$n</c>), for a store whose provider materializes results.
    /// </summary>
    public const string IndexSourcePage =
        "SELECT id_key, current FROM bs_records WHERE collection = $c AND missing = 0 AND deleted = 0 AND ($after IS NULL OR id_key > $after) ORDER BY id_key LIMIT $n";

    /// <summary>Every metadata row of a collection scope (key, value): the cursor in one read.</summary>
    public const string ScopeMeta = "SELECT key, value FROM bs_meta WHERE collection = $c";

    /// <summary>Every record of a collection scope (deleting a replica that shares its database).</summary>
    public const string DeleteScopeRecords = "DELETE FROM bs_records WHERE collection = $c";

    /// <summary>Every metadata row of a collection scope.</summary>
    public const string DeleteScopeMeta = "DELETE FROM bs_meta WHERE collection = $c";

    /// <summary>The records with the ids <c>$i0</c> to <c>$i{count - 1}</c>, in one statement.</summary>
    public static string SelectRecords(int count) =>
        "SELECT " + Columns + " FROM bs_records WHERE collection = $c AND id IN (" +
        string.Join(", ", Enumerable.Range(0, count).Select(static i => "$i" + i.ToString(System.Globalization.CultureInfo.InvariantCulture))) + ")";

    /// <summary>
    /// A page of pushable records in push order, with <c>updated_at</c> and <c>id_key</c> appended (ordinals
    /// <see cref="ColumnCount"/> and <see cref="ColumnCount"/> + 1) for the keyset continuation <c>$u</c>/<c>$k</c>.
    /// </summary>
    public static string PendingPage(bool continued) =>
        "SELECT " + Columns + ", updated_at, id_key FROM bs_records " +
        "WHERE collection = $c AND is_dirty = 1 AND rejection_code IS NULL " +
        (continued ? "AND (updated_at > $u OR (updated_at = $u AND id_key > $k)) " : string.Empty) +
        "ORDER BY updated_at, id_key LIMIT $n";

    /// <summary>
    /// Makes <paramref name="command"/> read the range of <paramref name="query"/> over bs_index joined to the live,
    /// visible records (rows of purged or hidden records never surface), after <paramref name="after"/> in the query's
    /// direction. CROSS JOIN makes SQLite walk the index range first (in order, stopping at the limit) instead of scanning
    /// the records. The caller appends the order and the limit.
    /// </summary>
    public static void IndexRange<TDocument>(DbCommand command, string scope, BsyncIndexQuery<TDocument> query, string select, BsyncIndexCursor? after, bool join)
        where TDocument : class, IBsyncEntity
    {
        var sql = new StringBuilder(join
            ? $"""
                SELECT {select} FROM bs_index i
                CROSS JOIN bs_records r ON r.collection = i.collection AND r.id_key = i.id_key AND r.missing = 0 AND r.deleted = 0
                WHERE i.collection = $c AND i.name = $name
                """
            : $"SELECT {select} FROM bs_index i WHERE i.collection = $c AND i.name = $name");
        Bind(command, "$c", scope);
        Bind(command, "$name", query.Index.Name);
        if (query.Lower is { } lower)
        {
            sql.Append(query.LowerExclusive ? " AND i.key > $lower" : " AND i.key >= $lower");
            Bind(command, "$lower", OrdinalKey(lower));
        }

        if (query.Upper is { } upper)
        {
            sql.Append(query.UpperExclusive ? " AND i.key < $upper" : " AND i.key <= $upper");
            Bind(command, "$upper", OrdinalKey(upper));
        }

        if (after is { } position)
        {
            sql.Append(query.IsDescending ? " AND (i.key, i.id_key) < ($afterKey, $afterId)" : " AND (i.key, i.id_key) > ($afterKey, $afterId)");
            Bind(command, "$afterKey", OrdinalKey(position.Key));
            Bind(command, "$afterId", OrdinalKey(position.Id));
        }

        command.CommandText = sql.ToString();
    }

    /// <summary>The order and limit (<c>$limit</c>) of an index range read.</summary>
    public static string IndexOrder(bool descending) =>
        $" ORDER BY i.key {(descending ? "DESC" : "ASC")}, i.id_key {(descending ? "DESC" : "ASC")} LIMIT $limit";

    /// <summary>UTF-16 big-endian bytes: memcmp order equals <see cref="string.CompareOrdinal(string, string)"/>.</summary>
    public static byte[] OrdinalKey(string id) => Encoding.BigEndianUnicode.GetBytes(id);

    /// <summary>Adds a parameter; <see langword="null"/> binds SQL NULL.</summary>
    public static DbParameter Bind(DbCommand command, string name, object? value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value ?? DBNull.Value;
        command.Parameters.Add(parameter);
        return parameter;
    }
}
