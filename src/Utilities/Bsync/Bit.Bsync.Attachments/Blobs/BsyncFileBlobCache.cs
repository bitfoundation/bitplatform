using System.Security.Cryptography;

namespace Bit.Bsync;

/// <summary>
/// An <see cref="IBsyncBlobCache"/> in a directory (native hosts, next to the SQLite replica):
/// <list type="bullet">
/// <item><c>objects/ab/&lt;sha256&gt;</c>: verified content. A file appears here only by an atomic rename after its hash
/// was checked.</item>
/// <item><c>partial/&lt;sha256&gt;.part</c>: a transfer in progress, flushed after every append.</item>
/// </list>
/// </summary>
public sealed class BsyncFileBlobCache : IBsyncBlobCacheReplacement, IBsyncBlobCacheInventory, IBsyncBlobCachePagedInventory, IBsyncPlainBlobCache, IBsyncImportStagingCollector, IBsyncRetiredContentCollector
{
    /// <inheritdoc />
    public bool SupportsVerifiedReplacement => true;
    private readonly string _objects;
    private readonly string _partial;
    private readonly string _retired;
    private readonly SemaphoreSlim _retiredCollection = new(1, 1);
    private string? _retiredContinuation;

    /// <summary>Creates the cache in <paramref name="directory"/> (created if needed).</summary>
    public BsyncFileBlobCache(string directory)
    {
        ArgumentException.ThrowIfNullOrEmpty(directory);
        Directory = directory;
        _objects = Path.Combine(directory, "objects");
        _partial = Path.Combine(directory, "partial");
        _retired = Path.Combine(directory, "retired");
        System.IO.Directory.CreateDirectory(_objects);
        System.IO.Directory.CreateDirectory(_partial);
        System.IO.Directory.CreateDirectory(_retired);
    }

    /// <summary>The cache's directory.</summary>
    public string Directory { get; }

