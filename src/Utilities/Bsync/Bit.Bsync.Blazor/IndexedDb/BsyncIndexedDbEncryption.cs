using Microsoft.JSInterop;

namespace Bit.Bsync;

/// <summary>Key management for encrypted IndexedDB replicas (ADR-016).</summary>
public static class BsyncIndexedDbEncryption
{
    /// <summary>
    /// Re-encrypts every document of the database <paramref name="databaseName"/> from <paramref name="currentKey"/> to
    /// <paramref name="newKey"/> (A15), page by page, then makes <paramref name="newKey"/> the only key that opens it.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Interrupted (tab closed, crash), the database refuses normal opens until this method runs again with the same two
    /// keys; it then continues where it stopped. Keep both keys until it returned.
    /// </para>
    /// <para>
    /// Stores opened before the rotation can still read values not yet re-encrypted, but their writes are refused with
    /// <see cref="BsyncLocalStoreUnavailableException"/> (reason <c>key</c>); reopen them with the new key. A replica still
    /// holding plain values is fully encrypted with the current key first.
    /// </para>
    /// </remarks>
    /// <returns>How many records were re-encrypted by this call.</returns>
    /// <exception cref="BsyncLocalStoreUnavailableException">
    /// Reason <c>key</c>: <paramref name="currentKey"/> does not open the database, another rotation to a different key is
    /// unfinished, or the database is not encrypted.
    /// </exception>
    public static Task<int> RotateKeyAsync(IJSRuntime js, string databaseName, byte[] currentKey, byte[] newKey, CancellationToken cancellationToken = default) =>
        RotateKeyAsync(js, databaseName, currentKey, newKey, TimeSpan.FromSeconds(10), stopAfterRecords: -1, cancellationToken);

    /// <summary>The rotation with a blocked timeout and a stop point for tests (a negative value never stops).</summary>
    internal static async Task<int> RotateKeyAsync(IJSRuntime js, string databaseName, byte[] currentKey, byte[] newKey, TimeSpan blockedTimeout,
        int stopAfterRecords, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(js);
        ArgumentException.ThrowIfNullOrWhiteSpace(databaseName);
        ArgumentNullException.ThrowIfNull(currentKey);
        ArgumentNullException.ThrowIfNull(newKey);
        if (currentKey.Length != 32 || newKey.Length != 32)
        {
            throw new ArgumentException("An encryption key is 32 bytes (256 bits).");
        }

        if (currentKey.AsSpan().SequenceEqual(newKey))
        {
            throw new ArgumentException("The new key must differ from the current one.", nameof(newKey));
        }

        var module = await BsyncIndexedDbLocalStore<Placeholder>.ImportAsync(js, cancellationToken).ConfigureAwait(false);
        return await BsyncIndexedDbLocalStore<Placeholder>.Call(() => module.InvokeAsync<int>(
            "rotateKey", cancellationToken, databaseName, (int)blockedTimeout.TotalMilliseconds,
            Convert.ToBase64String(currentKey), Convert.ToBase64String(newKey), stopAfterRecords)).ConfigureAwait(false);
    }

    private sealed class Placeholder : IBsyncEntity
    {
        public string Id { get; set; } = string.Empty;

        public BsyncHlcTimestamp UpdatedAt { get; set; }

        public bool Deleted { get; set; }
    }
}
