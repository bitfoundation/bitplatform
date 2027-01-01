using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;

namespace Bit.BlazorUI;

/// <summary>
/// A <see cref="BitFileManagerProvider"/> whose files live in memory, for as long as the provider does: for demos, tests,
/// and the small trees an app keeps itself (a scratch folder, an export it builds). It does everything but keep a trash.
/// </summary>
/// <remarks>
/// <para>
/// It holds itself to what a real provider checks: every name against the rules of most stores (no separators, no control
/// characters, no <c>.</c> or <c>..</c>, no white space at either end, at most 255 characters), every target against
/// what it may hold, and the items <see cref="SetReadOnly"/> marks - with everything inside them - against any change.
/// Its ids are generated (<c>i1</c>, <c>i2</c>, ...), never paths, so a file manager over it shows whether it reads
/// anything into an id.
/// </para>
/// <para>
/// <see cref="Latency"/> and <see cref="FailWith"/> make it a slow or failing store, to see how a file manager waits and
/// fails over it. The tree is filled with <see cref="AddFolder"/> and <see cref="AddFile"/>, which take paths, raise
/// <see cref="BitFileManagerProvider.Changed"/> as every change does, and are neither delayed nor failed.
/// </para>
/// <para>
/// It takes concurrent calls: each one reads and changes the tree under a lock, and raises its changes once it has let go
/// of it. The changes are raised one at a time and in the order they were made: a call that finds another one raising
/// leaves its own to that one, and may return before they are raised.
/// </para>
/// </remarks>
public class BitFileManagerMemoryProvider : BitFileManagerProvider
{
    private const int ReadChunkSize = 81_920;

    private readonly Lock _lock = new();
    private readonly Dictionary<string, Node> _nodes = new(StringComparer.Ordinal);
    // The changes made and not raised yet, in order, and whether a call is raising them now.
    private readonly Queue<BitFileManagerChange> _pending = new();
    private readonly StringComparer _nameComparer;
    private readonly TimeProvider _time;
    private readonly Node _root;
    private long _lastId;
    private bool _raising;



    /// <summary>
    /// An empty store whose root folder has the given name.
    /// </summary>
    /// <param name="rootName">The name of the root folder, which a file manager shows first in the path.</param>
    /// <param name="nameComparer">Whether two names in one folder are the same name; case-insensitive by default.</param>
    /// <param name="timeProvider">The clock the items' dates and the <see cref="Latency"/> are read from; the system's by default.</param>
    public BitFileManagerMemoryProvider(string rootName = "Files", StringComparer? nameComparer = null, TimeProvider? timeProvider = null)
    {
        if (BitFileManagerNames.Check(rootName) is { } problem) throw new ArgumentException($"The root's name is not valid ({problem}).", nameof(rootName));

        _nameComparer = nameComparer ?? StringComparer.OrdinalIgnoreCase;
        _time = timeProvider ?? TimeProvider.System;

        var now = _time.GetUtcNow();
        _root = new Node(null, new BitFileManagerItem { Id = NextId(), Name = rootName, IsFolder = true, HasFolders = false, Created = now, Modified = now }, _nameComparer);
        _root.Item = _root.Item with { Permissions = PermissionsOf(_root) };
        _nodes.Add(_root.Item.Id, _root);
    }



    /// <summary>
    /// Every capability but <see cref="BitFileManagerCapabilities.Trash"/>: a deleted item is gone.
    /// </summary>
    public override BitFileManagerCapabilities Capabilities => BitFileManagerCapabilities.Search |
                                                              BitFileManagerCapabilities.CreateFolder |
                                                              BitFileManagerCapabilities.Rename |
                                                              BitFileManagerCapabilities.Delete |
                                                              BitFileManagerCapabilities.Move |
                                                              BitFileManagerCapabilities.Copy |
                                                              BitFileManagerCapabilities.Upload |
                                                              BitFileManagerCapabilities.Download |
                                                              BitFileManagerCapabilities.Changes;

    /// <inheritdoc />
    public override StringComparer NameComparer => _nameComparer;

