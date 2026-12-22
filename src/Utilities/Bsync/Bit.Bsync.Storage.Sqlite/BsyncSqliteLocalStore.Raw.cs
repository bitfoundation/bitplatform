using System.Text.Json;
using Microsoft.Data.Sqlite;
using SQLitePCL;

namespace Bit.Bsync;

/// <summary>
/// The read and write of <see cref="BsyncSqliteLocalStore{TDocument}.UpdateAsync"/> through raw SQLite statements on the
/// transaction's connection (P13): documents are deserialized from the UTF-8 bytes SQLite holds and bound as UTF-8, so
/// the hot push path never turns a document into a UTF-16 string. Same statements, columns, types and values as the
/// ADO.NET writer of the Bsqlite store (<see cref="BsyncSqliteStatements.WriteRecord"/>).
/// </summary>
public sealed partial class BsyncSqliteLocalStore<TDocument>
{
    private static sqlite3 Handle(SqliteConnection connection) =>
        connection.Handle ?? throw new InvalidOperationException("The SQLite connection is not open.");

    private static sqlite3_stmt Prepare(sqlite3 db, string sql)
    {
        var rc = raw.sqlite3_prepare_v2(db, sql, out var statement);
        if (rc != raw.SQLITE_OK)
        {
            statement?.Dispose();
            SqliteException.ThrowExceptionForRC(rc, db);
        }

        return statement ?? throw new InvalidOperationException("SQLite returned no statement.");
    }

    private static void Check(sqlite3 db, int rc)
    {
        if (rc != raw.SQLITE_OK)
        {
            SqliteException.ThrowExceptionForRC(rc, db);
        }
    }

    private TDocument Deserialize(ReadOnlySpan<byte> json) =>
        JsonSerializer.Deserialize(json, _typeInfo) ?? throw new InvalidDataException("A stored document deserialized to null.");

    /// <summary>Reads one record in the update transaction; null when absent.</summary>
    private BsyncRecord<TDocument>? ReadRecordRaw(SqliteConnection connection, UpdateCommands commands, string id)
    {
        var db = Handle(connection);
        // $c and $id are parameters 1 and 2.
        var statement = commands.RawRead ??= Prepare(db, BsyncSqliteStatements.SelectRecord);
        try
        {
            Check(db, raw.sqlite3_bind_text(statement, 1, _collection));
            Check(db, raw.sqlite3_bind_text(statement, 2, id));
            var rc = raw.sqlite3_step(statement);
            if (rc == raw.SQLITE_DONE)
            {
                return null;
            }

            if (rc != raw.SQLITE_ROW)
            {
                SqliteException.ThrowExceptionForRC(rc, db);
            }

            return ReadRawRow(statement, commands.Texts);
        }
        finally
        {
            raw.sqlite3_reset(statement);
            raw.sqlite3_clear_bindings(statement);
        }
    }

