using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Microsoft.JSInterop;

namespace Bit.Bsync;

/// <summary>
/// The browser origin's storage (<c>navigator.storage</c>), whatever keeps the replicas in it (IndexedDB, OPFS): its
/// estimate, and its protection from eviction under storage pressure. <see cref="BitBsyncBlazor.UseBrowserPersistence"/>
/// reports both in <see cref="BsyncStatus"/>; call these to ask at a moment of the application's choosing.
/// </summary>
public static class BsyncBrowserStorage
{
    // What System.Text.Json needs of a JS interop result type, as JSInterop's InvokeAsync declares.
    private const DynamicallyAccessedMemberTypes JsonSerialized =
        DynamicallyAccessedMemberTypes.PublicConstructors | DynamicallyAccessedMemberTypes.PublicFields | DynamicallyAccessedMemberTypes.PublicProperties;

    /// <summary>
    /// The browser's estimate of the origin's storage use and quota (<c>navigator.storage.estimate()</c>, E3), or
    /// <see langword="null"/> where the browser does not offer one. Approximate; never a promise that a write fits.
    /// </summary>
    public static async Task<BsyncStorageEstimate?> EstimateAsync(IJSRuntime js, CancellationToken cancellationToken = default)
    {
        // [usage, quota] as safe integers, -1 where unavailable. Read as a JsonElement: a Native AOT app cannot build
        // System.Text.Json's converter for long[] by reflection.
        var values = await InvokeAsync<JsonElement>(js, "estimate", cancellationToken).ConfigureAwait(false);
        return (values[0].GetInt64(), values[1].GetInt64()) is (>= 0 and var usage, >= 0 and var quota) ? new BsyncStorageEstimate(usage, quota) : null;
    }

    /// <summary>
    /// Whether the browser already protects the origin's storage from eviction (<c>navigator.storage.persisted()</c>).
    /// Never prompts the user.
    /// </summary>
    public static Task<bool> IsPersistedAsync(IJSRuntime js, CancellationToken cancellationToken = default) =>
        InvokeAsync<bool>(js, "persisted", cancellationToken);

    /// <summary>
    /// Asks the browser to protect the origin's storage from eviction (<c>navigator.storage.persist()</c>) and returns
    /// whether it does. Browsers may refuse, grant only to installed or often used sites, or prompt the user (Firefox does),
    /// so the task may not complete until the user answers: do not await it on a startup path.
    /// </summary>
    public static Task<bool> RequestPersistenceAsync(IJSRuntime js, CancellationToken cancellationToken = default) =>
        InvokeAsync<bool>(js, "requestPersistence", cancellationToken);

    private static async Task<T> InvokeAsync<[DynamicallyAccessedMembers(JsonSerialized)] T>(IJSRuntime js, string function, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(js);
        var module = await BsyncBrowserModule.Call(() => BsyncBrowserModule.ImportAsync(js, cancellationToken)).ConfigureAwait(false);
        try
        {
            return await BsyncBrowserModule.Call(() => module.InvokeAsync<T>(function, cancellationToken)).ConfigureAwait(false);
        }
        finally
        {
            await module.DisposeAsync().ConfigureAwait(false);
        }
    }
}