    /// <summary>
    /// Asked before each call, with its kind and the id it is about (the folder, for a listing, a search, a new folder
    /// or an upload): the exception it returns is what the call throws, and a null lets the call go ahead. It is how a
    /// demo or a test makes the store refuse or fail one call or every call.
    /// </summary>
    public Func<BitFileManagerOperationKind, string, BitFileManagerException?>? FailWith { get; set; }

    /// <summary>
    /// How long each call waits before it does anything, as a store over a network would; the wait is canceled with the
    /// call. Zero, the default, waits not at all.
    /// </summary>
    public TimeSpan Latency { get; set; }

    /// <summary>
    /// The largest file an upload may store, in bytes, past which it fails with
    /// <see cref="BitFileManagerErrorKind.TooLarge"/>. Zero, the default, sets no limit.
    /// </summary>
    public long MaxFileSize { get; set; }

    /// <summary>
    /// The id of the root folder.
    /// </summary>
    public string RootId => _root.Item.Id;



    /// <summary>
    /// Adds the folders of a path (<c>Documents/Reports</c>, separated by <c>/</c> or <c>\</c>), each of them unless it is
    /// there already, and returns the last; an empty path returns the root. A folder to add to a read-only one is refused
    /// (<see cref="BitFileManagerErrorKind.Denied"/>).
    /// </summary>
    public BitFileManagerItem AddFolder(string path)
    {
        var segments = Segments(path);
        var changes = new List<BitFileManagerChange>();

        BitFileManagerItem folder;
        lock (_lock)
        {
            folder = EnsureFolders(segments, changes).Item;
            Enqueue(changes);
        }

        Raise();
        return folder;
    }

    /// <summary>
    /// Adds a file at a path (<c>Documents/report.pdf</c>), with the folders it is in where they are not there already,
    /// and returns it. A read-only folder takes none (<see cref="BitFileManagerErrorKind.Denied"/>).
    /// </summary>
    /// <param name="path">Where the file goes, its name last.</param>
    /// <param name="size">The file's size in bytes, which <paramref name="content"/> sets instead when given.</param>
    /// <param name="modified">When the file was last changed; now by default.</param>
    /// <param name="contentType">The file's media type, if it is to be stated rather than read off the extension.</param>
    /// <param name="content">The file's content, which a download or a preview reads.</param>
    /// <param name="contentUrl">An address the file's content is read from instead of <paramref name="content"/>.</param>
    /// <param name="thumbnailUrl">An address of a small picture of the file.</param>
    public BitFileManagerItem AddFile(string path,
                                      long size = 0,
                                      DateTimeOffset? modified = null,
                                      string? contentType = null,
                                      byte[]? content = null,
                                      string? contentUrl = null,
                                      string? thumbnailUrl = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(size);

        var segments = Segments(path);
        if (segments.Length == 0) throw new ArgumentException("A file's path needs at least its name.", nameof(path));

        var changes = new List<BitFileManagerChange>();

        BitFileManagerItem file;
        lock (_lock)
        {
            var folder = EnsureFolders(segments[..^1], changes);
            var name = segments[^1];
            if (folder.Children!.ContainsKey(name)) throw new ArgumentException($"There is already an item at '{path}'.", nameof(path));

            DemandWritable(folder);

            var now = _time.GetUtcNow();
            var node = Create(folder, new BitFileManagerItem
            {
                Id = string.Empty,
                Name = name,
                Size = content?.LongLength ?? size,
                Created = modified ?? now,
                Modified = modified ?? now,
                ContentType = contentType,
                ThumbnailUrl = thumbnailUrl,
            }, changes);
            node.Content = content;
            node.ContentUrl = contentUrl;

            file = node.Item;
            changes.Add(BitFileManagerChange.Created(file));
            Enqueue(changes);
        }

        Raise();
        return file;
    }

    /// <summary>
    /// The item at a path (<c>Documents/report.pdf</c>), or null when there is none; an empty path is the root.
    /// </summary>
    public BitFileManagerItem? Find(string path)
    {
        var segments = Segments(path);

        lock (_lock)
        {
            var node = _root;
            foreach (var segment in segments)
            {
                if (node.Children is null || node.Children.TryGetValue(segment, out var next) is false) return null;

                node = next;
            }

            return node.Item;
        }
    }