    /// <summary>The record of the current row (same ordinals as <see cref="BsyncSqliteStatements.Columns"/>).</summary>
    private BsyncRecord<TDocument> ReadRawRow(sqlite3_stmt statement, Dictionary<TDocument, byte[]>? texts)
    {
        bool IsNull(int ordinal) => raw.sqlite3_column_type(statement, ordinal) == raw.SQLITE_NULL;
        string? Text(int ordinal) => IsNull(ordinal) ? null : raw.sqlite3_column_text(statement, ordinal).utf8_to_string();
        long Int(int ordinal) => raw.sqlite3_column_int64(statement, ordinal);
        long? NullableInt(int ordinal) => IsNull(ordinal) ? null : Int(ordinal);

        // Equal texts share one deserialized copy (D9); '' in the payload or observed column means "the current one".
        var read = new List<(int Ordinal, TDocument Document)>(2);
        TDocument Document(int ordinal)
        {
            var json = raw.sqlite3_column_blob(statement, ordinal);
            if (json.Length == 0 && ordinal != 1)
            {
                return Document(1);
            }

            foreach (var (other, document) in read)
            {
                if (raw.sqlite3_column_blob(statement, other).SequenceEqual(json))
                {
                    return document;
                }
            }

            var copy = Deserialize(json);
            read.Add((ordinal, copy));
            texts?.TryAdd(copy, json.ToArray());
            return copy;
        }

        TDocument? NullableDocument(int ordinal) => IsNull(ordinal) ? null : Document(ordinal);

        var pendingId = Text(6);
        var rejectionCode = Text(11);
        var current = Document(1);
        var baseDocument = Int(25) != 0 ? current : NullableDocument(2);
        return new BsyncRecord<TDocument>(current, baseDocument, Int(4) != 0)
        {
            BaseVersion = NullableInt(3),
            LocalRevision = Int(5),
            Pending = pendingId is null
                ? null
                : new BsyncPendingOperation<TDocument>(pendingId, Int(7), NullableInt(8), Document(9))
                {
                    Group = Text(23),
                    GroupSize = IsNull(24) ? 0 : checked((int)Int(24)),
                },
            Rejection = rejectionCode is null
                ? null
                : new BsyncRejection(Int(10), rejectionCode, Text(12))
                {
                    Arguments = Text(26) is { } arguments ? JsonSerializer.Deserialize(arguments, BsyncSqliteJson.Default.DictionaryStringString) : null,
                },
            Observed = NullableDocument(13),
            ObservedVersion = NullableInt(14),
            Generation = Int(15),
            MissingAfterReset = Int(16) != 0,
            Conflict = IsNull(19)
                ? null
                : new BsyncConflict<TDocument>(Document(17), Int(18), Document(19), NullableDocument(20))
                {
                    Earlier = IsNull(27) ? [] : BsyncSqliteEarlierJson.Read(raw.sqlite3_column_blob(statement, 27), json => Deserialize(json)),
                },
            Group = Text(21) is { } groupId
                ? new BsyncGroup(groupId, JsonSerializer.Deserialize(Text(22)!, BsyncSqliteJson.Default.StringArray)!)
                : null,
            SentGeneration = NullableInt(28),
            ConfirmedRevision = NullableInt(29),
        };
    }

