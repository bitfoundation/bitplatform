using System.Text.Json;
using System.Text.Json.Nodes;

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

    /// <summary>
    /// The change sets of writes made one after another as one: each row's state before the first write that touched it
    /// and after the last, in the order rows were first touched; a row the writes left as it was is left out.
    /// </summary>
    public static BsyncBlazeDbChangeSet Merge(IReadOnlyList<BsyncBlazeDbChangeSet> sets)
    {
        if (sets.Count == 1)
        {
            return sets[0];
        }

        var rows = new Dictionary<(string Table, string Key), int>();
        var merged = new List<BsyncBlazeDbChange>();
        foreach (var change in sets.SelectMany(set => set.Changes))
        {
            if (rows.TryGetValue((change.Table, change.Key), out var at))
            {
                merged[at] = merged[at] with { After = change.After };
            }
            else
            {
                rows.Add((change.Table, change.Key), merged.Count);
                merged.Add(change);
            }
        }

        return new BsyncBlazeDbChangeSet([.. merged.Where(change => !string.Equals(change.Before, change.After, StringComparison.Ordinal))]);
    }

    /// <summary>The collections the change set writes (the empty collection's schema row included).</summary>
    public IEnumerable<string> Collections() =>
        Changes.Select(change => (change.After ?? change.Before) is { } json ? CollectionOf(change.Table, json) : null)
            .OfType<string>()
            .Distinct(StringComparer.Ordinal);

    /// <summary>
    /// Applies the change set to the writer's tables if every row is still as the follower read it; call inside a
    /// transaction. Returns whether it applied (false changes nothing).
    /// </summary>
    /// <remarks>
    /// Rows are compared by what the writer reads from them, not by their text: a follower tab running another version
    /// of the app may write a row with a field this version does not have, or without one it has. A field that is absent
    /// on one side and null (or its default, when the writer reads it) on the other is the same row. A field one side
    /// cannot represent that holds a value cannot be carried across without losing it, so the change set is refused as
    /// incompatible (<see cref="InvalidDataException"/>) before anything changes: retrying on fresh state cannot help.
    /// </remarks>
    /// <exception cref="InvalidDataException">The change set comes from an incompatible version of the app.</exception>
    public bool TryApply(BsyncBlazeDbTables tables, BsyncBlazeDbUndo undo)
    {
        var rows = new object?[Changes.Length];
        var current = true;
        for (var i = 0; i < Changes.Length; i++)
        {
            var change = Changes[i];
            current &= IsCurrent(change.Table, change.Key, Current(tables, change.Table, change.Key), change.Before);
            rows[i] = change.After is null ? null : Read(change.Table, change.Key, change.After);
        }

        if (!current)
        {
            return false;
        }

        for (var i = 0; i < Changes.Length; i++)
        {
            switch (Changes[i].Table, rows[i])
            {
                case (Records, null):
                    undo.DeleteRecord(tables, Changes[i].Key);
                    break;
                case (Records, BsyncBlazeDbRecordRow row):
                    undo.PutRecord(tables, row);
                    break;
                case (Index, null):
                    undo.DeleteIndex(tables, Changes[i].Key);
                    break;
                case (Index, BsyncBlazeDbIndexRow row):
                    undo.PutIndex(tables, row);
                    break;
                case (Meta, null):
                    undo.DeleteMetaRow(tables, Changes[i].Key);
                    break;
                case (Meta, BsyncBlazeDbMetaRow row):
                    undo.PutMetaRow(tables, row);
                    break;
            }
        }

        return true;
    }

    /// <summary>
    /// Whether the row the follower read (<paramref name="before"/>) is the writer's <paramref name="current"/> row: the
    /// same text, or the same row once the writer reads it. Otherwise false when a field both versions know differs (a
    /// concurrent write: the follower runs again on fresh state); a difference only in fields the follower does not know
    /// throws, because the follower can never read them.
    /// </summary>
    private static bool IsCurrent(string table, string key, string? current, string? before)
    {
        if (string.Equals(current, before, StringComparison.Ordinal))
        {
            return true;
        }

        if (current is null || before is null)
        {
            return false;
        }

        if (string.Equals(Json(table, Read(table, key, before)), current, StringComparison.Ordinal))
        {
            return true;
        }

        var held = Object(current);
        foreach (var (name, value) in Object(before))
        {
            if (held.TryGetPropertyValue(name, out var other) && !JsonNode.DeepEquals(value, other))
            {
                return false;
            }
        }

        throw Incompatible(table, key);
    }

    /// <summary>
    /// Reads a row the follower wrote as the writer's row type. A field the writer does not have is accepted only when it
    /// is null: dropping a value would lose data the follower's version keeps.
    /// </summary>
    private static object Read(string table, string key, string json)
    {
        object row;
        try
        {
            row = table switch
            {
                Records => (object?)JsonSerializer.Deserialize(json, BsyncBlazeDbJson.Default.BsyncBlazeDbRecordRow),
                Index => JsonSerializer.Deserialize(json, BsyncBlazeDbJson.Default.BsyncBlazeDbIndexRow),
                Meta => JsonSerializer.Deserialize(json, BsyncBlazeDbJson.Default.BsyncBlazeDbMetaRow),
                _ => throw new InvalidDataException($"Unknown table '{table}' in a change set; the tab that sent it runs an incompatible version of the app."),
            } ?? throw Incompatible(table, key);
        }
        catch (JsonException error)
        {
            throw new InvalidDataException($"The {table} row '{key}' of a change set is not readable; the tab that sent it runs an incompatible version of the app.", error);
        }

        var canonical = Json(table, row);
        if (!string.Equals(canonical, json, StringComparison.Ordinal))
        {
            var kept = Object(canonical);
            foreach (var (name, value) in Object(json))
            {
                if (value is not null && !kept.ContainsKey(name))
                {
                    throw Incompatible(table, key);
                }
            }
        }

        return row;
    }

    private static string Json(string table, object row) => table switch
    {
        Records => Json((BsyncBlazeDbRecordRow)row)!,
        Index => Json((BsyncBlazeDbIndexRow)row)!,
        _ => Json((BsyncBlazeDbMetaRow)row)!,
    };

    private static JsonObject Object(string json) =>
        JsonNode.Parse(json) as JsonObject ?? throw new InvalidDataException("A change set row is not a JSON object.");

    private static InvalidDataException Incompatible(string table, string key) =>
        new($"The {table} row '{key}' holds fields only one of the tabs sharing the database knows: the tabs run incompatible versions of the app. Reload every tab of the app.");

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