    /// <summary>
    /// Marks an item read-only, or takes the mark away. A read-only item - and everything inside a read-only folder -
    /// can be read, downloaded and copied, but not renamed, moved, deleted or added to, and its
    /// <see cref="BitFileManagerItem.Permissions"/> say so. A folder holding one, however deep, cannot be deleted or
    /// replaced either, which would delete it too.
    /// </summary>
    public void SetReadOnly(string id, bool readOnly = true)
    {
        ArgumentNullException.ThrowIfNull(id);

        var changes = new List<BitFileManagerChange>();

        lock (_lock)
        {
            if (_nodes.TryGetValue(id, out var node) is false) throw new ArgumentException($"No item has the id '{id}'.", nameof(id));
            if (node.ReadOnly == readOnly) return;

            node.ReadOnly = readOnly;
            RefreshPermissions(node);

            changes.Add(BitFileManagerChange.Updated(node.Item));
            // What is inside a folder changed with it, item by item, which one reset says at once.
            if (node.IsFolder) changes.Add(BitFileManagerChange.Reset(node.Item.Id));
            Enqueue(changes);
        }

        Raise();
    }



    /// <inheritdoc />
    public override async ValueTask<BitFileManagerItem> GetRootAsync(CancellationToken cancellationToken = default)
    {
        await BeginAsync(BitFileManagerOperationKind.Read, RootId, cancellationToken);

        lock (_lock)
        {
            return _root.Item;
        }
    }

    /// <inheritdoc />
    public override async ValueTask<BitFileManagerItem?> GetItemAsync(string id, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(id);

        await BeginAsync(BitFileManagerOperationKind.Read, id, cancellationToken);

        lock (_lock)
        {
            return _nodes.TryGetValue(id, out var node) ? node.Item : null;
        }
    }

    /// <inheritdoc />
    public override async ValueTask<IReadOnlyList<BitFileManagerItem>> GetAncestorsAsync(string id, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(id);

        await BeginAsync(BitFileManagerOperationKind.Read, id, cancellationToken);

        lock (_lock)
        {
            var ancestors = new List<BitFileManagerItem>();
            for (var parent = NodeOf(id).Parent; parent is not null; parent = parent.Parent)
            {
                ancestors.Add(parent.Item);
            }

            ancestors.Reverse();
            return ancestors;
        }
    }

    /// <inheritdoc />
    public override async IAsyncEnumerable<BitFileManagerItem> ListAsync(string folderId, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(folderId);

        await BeginAsync(BitFileManagerOperationKind.List, folderId, cancellationToken);

        BitFileManagerItem[] items;
        lock (_lock)
        {
            items = FolderOf(folderId).Children!.Values.Select(n => n.Item).ToArray();
        }

        foreach (var item in items)
        {
            cancellationToken.ThrowIfCancellationRequested();
            yield return item;
        }
    }

    /// <inheritdoc />
    public override async IAsyncEnumerable<BitFileManagerItem> ListFoldersAsync(string folderId, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(folderId);

        await BeginAsync(BitFileManagerOperationKind.List, folderId, cancellationToken);

        BitFileManagerItem[] folders;
        lock (_lock)
        {
            folders = FolderOf(folderId).Children!.Values.Where(n => n.IsFolder).Select(n => n.Item).ToArray();
        }

        foreach (var folder in folders)
        {
            cancellationToken.ThrowIfCancellationRequested();
            yield return folder;
        }
    }

    /// <summary>
    /// The items whose names hold the text, whatever their case and diacritics (<c>resume</c> finds <c>Résumé.pdf</c>).
    /// </summary>
    public override async IAsyncEnumerable<BitFileManagerItem> SearchAsync(string folderId, BitFileManagerSearch search, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(folderId);
        ArgumentNullException.ThrowIfNull(search);

        await BeginAsync(BitFileManagerOperationKind.Search, folderId, cancellationToken);

        var text = Fold(search.Text.Trim());
        if (text.Length == 0) yield break;

        var found = new List<BitFileManagerItem>();
        lock (_lock)
        {
            var folders = new Stack<Node>();
            folders.Push(FolderOf(folderId));
            while (folders.Count > 0)
            {
                cancellationToken.ThrowIfCancellationRequested();

                foreach (var child in folders.Pop().Children!.Values)
                {
                    if (Fold(child.Item.Name).Contains(text, StringComparison.OrdinalIgnoreCase)) found.Add(child.Item);
                    if (search.Recursive && child.IsFolder) folders.Push(child);
                }
            }
        }

        foreach (var item in found)
        {
            cancellationToken.ThrowIfCancellationRequested();
            yield return item;
        }
    }

