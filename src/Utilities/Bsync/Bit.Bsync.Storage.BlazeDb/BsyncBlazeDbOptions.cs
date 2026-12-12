namespace Bit.Bsync;

/// <summary>Options of <see cref="BitBsyncStorageBlazeDb.UseBlazeDb"/>.</summary>
public sealed class BsyncBlazeDbOptions
{
    /// <summary>Where the databases live. Default <see cref="BsyncBlazeDbBackend.Default"/>: OPFS (or IndexedDB) in the browser, files elsewhere.</summary>
    public BsyncBlazeDbBackend Backend { get; set; }

    /// <summary>
    /// The folder the <see cref="BsyncBlazeDbBackend.File"/> backend keeps one sub-folder per account in
    /// (<c>bsync-blazedb-{account}</c>; accounts that are not plain file names are hashed), for example
    /// <c>FileSystem.AppDataDirectory</c> on MAUI. Required outside the browser unless <see cref="Backend"/> is
    /// <see cref="BsyncBlazeDbBackend.InMemory"/>.
    /// </summary>
    public string? Directory { get; set; }

    /// <summary>
    /// Returns the account's 32-byte key to encrypt its database at rest with AES-GCM (BlazeDb's
    /// <c>BlazeDbEncryptedStorage</c>: WebCrypto in the browser, <c>AesGcm</c> elsewhere), or <see langword="null"/> for none.
    /// Supply it from somewhere the device does not keep next to the data (for example fetched from your server after
    /// sign-in, or the platform's secure storage). A database is created encrypted or plain and stays so: opening it with
    /// another key, or without one, fails with <see cref="BsyncLocalStoreUnavailableException"/> (<c>error</c>).
    /// </summary>
    public Func<IServiceProvider, string, CancellationToken, Task<byte[]?>>? EncryptionKey { get; set; }

    /// <summary>When a write is acknowledged. Default <see cref="BsyncBlazeDbDurability.Flushed"/>.</summary>
    public BsyncBlazeDbDurability Durability { get; set; }

    /// <summary>
    /// How long opening an account's replica waits for another tab (or process) to let go of its database, which BlazeDb
    /// lets one writer hold at a time, before it fails with <see cref="BsyncLocalStoreUnavailableException"/>
    /// (<c>blocked</c>). Covers a reload, where the old page still holds the lock for a moment. Default 5 seconds.
    /// </summary>
    public TimeSpan LockTimeout { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>How often BlazeDb's background flusher runs (<c>BlazeDbDatabaseOptions.FlushInterval</c>). Default 100 ms.</summary>
    public TimeSpan FlushInterval { get; set; } = TimeSpan.FromMilliseconds(100);
}
