using System.Security.Cryptography;
using Bit.BlazeDb;

namespace Bit.Bsync;

/// <summary>
/// The encryption state of an account's BlazeDb database: a check value sealed with its key, which tells a wrong key from a
/// damaged file, and the change of a database from plain to encrypted, or from one key to another, in place.
/// </summary>
/// <remarks>
/// <para>
/// The check (<see cref="CheckFile"/>) is a file of its own beside BlazeDb's, sealed like them. A database written before
/// there was a check gets one the next time its writer opens it.
/// </para>
/// <para>
/// A key change never leaves a database half in one key: every file is first written with the new key beside the ones in use
/// (<see cref="StagedPrefix"/>), then one atomic write (<see cref="StateFile"/>) decides that the new ones count, and only
/// then do they take the place of the old ones. A change interrupted before that write is dropped by the next writer, one
/// interrupted after it is completed by the next writer, which needs no key for that. The state is overwritten before it is
/// deleted, so a power loss that brings a deleted file back cannot repeat the copy over newer data.
/// </para>
/// <para>
/// Completing a change needs no more room than staging it did, so a full device never holds a database neither key opens: the
/// old files are deleted first, and each staged one as soon as it is in place.
/// </para>
/// </remarks>
internal static class BsyncBlazeDbEncryption
{
    internal const string CheckFile = "bsync-key.blz";
    internal const string StateFile = "bsync-rekey.blz";
    internal const string StagedPrefix = "bsync-staged-";

    private const string ManifestFile = "manifest.blz";
    private static readonly byte[] CheckValue = "bsync-key-check"u8.ToArray();
    private static readonly byte[] Committed = "committed"u8.ToArray();
    private static readonly byte[] Done = "done"u8.ToArray();

    /// <summary>Wraps <paramref name="inner"/>, which the result owns, in BlazeDb's encryption with <paramref name="key"/>.</summary>
    public static async Task<IBlazeDbStorage> SealAsync(IBlazeDbStorage inner, byte[] key)
    {
        IBlazeDbAeadCipher cipher = OperatingSystem.IsBrowser()
            ? await BlazeDbWebCryptoCipher.CreateAsync(key).ConfigureAwait(false)
            : new BlazeDbAesGcmCipher(key);
        return new BlazeDbEncryptedStorage(inner, cipher, ownsCipher: true, ownsInner: true);
    }

    /// <summary>Whether the database on <paramref name="inner"/> was written without a key.</summary>
    public static async Task<bool> IsPlainAsync(IBlazeDbStorage inner, CancellationToken cancellationToken) =>
        await inner.ReadAsync(ManifestFile, cancellationToken).ConfigureAwait(false) is { Length: >= 4 } manifest
        && manifest.AsSpan(0, 4).SequenceEqual("BLZM"u8);

    /// <summary>Whether a key change of the database was decided but not completed (its writer completes it on opening).</summary>
    public static async Task<bool> IsChangingAsync(IBlazeDbStorage inner, CancellationToken cancellationToken) =>
        await inner.ReadAsync(StateFile, cancellationToken).ConfigureAwait(false) is { } state && state.AsSpan().SequenceEqual(Committed);

    /// <summary>
    /// Throws reason <c>key</c> when the database's check value was not sealed with <paramref name="key"/>. Returns whether
    /// there is a check; without one, only opening the database tells.
    /// </summary>
    public static async Task<bool> VerifyAsync(IBlazeDbStorage inner, byte[]? key, CancellationToken cancellationToken)
    {
        if (await inner.ReadAsync(CheckFile, cancellationToken).ConfigureAwait(false) is null)
        {
            return false;
        }

        if (key is null)
        {
            throw new BsyncLocalStoreUnavailableException("key", "The account's BlazeDb replica is encrypted and no key was given.");
        }

        // Not disposed through the wrapper: that would close the caller's storage.
        var sealedStorage = (BlazeDbEncryptedStorage)await SealAsync(new Borrowed(inner), key).ConfigureAwait(false);
        try
        {
            if (await OpensAsync(sealedStorage, CheckFile, cancellationToken).ConfigureAwait(false))
            {
                return true;
            }

            // The check itself may be what is damaged: a manifest the key opens proves the key.
            if (await OpensAsync(sealedStorage, ManifestFile, cancellationToken).ConfigureAwait(false))
            {
                return false;
            }
        }
        finally
        {
            sealedStorage.Dispose();
        }

        throw new BsyncLocalStoreUnavailableException("key", "The account's BlazeDb replica is encrypted with another key.");
    }