    /// <inheritdoc />
    public override async ValueTask<BitFileManagerItem> CreateFolderAsync(string parentId, string name, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(parentId);
        ArgumentNullException.ThrowIfNull(name);

        await BeginAsync(BitFileManagerOperationKind.CreateFolder, parentId, cancellationToken);

        var changes = new List<BitFileManagerChange>();

        BitFileManagerItem folder;
        lock (_lock)
        {
            var parent = FolderOf(parentId);
            DemandWritable(parent);
            DemandName(name);
            if (parent.Children!.TryGetValue(name, out var existing)) throw Conflict(existing);

            cancellationToken.ThrowIfCancellationRequested();

            var now = _time.GetUtcNow();
            folder = Create(parent, new BitFileManagerItem { Id = string.Empty, Name = name, IsFolder = true, Created = now, Modified = now }, changes).Item;
            changes.Add(BitFileManagerChange.Created(folder));
            Enqueue(changes);
        }

        Raise();
        return folder;
    }

    /// <inheritdoc />
    public override async ValueTask<BitFileManagerItem> RenameAsync(string id, string name, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(id);
        ArgumentNullException.ThrowIfNull(name);

        await BeginAsync(BitFileManagerOperationKind.Rename, id, cancellationToken);

        var changes = new List<BitFileManagerChange>();

        BitFileManagerItem renamed;
        lock (_lock)
        {
            var node = NodeOf(id);
            DemandChangeable(node);
            DemandName(name);

            if (string.Equals(node.Item.Name, name, StringComparison.Ordinal)) return node.Item;

            var parent = node.Parent!;
            // The item itself is in the way only of a rename that changes nothing but the case, which goes ahead.
            if (parent.Children!.TryGetValue(name, out var other) && other != node) throw Conflict(other);

            cancellationToken.ThrowIfCancellationRequested();

            parent.Children.Remove(node.Item.Name);
            node.Item = node.Item with { Name = name };
            parent.Children.Add(name, node);

            renamed = node.Item;
            changes.Add(BitFileManagerChange.Updated(renamed));
            Enqueue(changes);
        }

        Raise();
        return renamed;
    }

    /// <inheritdoc />
    public override async ValueTask DeleteAsync(string id, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(id);

        await BeginAsync(BitFileManagerOperationKind.Delete, id, cancellationToken);

        var changes = new List<BitFileManagerChange>();

        lock (_lock)
        {
            var node = NodeOf(id);
            DemandChangeable(node);
            DemandRemovable(node);

            cancellationToken.ThrowIfCancellationRequested();

            Remove(node, changes);
            Enqueue(changes);
        }

        Raise();
    }

    /// <inheritdoc />
    public override async ValueTask<BitFileManagerItem> MoveAsync(string id, string folderId, BitFileManagerConflict conflict, BitFileManagerItem? existing = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(id);
        ArgumentNullException.ThrowIfNull(folderId);

        await BeginAsync(BitFileManagerOperationKind.Move, id, cancellationToken);

        var changes = new List<BitFileManagerChange>();

        BitFileManagerItem moved;
        lock (_lock)
        {
            var node = NodeOf(id);
            var target = FolderOf(folderId);
            DemandChangeable(node);
            if (target == node || IsInside(target, node)) throw new BitFileManagerException(BitFileManagerErrorKind.InvalidTarget);

            // Moved where it already is, it stays as it is.
            if (node.Parent == target) return node.Item;

            DemandWritable(target);

            var name = Place(target, node.Item.Name, node.IsFolder, conflict, existing, node, changes, cancellationToken, out var kept);
            if (name is null) return kept!.Item;

            var oldFolderId = node.Parent!.Item.Id;
            Unlink(node, changes);
            node.Item = node.Item with { ParentId = target.Item.Id, Name = name };
            Link(target, node, changes);

            moved = node.Item;
            changes.Add(BitFileManagerChange.Updated(moved, oldFolderId));
            Enqueue(changes);
        }

        Raise();
        return moved;
    }