    /// <inheritdoc />
    public Task<long> GetStoredBytesAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(new DirectoryInfo(_objects).EnumerateFiles("*", SearchOption.AllDirectories)
            .Concat(new DirectoryInfo(_partial).EnumerateFiles()).Concat(new DirectoryInfo(_retired).EnumerateFiles()).Sum(LengthOf));
    }

    /// <summary>
    /// A listed file's length, or 0 once it is gone: files come and go while a measure runs (an import's staging file, a
    /// completed or discarded partial, an eviction, a reclaimed retired file), and a file deleted since it was listed holds
    /// no bytes, so the measure never fails the operation that asked for it.
    /// </summary>
    private static long LengthOf(FileInfo file)
    {
        try
        {
            return file.Length;
        }
        catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException)
        {
            return 0;
        }
    }

    /// <summary>
    /// Deletes at most <paramref name="limit"/> import staging files (<c>partial/import-*</c>) not written to for
    /// <paramref name="minimumAge"/>: an import interrupted by a crash leaves one, and it otherwise counts as protected
    /// capacity forever (B6). A file still open by a live import is kept (Windows refuses the delete); keep the age well
    /// above the longest import. Returns the bytes removed.
    /// </summary>
    public Task<long> CollectAbandonedImportsAsync(TimeSpan minimumAge, int limit = 128, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(minimumAge, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
        var horizon = DateTime.UtcNow - minimumAge;
        long removed = 0;
        var examined = 0;
        foreach (var file in new DirectoryInfo(_partial).EnumerateFiles("import-*"))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (examined++ == limit) break;
            if (file.LastWriteTimeUtc >= horizon) continue;
            var length = file.Length;
            try
            {
                file.Delete();
                removed += length;
            }
            catch (IOException)
            {
                // Still open by a live import.
            }
            catch (UnauthorizedAccessException)
            {
                // Kept; the next collection retries.
            }
        }

        return Task.FromResult(removed);
    }

    /// <summary>
    /// Reclaims at most limit retired replacement files only after exclusive physical open proves all old readers
    /// released them. Suspended readers remain protected; process death releases handles. Unknown filenames remain.
    /// Returned bytes were removed. Retired bytes remain included in physical inventory until successfully reclaimed.
    /// </summary>
    public async Task<long> CollectRetiredAsync(int limit = 128, CancellationToken cancellationToken = default)
    {
        await _retiredCollection.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var page = await CollectRetiredPageAsync(_retiredContinuation, limit, cancellationToken).ConfigureAwait(false);
            _retiredContinuation = page.Continuation;
            return page.RemovedBytes;
        }
        finally { _retiredCollection.Release(); }
    }

    /// <summary>
    /// Probes at most limit files in ordinal filename order, including unknown or busy files in progress.
    /// Persist Continuation across cache instances; restart at null after the end to revisit busy readers and new files.
    /// Directory enumeration is linear but retains at most limit names and checks cancellation per entry.
    /// The caller must hold account lifetime ownership. Unknown filenames are never deleted.
    /// </summary>
    public Task<BsyncBlobRetiredCollectionResult> CollectRetiredPageAsync(string? afterFileName = null, int limit = 128,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1); ArgumentOutOfRangeException.ThrowIfGreaterThan(limit, 1000);
        if (afterFileName is not null && (afterFileName.Length == 0 || Path.GetFileName(afterFileName) != afterFileName ||
            afterFileName.IndexOfAny(['/', '\\']) >= 0)) throw new ArgumentException("Expected a filename continuation.", nameof(afterFileName));
        cancellationToken.ThrowIfCancellationRequested();
        var names = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var path in System.IO.Directory.EnumerateFiles(_retired))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var name = Path.GetFileName(path);
            if (afterFileName is not null && StringComparer.Ordinal.Compare(name, afterFileName) <= 0) continue;
            names.Add(name);
            if (names.Count > limit) names.Remove(names.Max!);
        }
        long removed = 0;
        foreach (var name in names)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (name.Length != 101 || name[64] != '-' || !name.EndsWith(".old", StringComparison.Ordinal) ||
                !name[..64].All(char.IsAsciiHexDigitLower) || !Guid.TryParseExact(name.AsSpan(65, 32), "N", out _)) continue;
            removed = checked(removed + TryReclaim(Path.Combine(_retired, name)));
        }
        return Task.FromResult(new BsyncBlobRetiredCollectionResult(names.Count, removed, names.Count == limit ? names.Max : null));
    }

    private static long TryReclaim(string path)
    {
        try
        {
            using var exclusive = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None, 1, FileOptions.DeleteOnClose);
            return exclusive.Length;
        }
        catch (FileNotFoundException) { return 0; }
        // Busy: a reader still holds the file. Windows reports a sharing or lock violation (32, 33); on Unix .NET's FileShare.None
        // is an advisory lock that fails with EWOULDBLOCK, 11 on Linux and 35 on macOS, iOS and Mac Catalyst.
        catch (IOException error) when ((error.HResult & 0xffff) is 32 or 33 or 11 or 35) { return 0; }
    }

    /// <inheritdoc />
    public Task<long?> SizeAsync(string sha256, CancellationToken cancellationToken = default) =>
        Task.FromResult(new FileInfo(ObjectPath(sha256)) is { Exists: true } file ? file.Length : (long?)null);

    /// <inheritdoc />
    public Task<long> PartialLengthAsync(string sha256, CancellationToken cancellationToken = default) =>
        Task.FromResult(new FileInfo(PartialPath(sha256)) is { Exists: true } file ? file.Length : 0L);

    /// <inheritdoc />
    public async Task AppendPartialAsync(string sha256, ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken = default)
    {
        await using var file = new FileStream(PartialPath(sha256), FileMode.Append, FileAccess.Write, FileShare.None, 81920, useAsync: true);
        await file.WriteAsync(bytes, cancellationToken).ConfigureAwait(false);
        await file.FlushAsync(cancellationToken).ConfigureAwait(false);
        file.Flush(flushToDisk: true);
    }

    /// <inheritdoc />
    public async Task<bool> CompletePartialAsync(string sha256, CancellationToken cancellationToken = default)
    {
        var partial = PartialPath(sha256);
        if (!File.Exists(partial))
        {
            return false;
        }

        bool matches;
        await using (var file = new FileStream(partial, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true))
        {
            matches = string.Equals(Convert.ToHexStringLower(await SHA256.HashDataAsync(file, cancellationToken).ConfigureAwait(false)), sha256, StringComparison.Ordinal);
        }

        if (matches)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Promote(partial, sha256);
        }

        File.Delete(partial);
        return matches;
    }

    /// <inheritdoc />
    public Task DiscardPartialAsync(string sha256, CancellationToken cancellationToken = default)
    {
        File.Delete(PartialPath(sha256));
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<Stream?> OpenReadAsync(string sha256, CancellationToken cancellationToken = default)
    {
        var path = ObjectPath(sha256);
        if (!File.Exists(path))
        {
            return Task.FromResult<Stream?>(null);
        }

        File.SetLastAccessTimeUtc(path, DateTime.UtcNow); // least-recently-used eviction
        return Task.FromResult<Stream?>(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete, 81920, useAsync: true));
    }

    /// <inheritdoc />
    public async Task<(string Sha256, long Size)> ImportAsync(Stream content, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);
        var incoming = Path.Combine(_partial, $"import-{Guid.NewGuid():N}");
        try
        {
            string sha256;
            long size;
            await using (var file = new FileStream(incoming, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            using (var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256))
            {
                var buffer = new byte[81920];
                int read;
                while ((read = await content.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
                {
                    hash.AppendData(buffer, 0, read);
                    await file.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                }

                await file.FlushAsync(cancellationToken).ConfigureAwait(false);
                file.Flush(flushToDisk: true);
                sha256 = Convert.ToHexStringLower(hash.GetHashAndReset());
                size = file.Length;
            }

            Promote(incoming, sha256);
            return (sha256, size);
        }
        finally
        {
            File.Delete(incoming);
        }
    }

    /// <inheritdoc />
    public Task DeleteAsync(string sha256, CancellationToken cancellationToken = default)
    {
        File.Delete(ObjectPath(sha256));
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<string>> ListAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<string>>([.. System.IO.Directory.EnumerateFiles(_objects, "*", SearchOption.AllDirectories).Select(Path.GetFileName).OfType<string>()]);

    /// <summary>Scans directory entries with at most limit retained identities; time is linear in directory size, memory is bounded.</summary>
    public Task<IReadOnlyList<string>> ListCompletedPageAsync(string? afterHash = null, int limit = 100, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1); ArgumentOutOfRangeException.ThrowIfGreaterThan(limit, 1000);
        var page = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var path in System.IO.Directory.EnumerateFiles(_objects, "*", SearchOption.AllDirectories))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var hash = Path.GetFileName(path);
            if (hash.Length != 64 || !hash.All(char.IsAsciiHexDigitLower) || (afterHash is not null && string.CompareOrdinal(hash, afterHash) <= 0)) continue;
            page.Add(hash); if (page.Count > limit) page.Remove(page.Max!);
        }
        return Task.FromResult<IReadOnlyList<string>>(page.ToArray());
    }

    /// <summary>
    /// Removes least-recently-used content until at most <paramref name="maxBytes"/> remain, never content in
    /// <paramref name="keep"/> (named by pending documents or pinned). Returns the bytes removed.
    /// </summary>
    public long Evict(long maxBytes, IReadOnlySet<string> keep)
    {
        ArgumentNullException.ThrowIfNull(keep);
        var files = new DirectoryInfo(_objects).EnumerateFiles("*", SearchOption.AllDirectories).Select(f => (File: f, Length: LengthOf(f))).ToList();
        var total = files.Sum(f => f.Length);
        var removed = 0L;
        foreach (var (file, length) in files.Where(f => !keep.Contains(f.File.Name)).OrderBy(f => f.File.LastAccessTimeUtc))
        {
            if (total - removed <= maxBytes)
            {
                break;
            }

            removed += length;
            file.Delete();
        }

        return removed;
    }

    private void Promote(string verified, string sha256)
    {
        var target = ObjectPath(sha256);
        System.IO.Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        // The staging file is already flushed and hash-verified. Replace in one filesystem rename so a corrupt
        // same-name object can be repaired without a missing-content interval. Existing readers allow delete sharing.
        if (File.Exists(target)) Replace();
        else
        {
            try { File.Move(verified, target); }
            catch (IOException) when (File.Exists(target))
            { Replace(); }
        }
        void Replace()
        {
            // Preserve a physical inventory name for the old inode instead of unlinking reader-held bytes.
            var backup = Path.Combine(_retired, sha256 + "-" + Guid.NewGuid().ToString("N") + ".old");
            File.Replace(verified, target, backup);
            _ = TryReclaim(backup);
        }
    }

    private string ObjectPath(string sha256) => Path.Combine(_objects, Check(sha256)[..2], sha256);

    private string PartialPath(string sha256) => Path.Combine(_partial, Check(sha256) + ".part");

    private static string Check(string sha256) =>
        sha256 is { Length: 64 } && sha256.All(char.IsAsciiHexDigitLower) ? sha256 : throw new ArgumentException("Not a lowercase SHA-256.", nameof(sha256));
}