    /// <summary>Whether the database on <paramref name="inner"/> has a manifest <paramref name="key"/> opens.</summary>
    public static async Task<bool> OpensManifestAsync(IBlazeDbStorage inner, byte[] key, CancellationToken cancellationToken)
    {
        using var sealedStorage = (BlazeDbEncryptedStorage)await SealAsync(new Borrowed(inner), key).ConfigureAwait(false);
        return await OpensAsync(sealedStorage, ManifestFile, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Seals the check value with the storage's key, once the database opened with it.</summary>
    public static ValueTask WriteCheckAsync(IBlazeDbStorage sealedStorage, CancellationToken cancellationToken) =>
        sealedStorage.WriteAtomicAsync(CheckFile, CheckValue, cancellationToken);

    /// <summary>
    /// Writes every file of the database read through <paramref name="current"/> again with <paramref name="newKey"/>, in
    /// place. The caller holds the writer lock and has opened and closed the database through <paramref name="current"/>, so
    /// it is known to be readable and holds no file it does not use.
    /// </summary>
    /// <param name="inner">The database's storage as the backend keeps it.</param>
    /// <param name="current"><paramref name="inner"/> itself for a plain database, otherwise sealed with its key.</param>
    /// <param name="newKey">The key that opens the database afterwards.</param>
    /// <param name="cancellationToken">Cancels before the change is decided; after that it completes.</param>
    public static async Task ChangeKeyAsync(IBlazeDbStorage inner, IBlazeDbStorage current, byte[] newKey, CancellationToken cancellationToken)
    {
        var staged = (BlazeDbEncryptedStorage)await SealAsync(new Staging(inner), newKey).ConfigureAwait(false);
        try
        {
            // Without the list the files would keep the old key under a check of the new one.
            var names = await NamesAsync(inner, cancellationToken).ConfigureAwait(false)
                ?? throw new BsyncLocalStoreUnavailableException("unavailable", "The storage of the account's BlazeDb replica cannot list its files, so its key cannot be changed.");
            foreach (var name in names)
            {
                if (name.EndsWith(".blz", StringComparison.Ordinal) && !name.StartsWith("bsync-", StringComparison.Ordinal)
                    && await current.ReadAsync(name, cancellationToken).ConfigureAwait(false) is { } content)
                {
                    await staged.WriteAtomicAsync(name, content, cancellationToken).ConfigureAwait(false);
                }
            }

            await WriteCheckAsync(staged, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            staged.Dispose();
        }

        cancellationToken.ThrowIfCancellationRequested();
        await inner.WriteAtomicAsync(StateFile, Committed, CancellationToken.None).ConfigureAwait(false);
        await RecoverAsync(inner).ConfigureAwait(false);
    }

    /// <summary>
    /// Completes a key change that was decided, or drops what one that was not left behind. The caller holds the writer
    /// lock; runs before the database opens. A storage that cannot list its files never had a change
    /// (<see cref="ChangeKeyAsync"/> refuses it).
    /// </summary>
    public static async Task RecoverAsync(IBlazeDbStorage inner)
    {
        var state = await inner.ReadAsync(StateFile, CancellationToken.None).ConfigureAwait(false);
        var names = await NamesAsync(inner, CancellationToken.None).ConfigureAwait(false);
        var staged = (names ?? []).Where(name => name.StartsWith(StagedPrefix, StringComparison.Ordinal)).ToList();
        if (state is not null && state.AsSpan().SequenceEqual(Committed))
        {
            if (names is null)
            {
                throw new BsyncLocalStoreUnavailableException("error", "A key change of the account's BlazeDb replica cannot be completed: its storage cannot list its files.");
            }

            var moving = staged.Where(name => name.EndsWith(".blz", StringComparison.Ordinal)).ToList();
            foreach (var name in moving)
            {
                await inner.DeleteAsync(name[StagedPrefix.Length..], CancellationToken.None).ConfigureAwait(false);
            }

            foreach (var name in moving)
            {
                var content = await inner.ReadAsync(name, CancellationToken.None).ConfigureAwait(false)
                    ?? throw new BsyncLocalStoreUnavailableException("error", "A key change of the account's BlazeDb replica cannot be completed: one of its files is missing.");
                await inner.WriteAtomicAsync(name[StagedPrefix.Length..], content, CancellationToken.None).ConfigureAwait(false);
                await inner.DeleteAsync(name, CancellationToken.None).ConfigureAwait(false);
                staged.Remove(name);
            }

            // What a crash left of a write to the file backend, readable or under the old key.
            foreach (var name in names.Where(name => name.EndsWith(".blz.tmp", StringComparison.Ordinal) && !name.StartsWith(StagedPrefix, StringComparison.Ordinal)))
            {
                await inner.DeleteAsync(name, CancellationToken.None).ConfigureAwait(false);
            }

            await inner.WriteAtomicAsync(StateFile, Done, CancellationToken.None).ConfigureAwait(false);
        }

        foreach (var name in staged)
        {
            await inner.DeleteAsync(name, CancellationToken.None).ConfigureAwait(false);
        }

        if (state is not null)
        {
            await inner.DeleteAsync(StateFile, CancellationToken.None).ConfigureAwait(false);
        }
    }

    /// <summary>Whether <paramref name="name"/> is there, intact, and sealed with the storage's key.</summary>
    public static async Task<bool> OpensAsync(IBlazeDbStorage sealedStorage, string name, CancellationToken cancellationToken)
    {
        try
        {
            return await sealedStorage.ReadAsync(name, cancellationToken).ConfigureAwait(false) is { Length: > 0 };
        }
        catch (Exception error) when (error is BlazeDbCorruptDatabaseException or CryptographicException)
        {
            return false;
        }
    }

    /// <summary>The names of the storage's files, or null when it cannot list them.</summary>
    private static async Task<IReadOnlyCollection<string>?> NamesAsync(IBlazeDbStorage storage, CancellationToken cancellationToken)
    {
        try
        {
            return storage is IBlazeDbEnumerableStorage enumerable ? await enumerable.ListAsync(cancellationToken).ConfigureAwait(false) : null;
        }
        catch (NotSupportedException)
        {
            return null;
        }
    }

    /// <summary>A view of a storage that is not closed with the wrapper around it.</summary>
    private class Borrowed(IBlazeDbStorage inner) : IBlazeDbStorage
    {
        protected virtual string Name(string name) => name;

        public ValueTask<byte[]?> ReadAsync(string name, CancellationToken cancellationToken = default) => inner.ReadAsync(Name(name), cancellationToken);

        public ValueTask WriteAtomicAsync(string name, ReadOnlyMemory<byte> data, CancellationToken cancellationToken = default) => inner.WriteAtomicAsync(Name(name), data, cancellationToken);

        public ValueTask AppendAsync(string name, ReadOnlyMemory<byte> data, CancellationToken cancellationToken = default) => inner.AppendAsync(Name(name), data, cancellationToken);

        public ValueTask DeleteAsync(string name, CancellationToken cancellationToken = default) => inner.DeleteAsync(Name(name), cancellationToken);
    }

    /// <summary>
    /// Keeps files under their staged name. The encryption around it still binds each file's own name, which is the one it is
    /// read under once copied into place.
    /// </summary>
    private sealed class Staging(IBlazeDbStorage inner) : Borrowed(inner)
    {
        protected override string Name(string name) => StagedPrefix + name;
    }
}
