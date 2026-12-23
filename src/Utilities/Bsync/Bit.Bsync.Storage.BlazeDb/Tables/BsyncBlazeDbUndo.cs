namespace Bit.Bsync;

/// <summary>
/// The writes of one Bsync operation, made through this log so they can be taken back: the state each touched row had
/// before the operation is kept, and <see cref="Revert"/> restores it. A committed BlazeDb transaction cannot be rolled
/// back, so a flush that fails is answered with a second transaction that puts every row back; both reach storage
/// together later, which leaves storage as it was.
/// </summary>
internal sealed class BsyncBlazeDbUndo
{
    private readonly Dictionary<string, BsyncBlazeDbRecordRow?> _records = new(StringComparer.Ordinal);
    private readonly Dictionary<string, BsyncBlazeDbIndexRow?> _index = new(StringComparer.Ordinal);
    private readonly Dictionary<string, BsyncBlazeDbMetaRow?> _meta = new(StringComparer.Ordinal);

    /// <summary>Whether anything was written.</summary>
    public bool IsEmpty => _records.Count == 0 && _index.Count == 0 && _meta.Count == 0;

    public void PutRecord(BsyncBlazeDbTables tables, BsyncBlazeDbRecordRow row)
    {
        _records.TryAdd(row.Key, tables.Records.Get(row.Key));
        tables.Records.Upsert(row);
    }

    public bool DeleteRecord(BsyncBlazeDbTables tables, string key)
    {
        if (!tables.Records.TryGet(key, out var old))
        {
            return false;
        }

        _records.TryAdd(key, old);
        tables.Records.Delete(key);
        return true;
    }

    public void PutIndex(BsyncBlazeDbTables tables, BsyncBlazeDbIndexRow row)
    {
        _index.TryAdd(row.Key, tables.Index.Get(row.Key));
        tables.Index.Upsert(row);
    }

    public void DeleteIndex(BsyncBlazeDbTables tables, string key)
    {
        if (tables.Index.TryGet(key, out var old))
        {
            _index.TryAdd(key, old);
            tables.Index.Delete(key);
        }
    }

    public void SetMeta(BsyncBlazeDbTables tables, string collection, string name, string value)
    {
        var key = BsyncBlazeDbTables.MetaKey(collection, name);
        var old = tables.Meta.Get(key);
        if (old is not null && string.Equals(old.Value, value, StringComparison.Ordinal))
        {
            return;
        }

        _meta.TryAdd(key, old);
        tables.Meta.Upsert(new BsyncBlazeDbMetaRow { Key = key, Collection = collection, Name = name, Value = value });
    }

    public void DeleteMeta(BsyncBlazeDbTables tables, string collection, string name)
    {
        var key = BsyncBlazeDbTables.MetaKey(collection, name);
        if (tables.Meta.TryGet(key, out var old))
        {
            _meta.TryAdd(key, old);
            tables.Meta.Delete(key);
        }
    }

    /// <summary>Writes a meta row as it is (a follower's change set carries whole rows).</summary>
    public void PutMetaRow(BsyncBlazeDbTables tables, BsyncBlazeDbMetaRow row)
    {
        _meta.TryAdd(row.Key, tables.Meta.Get(row.Key));
        tables.Meta.Upsert(row);
    }

    /// <summary>Deletes a meta row by its key.</summary>
    public void DeleteMetaRow(BsyncBlazeDbTables tables, string key)
    {
        if (tables.Meta.TryGet(key, out var old))
        {
            _meta.TryAdd(key, old);
            tables.Meta.Delete(key);
        }
    }

    /// <summary>
    /// The touched rows as they were before and are now (multi-tab mode: what a follower sends the writer tab). Rows a
    /// write touched and left as they were are left out.
    /// </summary>
    public BsyncBlazeDbChangeSet ToChangeSet(BsyncBlazeDbTables tables)
    {
        var changes = new List<BsyncBlazeDbChange>();
        void Add(string table, string key, string? before, string? after)
        {
            if (!string.Equals(before, after, StringComparison.Ordinal))
            {
                changes.Add(new BsyncBlazeDbChange(table, key, before, after));
            }
        }

        foreach (var (key, old) in _records)
        {
            Add(BsyncBlazeDbChangeSet.Records, key, BsyncBlazeDbChangeSet.Json(old), BsyncBlazeDbChangeSet.Json(tables.Records.Get(key)));
        }

        foreach (var (key, old) in _index)
        {
            Add(BsyncBlazeDbChangeSet.Index, key, BsyncBlazeDbChangeSet.Json(old), BsyncBlazeDbChangeSet.Json(tables.Index.Get(key)));
        }

        foreach (var (key, old) in _meta)
        {
            Add(BsyncBlazeDbChangeSet.Meta, key, BsyncBlazeDbChangeSet.Json(old), BsyncBlazeDbChangeSet.Json(tables.Meta.Get(key)));
        }

        return new BsyncBlazeDbChangeSet([.. changes]);
    }

    /// <summary>Puts every touched row back as it was; call inside a transaction.</summary>
    public void Revert(BsyncBlazeDbTables tables)
    {
        foreach (var (key, old) in _records)
        {
            if (old is null)
            {
                tables.Records.Delete(key);
            }
            else
            {
                tables.Records.Upsert(old);
            }
        }

        foreach (var (key, old) in _index)
        {
            if (old is null)
            {
                tables.Index.Delete(key);
            }
            else
            {
                tables.Index.Upsert(old);
            }
        }

        foreach (var (key, old) in _meta)
        {
            if (old is null)
            {
                tables.Meta.Delete(key);
            }
            else
            {
                tables.Meta.Upsert(old);
            }
        }
    }
}
