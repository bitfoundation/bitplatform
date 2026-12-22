using System.Globalization;
using Microsoft.Data.Sqlite;

namespace Bit.Bsync;

/// <summary>
/// Detects a damaged replica database and rebuilds it without losing unsynchronized work that can still be read
/// (docs/guide.md#disaster-recovery-and-stuck-replicas).
/// </summary>
/// <remarks>
/// Close every engine and store that uses the file before calling <see cref="RebuildAsync(string, CancellationToken)"/>. The damaged file is
/// never deleted: it is renamed so it can be inspected or sent for support.
/// </remarks>
public static class BsyncSqliteStoreRecovery
{
    /// <summary>
    /// Runs SQLite's <c>quick_check</c> on the database. Returns the problems found; an empty list means the file
    /// is structurally sound. A file that cannot be opened as a database is reported, not thrown.
    /// </summary>
    public static Task<IReadOnlyList<string>> CheckAsync(string dataSource, CancellationToken cancellationToken = default) =>
        CheckCoreAsync(dataSource, null, cancellationToken);

    /// <inheritdoc cref="RebuildCoreAsync"/>
    public static Task<BsyncSqliteRebuildReport> RebuildAsync(string dataSource, CancellationToken cancellationToken = default) =>
        RebuildCoreAsync(dataSource, null, cancellationToken);

    /// <summary>Runs <c>quick_check</c> on a database encrypted with <paramref name="encryptionKey"/>.</summary>
    public static Task<IReadOnlyList<string>> CheckAsync(string dataSource, byte[] encryptionKey, CancellationToken cancellationToken = default) =>
        CheckCoreAsync(dataSource, encryptionKey ?? throw new ArgumentNullException(nameof(encryptionKey)), cancellationToken);

    /// <summary>Rebuilds a database encrypted with <paramref name="encryptionKey"/>; the new database uses the same key.</summary>
    public static Task<BsyncSqliteRebuildReport> RebuildAsync(string dataSource, byte[] encryptionKey, CancellationToken cancellationToken = default) =>
        RebuildCoreAsync(dataSource, encryptionKey ?? throw new ArgumentNullException(nameof(encryptionKey)), cancellationToken);

