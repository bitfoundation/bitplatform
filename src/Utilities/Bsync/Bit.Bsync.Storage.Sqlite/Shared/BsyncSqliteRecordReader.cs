using System.Data.Common;
using System.Text.Json;

namespace Bit.Bsync;

/// <summary>
/// Reads a record from a row of <see cref="BsyncSqliteStatements.Columns"/>. Compiled into <c>Bit.Bsync.Storage.Sqlite</c>
/// and, as a linked source file, into <c>Bit.Bsync.Storage.Bsqlite</c>.
/// </summary>
internal static class BsyncSqliteRecordReader
{
    /// <summary>The record of the reader's current row; <paramref name="deserialize"/> turns a stored document into one.</summary>
    public static BsyncRecord<TDocument> Read<TDocument>(DbDataReader reader, Func<string, TDocument> deserialize)
        where TDocument : class, IBsyncEntity
    {
        long? NullableInt64(int ordinal) => reader.IsDBNull(ordinal) ? null : reader.GetInt64(ordinal);
        string? NullableString(int ordinal) => reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);

        // Equal texts (a pending payload is usually the current document) share one deserialized copy: documents in
        // records are never mutated in place (D9).
        var copies = new Dictionary<string, TDocument>(2, StringComparer.Ordinal);
        TDocument Deserialize(string text) => copies.TryGetValue(text, out var copy) ? copy : copies[text] = deserialize(text);

        var pendingId = NullableString(6);
        var rejectionCode = NullableString(11);
        var current = reader.GetString(1);
        string? SameAsCurrent(string? text) => text is { Length: 0 } ? current : text;
        var observed = SameAsCurrent(NullableString(13));
        var baseDocument = reader.GetInt64(25) != 0 ? current : NullableString(2);
        return new BsyncRecord<TDocument>(Deserialize(current), baseDocument is null ? null : Deserialize(baseDocument), reader.GetInt64(4) != 0)
        {
            BaseVersion = NullableInt64(3),
            LocalRevision = reader.GetInt64(5),
            Pending = pendingId is null
                ? null
                : new BsyncPendingOperation<TDocument>(pendingId, reader.GetInt64(7), NullableInt64(8), Deserialize(SameAsCurrent(reader.GetString(9))!))
                {
                    Group = NullableString(23),
                    GroupSize = reader.IsDBNull(24) ? 0 : reader.GetInt32(24),
                },
            Rejection = rejectionCode is null
                ? null
                : new BsyncRejection(reader.GetInt64(10), rejectionCode, NullableString(12))
                {
                    Arguments = NullableString(26) is { } arguments ? JsonSerializer.Deserialize(arguments, BsyncSqliteJson.Default.DictionaryStringString) : null,
                },
            Observed = observed is null ? null : Deserialize(observed),
            ObservedVersion = NullableInt64(14),
            Generation = reader.GetInt64(15),
            MissingAfterReset = reader.GetInt64(16) != 0,
            Conflict = reader.IsDBNull(19)
                ? null
                : new BsyncConflict<TDocument>(
                    Deserialize(reader.GetString(17)),
                    reader.GetInt64(18),
                    Deserialize(reader.GetString(19)),
                    NullableString(20) is { } conflictBase ? Deserialize(conflictBase) : null)
                {
                    Earlier = BsyncSqliteEarlierJson.Read(NullableString(27), deserialize),
                },
            Group = NullableString(21) is { } groupId
                ? new BsyncGroup(groupId, JsonSerializer.Deserialize(reader.GetString(22), BsyncSqliteJson.Default.StringArray)!)
                : null,
            SentGeneration = NullableInt64(28),
            ConfirmedRevision = NullableInt64(29),
        };
    }
}
