namespace Bit.Bsync;

/// <summary>Native account lifetime exclusion through shared/exclusive file handles. Lock files are never deleted.</summary>
public sealed class BsyncFileAccountResourceLock : IBsyncAccountResourceLock
{
    private readonly string _directory;

    /// <summary>Uses a shared lock directory outside every account's deletable files.</summary>
    public BsyncFileAccountResourceLock(string directory)
    {
        _directory = Path.GetFullPath(directory);
        Directory.CreateDirectory(_directory);
    }

    /// <inheritdoc />
    public ValueTask<IAsyncDisposable?> TryAcquireAsync(BsyncAccountScope account, bool exclusive, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(account);
        cancellationToken.ThrowIfCancellationRequested();
        var path = Path.Combine(_directory, account.StorageKey + ".account-lock");
        try
        {
            // The stable file is only bootstrapped, never replaced/unlinked. A competing exclusive holder refuses this
            // initialization too. Once present, shared acquisitions need only read access to the existing file.
            if (!File.Exists(path))
                using (new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.ReadWrite)) { }
            return ValueTask.FromResult<IAsyncDisposable?>(new FileStream(path, FileMode.Open,
                exclusive ? FileAccess.ReadWrite : FileAccess.Read, exclusive ? FileShare.None : FileShare.Read));
        }
        // Lock held elsewhere: Windows sharing/lock violation (32, 33); EWOULDBLOCK is 11 on Linux and Android, 35 on Apple
        // platforms (B10, not yet verified on a device).
        catch (IOException error) when ((error.HResult & 0xffff) is 32 or 33 or 11 or 35)
        { return ValueTask.FromResult<IAsyncDisposable?>(null); }
    }
}