    private static async Task<IReadOnlyList<string>> CheckCoreAsync(string dataSource, byte[]? key, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(dataSource);
        if (!File.Exists(dataSource))
        {
            return [$"The database file '{dataSource}' does not exist."];
        }

        try
        {
            await using var connection = await ReadOnlyAsync(dataSource, key, cancellationToken).ConfigureAwait(false);
            await using var command = connection.CreateCommand();
            command.CommandText = "PRAGMA quick_check";
            var problems = new List<string>();
            await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                var line = reader.GetString(0);
                if (line != "ok")
                {
                    problems.Add(line);
                }
            }

            return problems;
        }
        catch (SqliteException error)
        {
            return [error.Message];
        }
    }

    /// <summary>
    /// Moves the database (with its WAL and shared-memory files) aside, creates a new empty database in its place,
    /// and copies into it every record with unsynchronized local changes or a kept conflict that can still be read,
    /// with its pending operation unchanged (same operation id, so a resend is replayed, never applied twice).
    /// </summary>
    /// <remarks>
    /// The new database has a new replica id and incarnation; derive the clock node from it as usual. Each collection
    /// restarts from the beginning of the server feed in a new generation, so records the server no longer has are
    /// hidden after the first complete sync (protocol §6.1). Clean records are not copied; the server has them.
    /// </remarks>
    /// <exception cref="IOException">The file is still in use.</exception>
    private static async Task<BsyncSqliteRebuildReport> RebuildCoreAsync(string dataSource, byte[]? key, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(dataSource);
        BsyncSqliteStorePool.Release(dataSource);
        var damaged = $"{dataSource}.damaged-{DateTime.UtcNow.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture)}-{BsyncSqliteSchema.NewId()[..8]}";
        File.Move(dataSource, damaged);
        foreach (var suffix in new[] { "-wal", "-shm" })
        {
            if (File.Exists(dataSource + suffix))
            {
                File.Move(dataSource + suffix, damaged + suffix);
            }
        }

        var salvage = await SalvageAsync(damaged, key, cancellationToken).ConfigureAwait(false);

        await using var connection = await BsyncSqliteStorePool.OpenAsync(dataSource, key, cancellationToken).ConfigureAwait(false);
        await BsyncSqliteSchema.EnsureAsync(connection, walJournal: true, sharedDatabase: false, static message => new BsyncSqliteStoreSchemaException(message), cancellationToken).ConfigureAwait(false);
        await using var transaction = connection.BeginTransaction(deferred: false);
        foreach (var row in salvage.Rows)
        {
            await using var insert = connection.CreateCommand();
            insert.Transaction = transaction;
            insert.CommandText = $"INSERT INTO bs_records ({string.Join(", ", salvage.Columns)}) VALUES ({string.Join(", ", salvage.Columns.Select((_, i) => $"$p{i}"))})";
            for (var i = 0; i < row.Length; i++)
            {
                insert.Parameters.AddWithValue($"$p{i}", row[i]);
            }

            await insert.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }

        // Every collection that had records resnapshots in a generation newer than any salvaged record and than the
        // damaged file's own generation (when its metadata is readable).
        var generationIndex = Array.IndexOf(salvage.Columns, "generation");
        foreach (var collection in salvage.Rows.Select(r => (string)r[0]).Concat(salvage.HighWater.Keys).Distinct(StringComparer.Ordinal))
        {
            long? previous = salvage.Generations is { } generations ? generations.GetValueOrDefault(collection) : null;
            var generation = Math.Max(
                salvage.Rows.Where(r => (string)r[0] == collection).Select(r => Convert.ToInt64(r[generationIndex], CultureInfo.InvariantCulture)).DefaultIfEmpty(0).Max(),
                previous ?? 0) + 1;
            await BsyncSqliteSchema.SetMetaAsync(connection, transaction, collection, "generation", generation.ToString(CultureInfo.InvariantCulture), cancellationToken).ConfigureAwait(false);
            await BsyncSqliteSchema.SetMetaAsync(connection, transaction, collection, "resnapshot", "1", cancellationToken).ConfigureAwait(false);
            await BsyncSqliteSchema.SetMetaAsync(connection, transaction, collection, "purge_missing", "0", cancellationToken).ConfigureAwait(false);

            // A change sent in the damaged file's current generation counts as sent in the new one. A change sent before
            // a reset the damaged file already went through keeps its older generation, which stays below the new one, so
            // it is still known to be sent before the server's history moved on. When the old generation cannot be read,
            // every sent change counts as sent in the new generation (as for work imported into a new store).
            await using (var sent = connection.CreateCommand())
            {
                sent.Transaction = transaction;
                sent.CommandText = "UPDATE bs_records SET sent_generation = $g WHERE collection = $c AND " + (previous is null ? "sent_generation IS NOT NULL" : "sent_generation >= $old");
                sent.Parameters.AddWithValue("$g", generation);
                sent.Parameters.AddWithValue("$c", collection);
                if (previous is { } old)
                {
                    sent.Parameters.AddWithValue("$old", old);
                }

                await sent.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            }

            var highWater = salvage.Rows.Where(r => (string)r[0] == collection).Select(r => (string)r[4])
                .Concat(salvage.HighWater.TryGetValue(collection, out var stored) ? [stored] : [])
                .DefaultIfEmpty(null)
                .Max(StringComparer.Ordinal);
            if (highWater is not null)
            {
                // Canonical HLC strings order like the timestamps they encode, so the new clock never moves back.
                await BsyncSqliteSchema.SetMetaAsync(connection, transaction, collection, "clock_high_water", highWater, cancellationToken).ConfigureAwait(false);
            }
        }

        transaction.Commit();
        return new BsyncSqliteRebuildReport(damaged, salvage.Rows.Count, salvage.Error, salvage.Discarded);
    }

    // Generations: each collection's generation in the damaged file, or null when its metadata could not be read.
    private sealed record Salvage(string[] Columns, List<object[]> Rows, Dictionary<string, string> HighWater, Dictionary<string, long>? Generations, string? Error, int Discarded);

    private static readonly HashSet<string> JsonColumns = new(StringComparer.Ordinal)
    {
        "current", "base", "pending_payload", "observed", "conflict_server", "conflict_local", "conflict_base", "conflict_earlier",
    };

    /// <summary>A readable row can still hold damaged bytes; copy it only if it is self-consistent.</summary>
    private static bool IsIntact(string[] columns, object[] row)
    {
        try
        {
            string? id = null;
            byte[]? idKey = null;
            for (var i = 0; i < columns.Length; i++)
            {
                switch (columns[i], row[i])
                {
                    case ("id", string text):
                        id = text;
                        break;
                    case ("id_key", byte[] key):
                        idKey = key;
                        break;
                    case ("updated_at", string stamp):
                        _ = BsyncHlcTimestamp.Parse(stamp);
                        break;
                    case ("updated_at", _):
                        return false;
                    case (var name, string json) when JsonColumns.Contains(name):
                        using (System.Text.Json.JsonDocument.Parse(json))
                        {
                        }

                        break;
                }
            }

            return id is not null && idKey is not null && BsyncIds.IsValid(id) && System.Text.Encoding.BigEndianUnicode.GetBytes(id).AsSpan().SequenceEqual(idKey);
        }
        catch (Exception error) when (error is FormatException or System.Text.Json.JsonException or ArgumentException)
        {
            return false;
        }
    }

    private static async Task<Salvage> SalvageAsync(string damaged, byte[]? key, CancellationToken cancellationToken)
    {
        var columns = BsyncSqliteSchema.Version1Columns.Split(", ");
        var rows = new List<object[]>();
        var highWater = new Dictionary<string, string>(StringComparer.Ordinal);
        Dictionary<string, long>? generations = null;
        try
        {
            await using var connection = await ReadOnlyAsync(damaged, key, cancellationToken).ConfigureAwait(false);
            var version = await SalvageVersionAsync(connection, cancellationToken).ConfigureAwait(false);
            if (version is < 1 or > BsyncSqliteSchema.CurrentVersion)
            {
                return new Salvage(columns, rows, highWater, null, $"Unsupported schema version {version}; nothing was copied.", 0);
            }

            if (version >= 2)
            {
                columns = [.. columns, .. BsyncSqliteSchema.Version2Columns.Split(", ")];
            }

            if (version >= 3)
            {
                columns = [.. columns, .. BsyncSqliteSchema.Version3Columns.Split(", ")];
            }

            if (version >= 4)
            {
                columns = [.. columns, .. BsyncSqliteSchema.Version4Columns.Split(", ")];
            }

            if (version >= 5)
            {
                columns = [.. columns, .. BsyncSqliteSchema.Version5Columns.Split(", ")];
            }

            if (version >= 6)
            {
                columns = [.. columns, .. BsyncSqliteSchema.Version6Columns.Split(", ")];
            }

            if (version >= 7)
            {
                columns = [.. columns, .. BsyncSqliteSchema.Version7Columns.Split(", ")];
            }

            // Scan the table itself (an index may be the damaged part), in rowid order and in small ranges, so a damaged
            // page loses only the rows on it: after a read error, probe further ahead with growing steps.
            var filter = version >= 2 ? "(is_dirty = 1 OR conflict_local IS NOT NULL)" : "is_dirty = 1";
            var after = long.MinValue;
            var discarded = 0;
            var step = 1L;
            string? error = null;
            for (var failures = 0; failures < 64;)
            {
                try
                {
                    await using var command = connection.CreateCommand();
                    command.CommandText = $"SELECT rowid, {string.Join(", ", columns)} FROM bs_records NOT INDEXED WHERE rowid > $after AND {filter} ORDER BY rowid LIMIT 100";
                    command.Parameters.AddWithValue("$after", after);
                    var read = 0;
                    await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
                    while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
                    {
                        after = reader.GetInt64(0);
                        var row = new object[columns.Length];
                        for (var i = 0; i < columns.Length; i++)
                        {
                            row[i] = reader.GetValue(i + 1);
                        }

                        if (IsIntact(columns, row))
                        {
                            rows.Add(row);
                        }
                        else
                        {
                            discarded++;
                        }

                        read++;
                    }

                    if (read == 0)
                    {
                        break;
                    }

                    (failures, step) = (0, 1);
                }
                catch (SqliteException damage) when ((damage.SqliteErrorCode & 0xFF) is 11 or 26) // SQLITE_CORRUPT*, SQLITE_NOTADB
                {
                    error ??= damage.Message;
                    after = after == long.MinValue ? 0 : after + step;
                    step = Math.Min(step * 2, 1L << 20);
                    failures++;
                }
            }

            try
            {
                await using var command = connection.CreateCommand();
                command.CommandText = "SELECT collection, key, value FROM bs_meta WHERE key IN ('clock_high_water', 'generation')";
                var read = new Dictionary<string, long>(StringComparer.Ordinal);
                await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
                while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
                {
                    if (reader.GetString(1) == "generation")
                    {
                        read[reader.GetString(0)] = long.Parse(reader.GetString(2), NumberStyles.None, CultureInfo.InvariantCulture);
                    }
                    else
                    {
                        highWater[reader.GetString(0)] = reader.GetString(2);
                    }
                }

                generations = read;
            }
            catch (Exception damage) when (damage is SqliteException or FormatException or OverflowException or InvalidCastException)
            {
                // The salvaged rows' own timestamps still keep the new clock ahead of every copied edit; without the old
                // generations, every sent change counts as sent in the new generation.
                error ??= damage.Message;
            }

            return new Salvage(columns, rows, highWater, generations, error ?? (discarded > 0 ? $"{discarded} damaged record(s) were skipped." : null), discarded);
        }
        catch (SqliteException error)
        {
            // Keep what was read before the damage.
            return new Salvage(columns, rows, highWater, generations, error.Message, 0);
        }
    }

    /// <summary>
    /// The schema version of the damaged file: the metadata row, which every Bsync store keeps (a file moved between the
    /// Bsqlite and SQLite stores can carry a <c>PRAGMA user_version</c> the Bsqlite store left to the application). When
    /// the metadata cannot be read, the SQLite store's mirror in <c>user_version</c> (the file header) is used, so damaged
    /// metadata does not stop the record scan.
    /// </summary>
    private static async Task<int> SalvageVersionAsync(SqliteConnection connection, CancellationToken cancellationToken)
    {
        try
        {
            return await BsyncSqliteSchema.ReadVersionAsync(connection, null, cancellationToken).ConfigureAwait(false);
        }
        catch (SqliteException)
        {
            await using var command = connection.CreateCommand();
            command.CommandText = "PRAGMA user_version";
            return Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false), CultureInfo.InvariantCulture);
        }
    }

    private static Task<SqliteConnection> ReadOnlyAsync(string dataSource, byte[]? key, CancellationToken cancellationToken) =>
        BsyncSqliteStorePool.OpenAsync(dataSource, key, cancellationToken, SqliteOpenMode.ReadOnly, pooling: false);
}