    /// <inheritdoc />
    public override async ValueTask<BitFileManagerItem> CopyAsync(string id, string folderId, BitFileManagerConflict conflict, BitFileManagerItem? existing = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(id);
        ArgumentNullException.ThrowIfNull(folderId);

        await BeginAsync(BitFileManagerOperationKind.Copy, id, cancellationToken);

        var changes = new List<BitFileManagerChange>();

        BitFileManagerItem copied;
        lock (_lock)
        {
            var node = NodeOf(id);
            var target = FolderOf(folderId);
            // The root is every folder's ancestor, so it is refused here too.
            if (target == node || IsInside(target, node)) throw new BitFileManagerException(BitFileManagerErrorKind.InvalidTarget);

            DemandWritable(target);

            var name = Place(target, node.Item.Name, node.IsFolder, conflict, existing, node, changes, cancellationToken, out var kept);
            if (name is null) return kept!.Item;

            copied = Clone(node, target, name, _time.GetUtcNow(), changes).Item;
            changes.Add(BitFileManagerChange.Created(copied));
            Enqueue(changes);
        }

        Raise();
        return copied;
    }

    /// <inheritdoc />
    public override async ValueTask<BitFileManagerItem> UploadAsync(BitFileManagerUpload upload, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(upload);
        if (upload.Content is null) throw new ArgumentException("An upload needs its content.", nameof(upload));

        await BeginAsync(BitFileManagerOperationKind.Upload, upload.FolderId, cancellationToken);

        var maxSize = MaxFileSize;

        // What can be refused is refused before the content is read.
        lock (_lock)
        {
            var folder = FolderOf(upload.FolderId);
            DemandWritable(folder);
            DemandName(upload.Name);

            if (folder.Children!.TryGetValue(upload.Name, out var existing))
            {
                if (upload.Conflict == BitFileManagerConflict.Fail) throw Conflict(existing);
                if (upload.Conflict == BitFileManagerConflict.Skip) return existing.Item;
                if (upload.Conflict == BitFileManagerConflict.Replace && IsExpected(existing, upload.Existing) is false) throw Conflict(existing);
            }
        }

        if (maxSize > 0 && upload.Size > maxSize) throw new BitFileManagerException(BitFileManagerErrorKind.TooLarge);

        var content = await ReadAsync(upload.Content, maxSize, upload.Progress, cancellationToken);

        var changes = new List<BitFileManagerChange>();

        BitFileManagerItem file;
        lock (_lock)
        {
            // The tree may have changed while the content was read.
            var folder = FolderOf(upload.FolderId);
            DemandWritable(folder);

            var name = Place(folder, upload.Name, false, upload.Conflict, upload.Existing, null, changes, cancellationToken, out var kept);
            if (name is null) return kept!.Item;

            var now = _time.GetUtcNow();
            var node = Create(folder, new BitFileManagerItem
            {
                Id = string.Empty,
                Name = name,
                Size = content.LongLength,
                Created = now,
                Modified = upload.Modified ?? now,
                ContentType = upload.ContentType,
            }, changes);
            node.Content = content;

            file = node.Item;
            changes.Add(BitFileManagerChange.Created(file));
            Enqueue(changes);
        }

        Raise();
        return file;
    }

    /// <inheritdoc />
    public override async ValueTask<BitFileManagerContent> OpenAsync(string id, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(id);

        await BeginAsync(BitFileManagerOperationKind.Open, id, cancellationToken);

        string? url;
        byte[]? content;
        string? contentType;
        lock (_lock)
        {
            var node = NodeOf(id);
            if (node.IsFolder) throw new BitFileManagerException(BitFileManagerErrorKind.NotSupported);

            url = node.ContentUrl;
            content = node.Content;
            contentType = node.Item.ContentType;
        }

        return url is not null
            ? BitFileManagerContent.FromUrl(url, contentType)
            : BitFileManagerContent.FromStream(new MemoryStream(content ?? [], writable: false), contentType);
    }



