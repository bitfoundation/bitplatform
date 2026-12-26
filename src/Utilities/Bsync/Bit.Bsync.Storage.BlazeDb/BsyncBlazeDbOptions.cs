namespace Bit.Bsync;

/// <summary>Options of <see cref="BitBsyncStorageBlazeDb.UseBlazeDb"/>.</summary>
public sealed class BsyncBlazeDbOptions
{
    /// <summary>Where the databases live. Default <see cref="BsyncBlazeDbBackend.Default"/>: OPFS (or IndexedDB) in the browser, files elsewhere.</summary>
    public BsyncBlazeDbBackend Backend { get; set; }

    /// <summary>
    /// The folder the <see cref="BsyncBlazeDbBackend.File"/> backend keeps one sub-folder per account in
    /// (<c>bsync-blazedb-{account}</c>; accounts that are not plain lowercase file names are hashed), for example
    /// <c>FileSystem.AppDataDirectory</c> on MAUI. Required outside the browser unless <see cref="Backend"/> is
    /// <see cref="BsyncBlazeDbBackend.InMemory"/>.
    /// </summary>
    public string? Directory { get; set; }

    /// <summary>
    /// Returns the account's 32-byte key to encrypt its database at rest with AES-GCM (BlazeDb's
    /// <c>BlazeDbEncryptedStorage</c>: WebCrypto in the browser, <c>AesGcm</c> elsewhere), or <see langword="null"/> for none.
    /// Supply it from somewhere the device does not keep next to the data (for example fetched from your server after
    /// sign-in, derived from a passkey, or the platform's secure storage).
    /// </summary>
    /// <remarks>
    /// <para>
    /// It is called each time the account's database opens, which any operation on a collection may cause, including the
    /// first render. So do not prompt the user in it: when the key is not at hand, throw
    /// <see cref="BsyncReplicaKeyUnavailableException"/> with <c>locked: true</c>. The session then reports
    /// <see cref="BsyncState.Locked"/>; show a button that unlocks the key and uses the collection again. Throw it with
    /// <c>locked: false</c> when the key is gone for good; <see cref="BsyncCoordinator.DeleteReplicasAsync"/> deletes the
    /// database without a key, and the next open downloads the data again. That needs the names of the collections the database
    /// holds, which are kept beside it unencrypted: one that also holds a collection the application no longer registers, or
    /// that was not opened since Bsync keeps those names, is not deleted without its key.
    /// </para>
    /// <para>
    /// A plain database opened with a key is encrypted in place first; from then on it opens only with that key. Another key,
    /// or none, fails with <see cref="BsyncLocalStoreUnavailableException"/> (<c>key</c>), and a damaged database with
    /// <c>error</c>. Change the key with <see cref="BitBsyncStorageBlazeDb.RotateBlazeDbKeyAsync"/>.
    /// </para>
    /// </remarks>
    public Func<IServiceProvider, string, CancellationToken, Task<byte[]?>>? EncryptionKey { get; set; }

    /// <summary>When a write is acknowledged. Default <see cref="BsyncBlazeDbDurability.Flushed"/>.</summary>
    public BsyncBlazeDbDurability Durability { get; set; }

    /// <summary>
    /// How long opening an account's replica waits for another tab (or process) to let go of its database, which BlazeDb
    /// lets one writer hold at a time, before it fails with <see cref="BsyncLocalStoreUnavailableException"/>
    /// (<c>blocked</c>). Covers a reload, where the old page still holds the lock for a moment. Default 5 seconds.
    /// </summary>
    public TimeSpan LockTimeout { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>
    /// In the browser, asks for persistent storage (<c>navigator.storage.persist()</c>) when a replica opens, and again later
    /// after a refusal, and reports the answer in <see cref="BsyncStatus.PersistentStorage"/>. Firefox may show the user a
    /// prompt for it; turn it off to ask at a moment of the application's choosing instead. The storage estimate is reported
    /// either way. Default <see langword="true"/>.
    /// </summary>
    public bool RequestPersistence { get; set; } = true;

    /// <summary>How often BlazeDb's background flusher runs (<c>BlazeDbDatabaseOptions.FlushInterval</c>). Default 100 ms.</summary>
    public TimeSpan FlushInterval { get; set; } = TimeSpan.FromMilliseconds(100);

    /// <summary>
    /// In the browser, lets every tab of the application use the account's replica at once. The tab holding BlazeDb's
    /// writer lock replicates and writes the database; every other tab reads a read-only replica of it, reloaded when the
    /// writer changes it, and sends its writes to the writer, which applies one only if the rows it read are unchanged (a
    /// write that lost such a race runs again), so writes stay atomic and isolated across tabs. When the writer tab closes,
    /// another tab takes the lock over within <c>FollowerRefresh</c>. Writes are always flushed before they are acknowledged.
    /// A follower runs its write on its own replica in a speculative BlazeDb transaction that is always rolled back, and
    /// catches up by replaying only the log records the writer appended (the whole replica is read again only after the
    /// writer checkpoints), so neither costs a copy of the database; every tab does hold its own copy of the replica in
    /// memory, so this suits the replicas of one user's application. Off by default: one tab holds the replica at a time and
    /// another gets <c>blocked</c>.
    /// </summary>
    public bool MultiTab { get; set; }

    /// <summary>
    /// With <see cref="MultiTab"/>, lets a tab that opens the account's database get its key from a tab that has it open, so
    /// a key the user must unlock (a passkey, a password) is asked for once, not in every tab. <see cref="EncryptionKey"/> is
    /// called when no other tab has the database open, or the one that has does not answer within
    /// <see cref="LockTimeout"/>; it alone gives the key a new database, or a plain one, is encrypted with. A key that came
    /// from another tab is handed to <see cref="EncryptionKeyReceived"/>. The key crosses the tabs' <c>BroadcastChannel</c>, which any script of
    /// the application's origin can listen to while a tab opens; such a script could read the open database too. Locking one
    /// tab does not lock the account while another tab has it open. Off by default.
    /// </summary>
    public bool ShareEncryptionKey { get; set; }

    /// <summary>
    /// With <see cref="ShareEncryptionKey"/>, called with the account and a copy of the key when this tab opened the
    /// account's database with the key another tab gave it, so the application has it for what else it encrypts with it
    /// (its attachments, say) without asking the user. Forget it together with the application's own copy when it locks.
    /// </summary>
    public Action<IServiceProvider, string, byte[]>? EncryptionKeyReceived { get; set; }

    /// <summary>Tests: where multi-tab mode gets storage and the channel between tabs, instead of the browser's.</summary>
    internal IBsyncBlazeDbTabEnvironment? TabEnvironment { get; set; }
}
