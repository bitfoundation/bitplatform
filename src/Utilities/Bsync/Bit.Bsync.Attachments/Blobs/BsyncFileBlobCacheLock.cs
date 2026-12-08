namespace Bit.Bsync;

/// <summary>Native exclusive file locks. Stable cache lock files remain; unique lifetime lock files use delete-on-close.</summary>
public sealed class BsyncFileBlobCacheLock : IBsyncBlobCacheLock
{
    private readonly string _directory;
    /// <summary>Uses a dedicated lock directory shared by all users of this account's cache.</summary>
    public BsyncFileBlobCacheLock(string directory)
    {
        _directory = Path.GetFullPath(directory);
        Directory.CreateDirectory(_directory);
    }
    /// <inheritdoc />
    public async ValueTask<IAsyncDisposable> AcquireAsync(string name, CancellationToken cancellationToken = default)
    {
        ValidateName(name);
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (await TryAcquireAsync(name, cancellationToken).ConfigureAwait(false) is { } held) return held;
            await Task.Delay(25, cancellationToken).ConfigureAwait(false);
        }
    }
    /// <inheritdoc />
    public ValueTask<IAsyncDisposable?> TryAcquireAsync(string name, CancellationToken cancellationToken = default)
    {
        ValidateName(name); cancellationToken.ThrowIfCancellationRequested();
        try
        {
            return ValueTask.FromResult<IAsyncDisposable?>(new FileStream(Path.Combine(_directory, name + ".lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None,
            4096, name.StartsWith("lifetime-", StringComparison.Ordinal) ? FileOptions.DeleteOnClose : FileOptions.None));
        }
        // Lock held elsewhere: Windows sharing/lock violation (32, 33); EWOULDBLOCK is 11 on Linux and Android, 35 on Apple
        // platforms (B10, not yet verified on a device).
        catch (IOException error) when ((error.HResult & 0xffff) is 32 or 33 or 11 or 35)
        { return ValueTask.FromResult<IAsyncDisposable?>(null); }
    }
    /// <summary>Validates a portable lock name.</summary>
    public static void ValidateName(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (name == "metadata") return;
        if (name.StartsWith("lifetime-", StringComparison.Ordinal)) name = name[9..];
        if (name.Length != 64 || name.Any(c => !(c is >= '0' and <= '9' or >= 'a' and <= 'f')))
            throw new ArgumentException("Expected metadata, a lowercase SHA-256 or a unique lifetime token.", nameof(name));
    }
}
