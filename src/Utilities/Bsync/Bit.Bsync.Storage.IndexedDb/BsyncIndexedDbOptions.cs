namespace Bit.Bsync;

/// <summary>Options of <see cref="BitBsyncStorageIndexedDb.UseIndexedDb"/>.</summary>
public sealed class BsyncIndexedDbOptions
{
    /// <summary>
    /// Returns the account's 32-byte key to encrypt its replica at rest (ADR-016), or <see langword="null"/> for none. Supply
    /// it from somewhere the browser profile does not keep it (for example fetched from your server after sign-in). A plain
    /// replica opened with a key is sealed in place first; from then on it refuses plain values and opens only with the key.
    /// </summary>
    public Func<IServiceProvider, string, CancellationToken, Task<byte[]?>>? EncryptionKey { get; set; }

    /// <summary>
    /// Adds <see cref="BitBsyncBlazor.UseBrowserTabCoordination"/>: one tab replicates each replica, holding a Web Locks
    /// lease, and the tabs share changes over a BroadcastChannel. Every tab opens an IndexedDB replica, so without it every
    /// tab replicates (correct, but more traffic). Default <see langword="true"/>.
    /// </summary>
    public bool TabCoordination { get; set; } = true;

    /// <summary>
    /// Adds <see cref="BitBsyncBlazor.UseBrowserLifecycle"/>: a sync when the network returns or the tab is shown again.
    /// Default <see langword="true"/>.
    /// </summary>
    public bool Lifecycle { get; set; } = true;

    /// <summary>
    /// Which <see cref="BitBsyncBlazor.UseBrowserPersistence"/> is added: <see langword="true"/> asks the browser for
    /// persistent storage (<c>navigator.storage.persist()</c>) when a replica opens, and again later after a refusal;
    /// <see langword="false"/> only reports whether it is persistent, since Firefox may show the user a prompt for it, and
    /// leaves asking to the application (<see cref="BsyncBrowserStorage.RequestPersistenceAsync"/>). The storage estimate is
    /// reported either way. Default <see langword="true"/>.
    /// </summary>
    public bool RequestPersistence { get; set; } = true;
}
