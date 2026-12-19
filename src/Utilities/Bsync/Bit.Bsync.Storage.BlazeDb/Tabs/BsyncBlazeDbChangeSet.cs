using System.Text.Json;

namespace Bit.Bsync;

/// <summary>
/// The rows one write of a follower tab touched (multi-tab mode): the writer tab applies them in one transaction only if
/// every row is still as the follower read it, so a follower's write is exactly as atomic and as isolated as the writer's
/// own; otherwise nothing changes and the follower runs the write again on fresh state.
/// </summary>
/// <param name="Changes">The touched rows, in the order they were first touched.</param>
internal sealed record BsyncBlazeDbChangeSet(BsyncBlazeDbChange[] Changes)
{
    public const string Records = "records";
    public const string Index = "index";
    public const string Meta = "meta";

    /// <summary>The collections the change set writes (the empty collection's schema row included).</summary>
    public IEnumerable<string> Collections() =>
        Changes.Select(change => (change.After ?? change.Before) is { } json ? CollectionOf(change.Table, json) : null)
            .OfType<string>()
            .Distinct(StringComparer.Ordinal);

    /// <summary>
    /// Applies the change set to the writer's tables if every row is still as the follower read it; call inside a
    /// transaction. Returns whether it applied (false changes nothing).
    /// </summary>
    public bool TryApply(BsyncBlazeDbTables tables, BsyncBlazeDbUndo undo)
    {
        foreach (var change in Changes)
        {
            if (!string.Equals(Current(tables, change.Table, change.Key), change.Before, StringComparison.Ordinal))
            {
                return false;
            }
        }

        foreach (var change in Changes)
        {
            switch (change.Table)
            {
                case Records when change.After is null:
                    undo.DeleteRecord(tables, change.Key);
                    break;
                case Records:
                    undo.PutRecord(tables, JsonSerializer.Deserialize(change.After, BsyncBlazeDbJson.Default.BsyncBlazeDbRecordRow)!);
                    break;
                case Index when change.After is null:
                    undo.DeleteIndex(tables, change.Key);
                    break;
                case Index:
                    undo.PutIndex(tables, JsonSerializer.Deserialize(change.After, BsyncBlazeDbJson.Default.BsyncBlazeDbIndexRow)!);
                    break;
                case Meta when change.After is null:
                    undo.DeleteMetaRow(tables, change.Key);
                    break;
                case Meta:
                    undo.PutMetaRow(tables, JsonSerializer.Deserialize(change.After, BsyncBlazeDbJson.Default.BsyncBlazeDbMetaRow)!);
                    break;
                default:
                    throw new InvalidDataException($"Unknown table '{change.Table}' in a change set.");
            }
        }

        return true;
    }

    /// <summary>The row of <paramref name="table"/> at <paramref name="key"/> as JSON, or null when there is none.</summary>
    public static string? Current(BsyncBlazeDbTables tables, string table, string key) => table switch
    {
        Records => Json(tables.Records.Get(key)),
        Index => Json(tables.Index.Get(key)),
        Meta => Json(tables.Meta.Get(key)),
        _ => throw new InvalidDataException($"Unknown table '{table}' in a change set."),
    };

    public static string? Json(BsyncBlazeDbRecordRow? row) => row is null ? null : JsonSerializer.Serialize(row, BsyncBlazeDbJson.Default.BsyncBlazeDbRecordRow);

    public static string? Json(BsyncBlazeDbIndexRow? row) => row is null ? null : JsonSerializer.Serialize(row, BsyncBlazeDbJson.Default.BsyncBlazeDbIndexRow);

    public static string? Json(BsyncBlazeDbMetaRow? row) => row is null ? null : JsonSerializer.Serialize(row, BsyncBlazeDbJson.Default.BsyncBlazeDbMetaRow);

    private static string CollectionOf(string table, string json) => table switch
    {
        Records => JsonSerializer.Deserialize(json, BsyncBlazeDbJson.Default.BsyncBlazeDbRecordRow)!.Collection,
        Index => JsonSerializer.Deserialize(json, BsyncBlazeDbJson.Default.BsyncBlazeDbIndexRow)!.Collection,
        _ => JsonSerializer.Deserialize(json, BsyncBlazeDbJson.Default.BsyncBlazeDbMetaRow)!.Collection,
    };
}