    /// <summary>
    /// Writes one record in the update transaction. Each distinct document instance is serialized once, or not at all when
    /// a pure transform kept it (its read bytes are reused). With <paramref name="copy"/>, returns the committed state
    /// rebuilt from the written bytes; otherwise the record itself, for its index rows only.
    /// </summary>
    private BsyncRecord<TDocument> WriteRecordRaw(SqliteConnection connection, UpdateCommands commands, BsyncRecord<TDocument> record, bool copy)
    {
        var db = Handle(connection);
        if (commands.RawWrite is null)
        {
            commands.RawWrite = Prepare(db, BsyncSqliteStatements.WriteRecord);
            commands.WriteParameters = new Dictionary<string, int>(StringComparer.Ordinal);
            for (var i = 1; i <= raw.sqlite3_bind_parameter_count(commands.RawWrite); i++)
            {
                commands.WriteParameters[raw.sqlite3_bind_parameter_name(commands.RawWrite, i).utf8_to_string()] = i;
            }
        }

        var statement = commands.RawWrite;
        var parameters = commands.WriteParameters!;
        var texts = commands.Texts ?? new Dictionary<TDocument, byte[]>(4, ReferenceEqualityComparer.Instance);
        byte[] Json(TDocument document) => texts.TryGetValue(document, out var json) ? json : texts[document] = JsonSerializer.SerializeToUtf8Bytes(document, _typeInfo);
        void Bind(string name, int rc) => Check(db, rc);
        void Text(string name, string? value) => Bind(name, value is null ? raw.sqlite3_bind_null(statement, parameters[name]) : raw.sqlite3_bind_text(statement, parameters[name], value));
        void Utf8(string name, byte[]? value) => Bind(name, value is null ? raw.sqlite3_bind_null(statement, parameters[name]) : raw.sqlite3_bind_text(statement, parameters[name], value.AsSpan()));
        void Int(string name, long? value) => Bind(name, value is { } number ? raw.sqlite3_bind_int64(statement, parameters[name], number) : raw.sqlite3_bind_null(statement, parameters[name]));

        try
        {
            Text("$c", _collection);
            Text("$id", record.Current.Id);
            Bind("$key", raw.sqlite3_bind_blob(statement, parameters["$key"], OrdinalKey(record.Current.Id)));
            var current = Json(record.Current);
            var baseJson = record.Base is null ? null : Json(record.Base);
            var baseSame = baseJson is not null && (ReferenceEquals(baseJson, current) || baseJson.AsSpan().SequenceEqual(current));
            Utf8("$current", current);
            Text("$updated", record.Current.UpdatedAt.Encode());
            Int("$deleted", record.Current.Deleted ? 1 : 0);
            Utf8("$base", baseSame ? null : baseJson);
            Int("$baseSame", baseSame ? 1 : 0);
            Int("$baseVersion", record.BaseVersion);
            Int("$dirty", record.IsDirty ? 1 : 0);
            Int("$revision", record.LocalRevision);
            Text("$pendingId", record.Pending?.OperationId);
            Int("$pendingRevision", record.Pending?.Revision);
            Int("$pendingBase", record.Pending?.BaseVersion);
            var payload = record.Pending is null ? null : Json(record.Pending.Payload);
            var payloadSame = payload is not null && (ReferenceEquals(payload, current) || payload.AsSpan().SequenceEqual(current));
            Utf8("$pendingPayload", payloadSame ? null : payload);
            Int("$payloadSame", payloadSame ? 1 : 0);
            Int("$rejectionRevision", record.Rejection?.Revision);
            Text("$rejectionCode", record.Rejection?.ErrorCode);
            Text("$rejectionMessage", record.Rejection?.Message);
            Text("$rejectionArguments", record.Rejection?.Arguments is { Count: > 0 } rejectionArguments
                ? JsonSerializer.Serialize(new Dictionary<string, string>(rejectionArguments, StringComparer.Ordinal), BsyncSqliteJson.Default.DictionaryStringString)
                : null);
            var observed = record.Observed is null ? null : Json(record.Observed);
            var observedSame = observed is not null && (ReferenceEquals(observed, current) || observed.AsSpan().SequenceEqual(current));
            Utf8("$observed", observedSame ? null : observed);
            Int("$observedSame", observedSame ? 1 : 0);
            Int("$observedVersion", record.ObservedVersion);
            Int("$generation", record.Generation);
            Int("$missing", record.MissingAfterReset ? 1 : 0);
            var conflictServer = record.Conflict is { } c ? Json(c.Server) : null;
            var conflictLocal = record.Conflict is { } cl ? Json(cl.Local) : null;
            var conflictBase = record.Conflict?.Base is { } cb ? Json(cb) : null;
            Utf8("$conflictServer", conflictServer);
            Int("$conflictServerVersion", record.Conflict?.ServerVersion);
            Utf8("$conflictLocal", conflictLocal);
            Utf8("$conflictBase", conflictBase);
            Utf8("$conflictEarlier", record.Conflict is { } ce ? BsyncSqliteEarlierJson.Write(ce.Earlier, Json) : null);
            Text("$groupId", record.Group?.Id);
            Text("$groupMembers", record.Group is { } g ? JsonSerializer.Serialize(g.Members.ToArray(), BsyncSqliteJson.Default.StringArray) : null);
            Text("$pendingGroup", record.Pending?.Group);
            Int("$pendingGroupSize", record.Pending is { Group: not null } pg ? pg.GroupSize : null);
            Int("$sentGeneration", record.SentGeneration);
            Int("$confirmedRevision", record.ConfirmedRevision);
            var rc = raw.sqlite3_step(statement);
            if (rc != raw.SQLITE_DONE)
            {
                SqliteException.ThrowExceptionForRC(rc, db);
            }

            if (!copy)
            {
                return record;
            }

            var copies = new List<(byte[] Json, TDocument Document)>(2);
            TDocument Copy(byte[] json)
            {
                foreach (var (other, document) in copies)
                {
                    if (ReferenceEquals(other, json) || other.AsSpan().SequenceEqual(json))
                    {
                        return document;
                    }
                }

                var fresh = Deserialize(json.AsSpan());
                copies.Add((json, fresh));
                return fresh;
            }

            return record with
            {
                Current = Copy(current),
                Base = baseJson is null ? null : Copy(baseJson),
                Pending = record.Pending is { } pending ? pending with { Payload = Copy(payload!) } : null,
                Observed = observed is null ? null : Copy(observed),
                Conflict = record.Conflict is { } conflict
                    ? conflict with { Server = Copy(conflictServer!), Local = Copy(conflictLocal!), Base = conflictBase is null ? null : Copy(conflictBase), Earlier = [.. conflict.Earlier.Select(earlier => Copy(Json(earlier)))] }
                    : null,
                Group = record.Group is { } group ? group with { Members = [.. group.Members] } : null,
            };
        }
        finally
        {
            raw.sqlite3_reset(statement);
            raw.sqlite3_clear_bindings(statement);
        }
    }
}