    // The wait and the failure every call starts with.
    private async ValueTask BeginAsync(BitFileManagerOperationKind kind, string id, CancellationToken cancellationToken)
    {
        var latency = Latency;
        if (latency > TimeSpan.Zero)
        {
            await Task.Delay(latency, _time, cancellationToken);
        }
        else
        {
            cancellationToken.ThrowIfCancellationRequested();
        }

        if (FailWith?.Invoke(kind, id) is { } failure) throw failure;
    }

    private string NextId() => string.Create(CultureInfo.InvariantCulture, $"i{++_lastId}");

    // Puts the changes of a call in line under the lock it made them under, which is what keeps them in order.
    private void Enqueue(List<BitFileManagerChange> changes)
    {
        foreach (var change in changes)
        {
            _pending.Enqueue(change);
        }
    }

    // Raises what is in line, outside the lock. One call does so at a time: another one, or one a handler makes, leaves
    // its changes to the call already raising.
    private void Raise()
    {
        lock (_lock)
        {
            if (_raising) return;

            _raising = true;
        }

        while (true)
        {
            BitFileManagerChange? change;
            lock (_lock)
            {
                if (_pending.TryDequeue(out change) is false)
                {
                    _raising = false;
                    return;
                }
            }

            OnChanged(change);
        }
    }

