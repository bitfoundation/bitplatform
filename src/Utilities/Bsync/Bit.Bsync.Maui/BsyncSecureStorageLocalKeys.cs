using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Bit.Bsync;

/// <summary>
/// Local encryption keys kept in the platform's secure storage (E4): Keychain on iOS and Mac Catalyst, the Android
/// Keystore-backed preferences on Android. Pass the store's accessors, for example
/// <c>new BsyncSecureStorageLocalKeys(SecureStorage.Default.GetAsync, SecureStorage.Default.SetAsync)</c> in a .NET MAUI app.
/// </summary>
/// <remarks>
/// Reading never creates a key: a key that cannot be read (absent, malformed, or the device is locked and the store refuses)
/// is reported unavailable, so opening an encrypted replica defers (<see cref="BsyncReplicaKeyUnavailableException"/>,
/// background work outcome <c>KeyUnavailable</c>) instead of starting over with a new key. Provision keys with
/// <see cref="ProvisionAsync"/> in the foreground, under the application's account-setup lock. Platform messages are never
/// logged: they may contain sensitive context.
/// </remarks>
/// <param name="get">Reads a stored value by name, or returns <see langword="null"/>.</param>
/// <param name="set">Stores a value by name; required only for <see cref="ProvisionAsync"/>.</param>
public sealed class BsyncSecureStorageLocalKeys(Func<string, Task<string?>> get, Func<string, string, Task>? set = null) : IBsyncLocalKeyProvider
{
    /// <summary>The secure-storage name of <paramref name="reference"/>'s key: account, hashed key id and version.</summary>
    public static string StorageName(BsyncLocalKeyReference reference)
    {
        ArgumentNullException.ThrowIfNull(reference);
        return "bsync.local-key." + reference.Account.StorageKey + "." +
            Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(reference.KeyId))) + "." +
            reference.Version.ToString(CultureInfo.InvariantCulture);
    }

    /// <inheritdoc />
    public async ValueTask<BsyncLocalKeyAccess> AcquireAsync(BsyncLocalKeyReference reference, CancellationToken cancellationToken = default)
    {
        var name = StorageName(reference);
        cancellationToken.ThrowIfCancellationRequested();
        byte[]? key = null;
        try
        {
            var encoded = await get(name).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            if (encoded is null)
            {
                return BsyncLocalKeyAccess.Unavailable(reference);
            }

            key = Convert.FromBase64String(encoded);
            return key.Length == 32 ? BsyncLocalKeyAccess.Available(reference, key) : BsyncLocalKeyAccess.Unavailable(reference);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            // Unsupported storage, a locked device or a malformed value: unavailable, never repaired destructively.
            return BsyncLocalKeyAccess.Unavailable(reference);
        }
        finally
        {
            if (key is not null)
            {
                CryptographicOperations.ZeroMemory(key);
            }
        }
    }

    /// <summary>
    /// Creates and stores a new random 256-bit key for <paramref name="reference"/> unless one is stored. Returns
    /// <see langword="true"/> when it created one. Call in the foreground before the first encrypted open.
    /// </summary>
    public async Task<bool> ProvisionAsync(BsyncLocalKeyReference reference, CancellationToken cancellationToken = default)
    {
        if (set is null)
        {
            throw new InvalidOperationException("Pass a setter to provision keys.");
        }

        var name = StorageName(reference);
        cancellationToken.ThrowIfCancellationRequested();
        if (await get(name).ConfigureAwait(false) is not null)
        {
            return false;
        }

        var key = RandomNumberGenerator.GetBytes(32);
        try
        {
            await set(name, Convert.ToBase64String(key)).ConfigureAwait(false);
            return true;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
        }
    }
}
