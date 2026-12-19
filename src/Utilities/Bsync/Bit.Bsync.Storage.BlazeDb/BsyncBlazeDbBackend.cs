namespace Bit.Bsync;

/// <summary>Where <see cref="BitBsyncStorageBlazeDb.UseBlazeDb"/> keeps each account's BlazeDb database.</summary>
public enum BsyncBlazeDbBackend
{
    /// <summary>
    /// In the browser, OPFS where it can be written and IndexedDB where it cannot (Firefox private windows, Safari before
    /// 26), as BlazeDb's <c>IsOpfsAvailableAsync</c> decides; elsewhere (Blazor Hybrid, desktop, console), files under
    /// <see cref="BsyncBlazeDbOptions.Directory"/>. Default.
    /// </summary>
    Default = 0,

    /// <summary>The browser's Origin Private File System (<c>BlazeDbOpfsStorage</c>). Browser only.</summary>
    Opfs = 1,

    /// <summary>The browser's IndexedDB (<c>BlazeDbIndexedDbStorage</c>). Browser only.</summary>
    IndexedDb = 2,

    /// <summary>Files under <see cref="BsyncBlazeDbOptions.Directory"/> (<c>BlazeDbFileStorage</c>), one folder per account.</summary>
    File = 3,

    /// <summary>
    /// Memory only (<c>BlazeDbInMemoryStorage</c>), kept for the lifetime of the service provider: for tests and demos.
    /// Pending changes are lost when the process ends.
    /// </summary>
    InMemory = 4,
}