    // The text less its diacritics, whether a letter and its mark are one character (as Windows writes a name) or two
    // (as macOS does). BitDiacritics keeps the length of the text, and so the marks that are characters of their own.
    private static string Fold(string text)
    {
        if (Ascii.IsValid(text)) return text;

        string decomposed;
        try
        {
            decomposed = text.Normalize(NormalizationForm.FormD);
        }
        catch (ArgumentException)
        {
            // Half a surrogate pair, which has no decomposed form, is searched for as it is.
            decomposed = text;
        }

        return string.Concat(decomposed.Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark));
    }

    private Node NodeOf(string id) => _nodes.TryGetValue(id, out var node) ? node : throw new BitFileManagerException(BitFileManagerErrorKind.NotFound);

    private Node FolderOf(string id)
    {
        var node = NodeOf(id);
        return node.IsFolder ? node : throw new BitFileManagerException(BitFileManagerErrorKind.InvalidTarget);
    }

    private static BitFileManagerException Conflict(Node existing) => new(BitFileManagerErrorKind.Conflict, existing: existing.Item);

    private static void DemandName(string name)
    {
        if (BitFileManagerNames.Check(name) is not null) throw new BitFileManagerException(BitFileManagerErrorKind.InvalidName);
    }

    // The root is renamed, moved and deleted by nobody, and a read-only item by nobody either.
    private static void DemandChangeable(Node node)
    {
        if (node.Parent is null || IsReadOnly(node)) throw new BitFileManagerException(BitFileManagerErrorKind.Denied);
    }

    private static void DemandWritable(Node folder)
    {
        if (IsReadOnly(folder)) throw new BitFileManagerException(BitFileManagerErrorKind.Denied);
    }

    // A folder goes with everything in it, so a read-only item anywhere inside keeps it.
    private static void DemandRemovable(Node node)
    {
        var nodes = new Stack<Node>();
        nodes.Push(node);
        while (nodes.Count > 0)
        {
            var n = nodes.Pop();
            if (n.ReadOnly) throw new BitFileManagerException(BitFileManagerErrorKind.Denied);

            if (n.Children is null) continue;

            foreach (var child in n.Children.Values)
            {
                nodes.Push(child);
            }
        }
    }

    // Whether the item in the way is the one the caller agreed to replace, if it named one. The id says it all here: a
    // file's content is never changed in place, only replaced by a file of another id.
    private static bool IsExpected(Node existing, BitFileManagerItem? expected) => expected is null || existing.Item.Id == expected.Id;

    private static bool IsReadOnly(Node node)
    {
        for (Node? n = node; n is not null; n = n.Parent)
        {
            if (n.ReadOnly) return true;
        }

        return false;
    }

    // Whether the node is somewhere inside the folder.
    private static bool IsInside(Node node, Node folder)
    {
        for (var n = node.Parent; n is not null; n = n.Parent)
        {
            if (n == folder) return true;
        }

        return false;
    }

    private static BitFileManagerPermissions PermissionsOf(Node node)
    {
        var permissions = BitFileManagerPermissions.All;

        // A folder has no content to download, and a file holds no items.
        permissions &= node.IsFolder ? ~BitFileManagerPermissions.Download : ~BitFileManagerPermissions.Write;

        if (node.Parent is null)
        {
            permissions &= ~(BitFileManagerPermissions.Rename | BitFileManagerPermissions.Move | BitFileManagerPermissions.Delete | BitFileManagerPermissions.Copy);
        }

        if (IsReadOnly(node))
        {
            permissions &= ~(BitFileManagerPermissions.Rename | BitFileManagerPermissions.Move | BitFileManagerPermissions.Delete | BitFileManagerPermissions.Write);
        }

        return permissions;
    }

    // Keeps the item of every node from the given one down when its permissions are the same, so an item that did not
    // change stays the very instance a file manager holds.
    private static void RefreshPermissions(Node node)
    {
        var nodes = new Stack<Node>();
        nodes.Push(node);
        while (nodes.Count > 0)
        {
            var n = nodes.Pop();
            var permissions = PermissionsOf(n);
            if (permissions != n.Item.Permissions) n.Item = n.Item with { Permissions = permissions };

            if (n.Children is null) continue;

            foreach (var child in n.Children.Values)
            {
                nodes.Push(child);
            }
        }
    }

    // Puts a new item into a folder under an id of its own, with the parent, the permissions and (for a folder) the
    // HasFolders of its place. The caller reports it, once whatever it holds is in it too.
    private Node Create(Node parent, BitFileManagerItem item, List<BitFileManagerChange>? changes)
    {
        var node = new Node(parent, item, _nameComparer);
        node.Item = item with
        {
            Id = NextId(),
            ParentId = parent.Item.Id,
            HasFolders = item.IsFolder ? false : null,
            Permissions = PermissionsOf(node),
        };

        _nodes.Add(node.Item.Id, node);
        Link(parent, node, changes);

        return node;
    }

    // A copy of a node and everything inside it, under new ids, put into the folder under the given name. Nothing inside
    // the copy is reported: the copy is.
    private Node Clone(Node source, Node parent, string name, DateTimeOffset now, List<BitFileManagerChange>? changes)
    {
        var copy = Create(parent, source.Item with { Name = name, Created = now }, changes);
        copy.Content = source.Content;
        copy.ContentUrl = source.ContentUrl;

        if (source.Children is not null)
        {
            foreach (var child in source.Children.Values.ToArray())
            {
                Clone(child, copy, child.Item.Name, now, null);
            }
        }

        return copy;
    }

    private void Link(Node folder, Node node, List<BitFileManagerChange>? changes)
    {
        folder.Children!.Add(node.Item.Name, node);
        node.Parent = folder;

        if (node.IsFolder) CountFolders(folder, 1, changes);
    }

    private static void Unlink(Node node, List<BitFileManagerChange>? changes)
    {
        var folder = node.Parent!;
        folder.Children!.Remove(node.Item.Name);

        if (node.IsFolder) CountFolders(folder, -1, changes);
    }

    // A folder's HasFolders changes, and is reported, only when its first folder comes or its last one goes.
    private static void CountFolders(Node folder, int delta, List<BitFileManagerChange>? changes)
    {
        var had = folder.FolderCount > 0;
        folder.FolderCount += delta;
        var has = folder.FolderCount > 0;
        if (had == has) return;

        folder.Item = folder.Item with { HasFolders = has };
        changes?.Add(BitFileManagerChange.Updated(folder.Item));
    }

    private void Remove(Node node, List<BitFileManagerChange> changes)
    {
        var folderId = node.Parent!.Item.Id;
        Unlink(node, changes);

        var nodes = new Stack<Node>();
        nodes.Push(node);
        while (nodes.Count > 0)
        {
            var n = nodes.Pop();
            _nodes.Remove(n.Item.Id);

            if (n.Children is null) continue;

            foreach (var child in n.Children.Values)
            {
                nodes.Push(child);
            }
        }

        changes.Add(BitFileManagerChange.Deleted(node.Item.Id, folderId));
    }

    // The name an item going into the folder takes, deleting the item in the way for a Replace; or null, with the item in
    // the way as kept, for a Skip - and for a Replace of the source by itself, which a copy into its own folder would be.
    private string? Place(Node folder,
                          string name,
                          bool isFolder,
                          BitFileManagerConflict conflict,
                          BitFileManagerItem? expected,
                          Node? source,
                          List<BitFileManagerChange> changes,
                          CancellationToken cancellationToken,
                          out Node? kept)
    {
        kept = null;

        if (folder.Children!.TryGetValue(name, out var existing) is false)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return name;
        }

        if (conflict == BitFileManagerConflict.Skip || (conflict == BitFileManagerConflict.Replace && existing == source))
        {
            kept = existing;
            return null;
        }

        if (conflict == BitFileManagerConflict.KeepBoth)
        {
            for (var number = 2; ; number++)
            {
                var numbered = BitFileManagerNames.Numbered(name, number, isFolder);
                DemandName(numbered);

                if (folder.Children.ContainsKey(numbered)) continue;

                cancellationToken.ThrowIfCancellationRequested();
                return numbered;
            }
        }

        // A file never takes a folder's place nor a folder a file's, a folder never goes in place of one it is inside, and
        // no item but the one agreed to is replaced.
        if (conflict != BitFileManagerConflict.Replace ||
            existing.IsFolder != isFolder ||
            (source is not null && IsInside(source, existing)) ||
            IsExpected(existing, expected) is false)
        {
            throw Conflict(existing);
        }

        DemandRemovable(existing);

        cancellationToken.ThrowIfCancellationRequested();

        Remove(existing, changes);
        return name;
    }

    private static async Task<byte[]> ReadAsync(Stream stream, long maxSize, IProgress<long>? progress, CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[ReadChunkSize];
        long total = 0;

        int read;
        while ((read = await stream.ReadAsync(chunk, cancellationToken)) > 0)
        {
            total += read;
            // The size the browser reported is the file's word for itself: what counts is what arrives.
            if (maxSize > 0 && total > maxSize) throw new BitFileManagerException(BitFileManagerErrorKind.TooLarge);

            buffer.Write(chunk, 0, read);
            progress?.Report(total);
        }

        return buffer.ToArray();
    }

    // The folders the tree holds at the given path, made where they are not there yet; for the methods filling the tree.
    private Node EnsureFolders(ReadOnlySpan<string> segments, List<BitFileManagerChange> changes)
    {
        var folder = _root;
        foreach (var segment in segments)
        {
            if (folder.Children!.TryGetValue(segment, out var next))
            {
                if (next.IsFolder is false) throw new ArgumentException($"'{segment}' is a file, not a folder.", "path");

                folder = next;
                continue;
            }

            DemandWritable(folder);

            var now = _time.GetUtcNow();
            folder = Create(folder, new BitFileManagerItem { Id = string.Empty, Name = segment, IsFolder = true, Created = now, Modified = now }, changes);
            changes.Add(BitFileManagerChange.Created(folder.Item));
        }

        return folder;
    }

    private static string[] Segments(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        var segments = path.Split(['/', '\\'], StringSplitOptions.RemoveEmptyEntries);
        foreach (var segment in segments)
        {
            if (BitFileManagerNames.Check(segment) is { } problem) throw new ArgumentException($"'{segment}' is not a valid name ({problem}).", nameof(path));
        }

        return segments;
    }



    private sealed class Node
    {
        public Node(Node? parent, BitFileManagerItem item, StringComparer nameComparer)
        {
            Parent = parent;
            Item = item;
            Children = item.IsFolder ? new(nameComparer) : null;
        }

        public Node? Parent;

        public BitFileManagerItem Item;

        // A folder's items by name; null for a file.
        public readonly Dictionary<string, Node>? Children;

        // How many of a folder's items are folders, which its HasFolders says.
        public int FolderCount;

        public bool ReadOnly;

        public byte[]? Content;

        public string? ContentUrl;

        public bool IsFolder => Children is not null;
    }
}
