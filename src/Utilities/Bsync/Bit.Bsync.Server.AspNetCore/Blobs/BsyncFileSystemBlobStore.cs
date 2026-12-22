using System.Security.Cryptography;
using System.Text;

namespace Bit.Bsync;

/// <summary>
/// Blob storage in a directory: <c>objects/ab/&lt;sha256&gt;</c>, <c>uploads/&lt;upload&gt;.part</c> and, between a verified
/// completion and the access record, <c>uploads/&lt;upload&gt;.done</c>. Lock files (<c>uploads/&lt;upload&gt;.lock</c>, and
/// <c>uploads/object-&lt;sha256&gt;.lock</c> per object) serialize work across the processes sharing the directory.
/// </summary>
public sealed class BsyncFileSystemBlobStore : IBsyncBlobStore
{
    private readonly string _objects;
    private readonly string _uploads;

    /// <summary>Creates the store in <paramref name="directory"/> (created if needed).</summary>
    public BsyncFileSystemBlobStore(string directory)
    {
        ArgumentException.ThrowIfNullOrEmpty(directory);
        _objects = Path.Combine(directory, "objects");
        _uploads = Path.Combine(directory, "uploads");
        Directory.CreateDirectory(_objects);
        Directory.CreateDirectory(_uploads);
    }

    /// <summary>
    /// Serializes work on one upload across threads and processes sharing the directory (B9): an exclusive lock file next
    /// to the partial upload, so no per-upload state accumulates in memory. Lock files are never deleted while in use (that
    /// races on Unix); <see cref="PurgePartialsAsync"/> removes those of abandoned uploads.
    /// </summary>
    private async Task<IAsyncDisposable> LockAsync(string upload, CancellationToken cancellationToken)
    {
        var path = UploadPath(upload, ".lock");
        for (var delay = 5; ; delay = Math.Min(delay * 2, 100))
        {
            try
            {
                return new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.None);
            }
            catch (IOException)
            {
                await Task.Delay(delay, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    /// <summary>A file-name-safe key for one caller scope's upload of a hash (one partial upload per scope and content).</summary>
    /// <exception cref="ArgumentException"><paramref name="sha256"/> is not a lowercase hexadecimal SHA-256.</exception>
    public static string UploadKey(string scope, string sha256) => UploadKeyPrefix(scope) + Hash(sha256);

    /// <summary>How every <see cref="UploadKey"/> of <paramref name="scope"/> starts, and no key of another scope does.</summary>
    public static string UploadKeyPrefix(string scope)
    {
        ArgumentNullException.ThrowIfNull(scope);
        return $"{Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(scope)))[..32]}-";
    }

    /// <summary>The file of a partial upload (for stores that keep only partial uploads here, such as the S3 store).</summary>
    /// <exception cref="ArgumentException"><paramref name="upload"/> is not an upload key (<see cref="UploadKey"/>).</exception>
    public string UploadFile(string upload) => UploadPath(upload, ".part");

    /// <summary>The completion marker of an upload: its verified hash and size, until access is recorded (A13).</summary>
    private string CompletedFile(string upload) => UploadPath(upload, ".done");

    /// <inheritdoc />
    public Task<bool> ExistsAsync(string sha256, CancellationToken cancellationToken = default) => Task.FromResult(File.Exists(ObjectPath(sha256)));

    /// <inheritdoc />
    public Task<Stream?> OpenReadAsync(string sha256, CancellationToken cancellationToken = default) =>
        Task.FromResult<Stream?>(File.Exists(ObjectPath(sha256))
            ? new FileStream(ObjectPath(sha256), FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete, 81920, useAsync: true)
            : null);

    /// <inheritdoc />
    public Task<long> GetReceivedAsync(string upload, CancellationToken cancellationToken = default) =>
        Task.FromResult(new FileInfo(UploadFile(upload)) is { Exists: true } file ? file.Length : 0L);

    /// <inheritdoc />
    /// <remarks>Only an append at offset 0 creates the partial upload's file.</remarks>
    public async Task<long?> AppendAsync(string upload, long offset, Stream content, long limit, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);
        await using var gate = await LockAsync(upload, cancellationToken).ConfigureAwait(false);
        {
            FileStream file;
            try
            {
                // A missing upload holds 0 bytes: an append claiming more must not create it, or a caller could start any
                // number of (empty) partial uploads past the routes' count of new ones, which only offset 0 starts.
                file = new FileStream(UploadFile(upload), offset == 0 ? FileMode.OpenOrCreate : FileMode.Open, FileAccess.Write, FileShare.Read, 81920, useAsync: true);
            }
            catch (FileNotFoundException)
            {
                return null;
            }

            await using var _ = file;
            if (file.Length != offset)
            {
                return null;
            }

            file.Position = offset;
            var buffer = new byte[81920];
            int read;
            try
            {
                // Bytes are kept as they arrive: a request cut off mid-body still leaves a correct prefix to resume from.
                while ((read = await content.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
                {
                    if (file.Length + read > limit)
                    {
                        throw new InvalidDataException("The upload is longer than allowed.");
                    }

                    await file.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                }
            }
            finally
            {
                await file.FlushAsync(CancellationToken.None).ConfigureAwait(false);
                file.Flush(flushToDisk: true);
            }

            return file.Length;
        }
    }

    /// <inheritdoc />
    public Task<bool> CompleteAsync(string upload, string sha256, CancellationToken cancellationToken = default) =>
        CompleteAsync(upload, sha256, publish: null, cancellationToken);

    /// <summary>
    /// <see cref="CompleteAsync(string, string, CancellationToken)"/>, or, with <paramref name="publish"/> (for
    /// <see cref="BsyncStagedBlobStore"/>), under the upload's lock: verifies the partial upload, records the completion,
    /// hands <paramref name="publish"/> a read of the verified bytes that no writer can change, and removes the partial
    /// upload once it returns. When it throws, the partial upload and the completion record stay, so a repeated finish
    /// completes again.
    /// </summary>
    internal async Task<bool> CompleteAsync(string upload, string sha256, Func<string, Stream, CancellationToken, Task>? publish, CancellationToken cancellationToken)
    {
        var target = ObjectPath(sha256);
        await using var gate = await LockAsync(upload, cancellationToken).ConfigureAwait(false);
        {
            var partial = UploadFile(upload);
            if (publish is not null)
            {
                return await PublishAsync(upload, partial, sha256, publish, cancellationToken).ConfigureAwait(false);
            }

            if (!await VerifyAsync(partial, sha256, cancellationToken).ConfigureAwait(false))
            {
                File.Delete(partial);
                return false;
            }

            // Written before the partial goes, so a finish repeated after a fault still knows this upload was verified.
            await WriteCompletionAsync(upload, sha256, new FileInfo(partial).Length, cancellationToken).ConfigureAwait(false);

            // Under the object's lock, which the collector's DeleteStaleAsync takes too: the object cannot go between the
            // check and the refresh. Stored now, also when deduplicated: the collector's grace period then covers this upload
            // until its document is written, however long ago the content was first stored (ListAsync).
            await using (await LockObjectAsync(sha256, cancellationToken).ConfigureAwait(false))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                if (Touch(target))
                {
                    File.Delete(partial); // deduplicated: the content is already stored once
                }
                else
                {
                    File.SetLastWriteTimeUtc(partial, DateTime.UtcNow);
                    File.Move(partial, target);
                }
            }

            return true;
        }
    }

    /// <inheritdoc />
    /// <remarks>Under the object's lock, so a collector's <see cref="DeleteStaleAsync"/> either runs first (and this returns <see langword="false"/>) or sees the new time.</remarks>
    public async Task<bool> TouchAsync(string sha256, CancellationToken cancellationToken = default)
    {
        var target = ObjectPath(sha256);
        await using (await LockObjectAsync(sha256, cancellationToken).ConfigureAwait(false))
        {
            return Touch(target);
        }
    }

    /// <summary>Sets the object's last write time to now; <see langword="false"/> when it does not exist.</summary>
    private static bool Touch(string target)
    {
        try
        {
            File.SetLastWriteTimeUtc(target, DateTime.UtcNow);
            return true;
        }
        catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException)
        {
            return false;
        }
    }

    /// <summary>
    /// The lock of one object, shared by <see cref="CompleteAsync(string, string, CancellationToken)"/>, <see cref="TouchAsync"/>
    /// and <see cref="DeleteStaleAsync"/> across threads and processes, so the collector never deletes content stored again
    /// after it listed it. A lock file next to the uploads' (<c>object-&lt;sha256&gt;.lock</c>), which no upload key can name.
    /// </summary>
    internal Task<IAsyncDisposable> LockObjectAsync(string sha256, CancellationToken cancellationToken) =>
        LockAsync("object-" + Hash(sha256), cancellationToken);

    /// <summary>Verifies the partial upload from one read that excludes writers, records the completion and publishes it.</summary>
    private async Task<bool> PublishAsync(string upload, string partial, string sha256, Func<string, Stream, CancellationToken, Task> publish, CancellationToken cancellationToken)
    {
        if (!File.Exists(partial))
        {
            return false;
        }

        var verified = false;
        await using (var file = new FileStream(partial, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true))
        {
            if (string.Equals(Convert.ToHexStringLower(await SHA256.HashDataAsync(file, cancellationToken).ConfigureAwait(false)), sha256, StringComparison.Ordinal))
            {
                verified = true;
                await WriteCompletionAsync(upload, sha256, file.Length, cancellationToken).ConfigureAwait(false);
                file.Position = 0;
                await publish(sha256, file, cancellationToken).ConfigureAwait(false);
            }
        }

        File.Delete(partial); // published, or discarded on a mismatch
        return verified;
    }

    /// <summary>Records that <paramref name="upload"/> was verified as <paramref name="sha256"/> of <paramref name="size"/> bytes (A13).</summary>
    private async Task WriteCompletionAsync(string upload, string sha256, long size, CancellationToken cancellationToken)
    {
        var marker = CompletedFile(upload);
        await File.WriteAllTextAsync(marker + ".tmp", $"{sha256}\n{size.ToString(System.Globalization.CultureInfo.InvariantCulture)}", cancellationToken).ConfigureAwait(false);
        File.Move(marker + ".tmp", marker, overwrite: true);
    }

    /// <inheritdoc />
    public async Task<long?> GetCompletedSizeAsync(string upload, string sha256, CancellationToken cancellationToken = default) =>
        File.Exists(ObjectPath(sha256)) ? await ReadCompletionAsync(upload, sha256, cancellationToken).ConfigureAwait(false) : null;

    /// <summary>The size a completion of <paramref name="upload"/> as <paramref name="sha256"/> recorded, wherever its object went.</summary>
    internal async Task<long?> ReadCompletionAsync(string upload, string sha256, CancellationToken cancellationToken)
    {
        Hash(sha256);
        var marker = CompletedFile(upload);
        if (!File.Exists(marker))
        {
            return null;
        }

        var lines = (await File.ReadAllTextAsync(marker, cancellationToken).ConfigureAwait(false)).Split('\n');
        return lines.Length == 2 && string.Equals(lines[0], sha256, StringComparison.Ordinal)
            && long.TryParse(lines[1], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var size)
            ? size
            : null;
    }

    /// <inheritdoc />
    public Task ForgetCompletedAsync(string upload, CancellationToken cancellationToken = default)
    {
        File.Delete(CompletedFile(upload));
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    /// <remarks>An object's time is when an upload of it last completed (its last write time).</remarks>
    public async IAsyncEnumerable<(string Sha256, DateTimeOffset Stored)> ListAsync([System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        foreach (var path in Directory.EnumerateFiles(_objects, "*", SearchOption.AllDirectories))
        {
            cancellationToken.ThrowIfCancellationRequested();
            yield return (Path.GetFileName(path), new DateTimeOffset(File.GetLastWriteTimeUtc(path), TimeSpan.Zero));
        }

        await Task.CompletedTask.ConfigureAwait(false);
    }

    /// <inheritdoc />
    public Task DeleteAsync(string sha256, CancellationToken cancellationToken = default)
    {
        File.Delete(ObjectPath(sha256));
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    /// <remarks>Checks the object's time and deletes it under the object's lock, which completions and <see cref="TouchAsync"/> take too.</remarks>
    public async Task<bool> DeleteStaleAsync(string sha256, DateTimeOffset storedBefore, CancellationToken cancellationToken = default)
    {
        var target = new FileInfo(ObjectPath(sha256));
        await using (await LockObjectAsync(sha256, cancellationToken).ConfigureAwait(false))
        {
            target.Refresh();
            if (!target.Exists || target.LastWriteTimeUtc >= storedBefore.UtcDateTime)
            {
                return false;
            }

            target.Delete();
            return true;
        }
    }

    /// <inheritdoc />
    public Task<int> PurgePartialsAsync(DateTimeOffset before, CancellationToken cancellationToken = default)
    {
        var removed = 0;
        foreach (var file in new DirectoryInfo(_uploads).EnumerateFiles("*.part"))
        {
            if (file.LastWriteTimeUtc < before.UtcDateTime)
            {
                file.Delete();
                removed++;
            }
        }

        foreach (var file in new DirectoryInfo(_uploads).EnumerateFiles("*.lock"))
        {
            if (file.LastWriteTimeUtc < before.UtcDateTime && !File.Exists(Path.ChangeExtension(file.FullName, ".part")))
            {
                try
                {
                    file.Delete();
                }
                catch (IOException)
                {
                    // Held by a live request.
                }
            }
        }

        foreach (var file in new DirectoryInfo(_uploads).EnumerateFiles("*.done*"))
        {
            if (file.LastWriteTimeUtc < before.UtcDateTime)
            {
                file.Delete();
            }
        }

        return Task.FromResult(removed);
    }

    /// <inheritdoc />
    /// <remarks>Under the upload's lock, so an append in progress finishes first.</remarks>
    public async Task DiscardPartialAsync(string upload, CancellationToken cancellationToken = default)
    {
        var partial = UploadFile(upload);
        await using (await LockAsync(upload, cancellationToken).ConfigureAwait(false))
        {
            File.Delete(partial);
        }
    }

    /// <inheritdoc />
    /// <remarks>Lists the scope's partial upload files (<c>uploads/&lt;prefix&gt;*.part</c>).</remarks>
    public Task<(int Count, long Bytes)?> GetPartialUsageAsync(string scope, CancellationToken cancellationToken = default)
    {
        var prefix = UploadKeyPrefix(scope);
        var count = 0;
        var bytes = 0L;
        foreach (var file in new DirectoryInfo(_uploads).EnumerateFiles(prefix + "*"))
        {
            cancellationToken.ThrowIfCancellationRequested();
            // The length is the one the listing read; a partial completed or discarded meanwhile still counts this once.
            if (file.Name.StartsWith(prefix, StringComparison.Ordinal) && file.Name.EndsWith(".part", StringComparison.Ordinal))
            {
                bytes += file.Length;
                count++;
            }
        }

        return Task.FromResult<(int Count, long Bytes)?>((count, bytes));
    }

    /// <summary>Whether the file at <paramref name="path"/> hashes to <paramref name="sha256"/>.</summary>
    public static async Task<bool> VerifyAsync(string path, string sha256, CancellationToken cancellationToken = default)
    {
        if (!File.Exists(path))
        {
            return false;
        }

        await using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);
        return string.Equals(Convert.ToHexStringLower(await SHA256.HashDataAsync(file, cancellationToken).ConfigureAwait(false)), sha256, StringComparison.Ordinal);
    }

    private string ObjectPath(string sha256)
    {
        var hash = Hash(sha256);
        return Contained(_objects, Path.Combine(_objects, hash[..2], hash));
    }

    private string UploadPath(string upload, string extension) => Contained(_uploads, Path.Combine(_uploads, UploadName(upload) + extension));

    /// <summary>
    /// A content hash names files, so only the 64 lowercase hexadecimal digits of a SHA-256 are accepted: no separators,
    /// dots or drive letters can reach a path (the routes pass the hash from the URL, where <c>%5C</c> decodes to a
    /// backslash).
    /// </summary>
    internal static string Hash(string sha256)
    {
        ArgumentNullException.ThrowIfNull(sha256);
        if (sha256.Length != 64 || !sha256.All(char.IsAsciiHexDigitLower))
        {
            throw new ArgumentException("Expected a lowercase hexadecimal SHA-256.", nameof(sha256));
        }

        return sha256;
    }

    /// <summary>An upload key is a file name of letters, digits, '-' and '_' (see <see cref="UploadKey"/>).</summary>
    private static string UploadName(string upload)
    {
        ArgumentNullException.ThrowIfNull(upload);
        if (upload.Length is 0 or > 200 || !upload.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_'))
        {
            throw new ArgumentException("Expected an upload key.", nameof(upload));
        }

        return upload;
    }

    /// <summary>Refuses a path that would leave <paramref name="root"/> (a second guard after the name checks).</summary>
    private static string Contained(string root, string path)
    {
        var full = Path.GetFullPath(path);
        var prefix = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root)) + Path.DirectorySeparatorChar;
        if (!full.StartsWith(prefix, StringComparison.Ordinal))
        {
            throw new ArgumentException("The blob path leaves the store's directory.", nameof(path));
        }

        return full;
    }
}
