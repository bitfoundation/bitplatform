using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using System.Text.Json;

namespace Bit.Bsync;

/// <summary>
/// Durable handoff from OS download callbacks to a fresh account/cache lifetime. Use a dedicated per-account store,
/// spool and lock directory. The spool contains plaintext: enable this recipe only when the host's file-protection
/// policy permits OS-owned plaintext downloads. It is not covered by encrypted-cache guarantees.
/// </summary>
public sealed class BsyncBackgroundDownloadInbox
{
    private const string Prefix = "native-download/v1/";
    // The revision of an unreadable receipt a drain already reported, by the receipt key's id part.
    private const string ReportedPrefix = "native-download/unreadable/v1/";
    private const string TooLarge = "too-large";
    // Held by a drain from start to end, and by ForgetAsync, apart from the metadata lock (see DrainAsync). Lock names are
    // hashes (BsyncFileBlobCacheLock.ValidateName): this is SHA-256("native-download/drain"); the inbox's lock directory
    // is its own, so it never meets a cache's content locks.
    private const string DrainLock = "f81f6017a5b658ea4594eb0881e3338db3980fa41024870386feba169dacd502";
    private readonly IBsyncOrchestrationStore _store;
    private readonly IBsyncBlobCacheLock _locks;
    private readonly string _directory;
    private readonly long _budget;

    /// <summary>The account whose downloads this inbox holds.</summary>
    public BsyncAccountScope Account { get; }

    /// <summary>Opens the inbox of <paramref name="account"/> on a dedicated store, lock and spool directory.</summary>
    /// <param name="account">The account.</param>
    /// <param name="store">The account's download catalog.</param>
    /// <param name="locks">Its lock.</param>
    /// <param name="directory">The spool directory for OS-delivered bytes (plaintext).</param>
    /// <param name="budgetBytes">The most bytes the spool may hold.</param>
    public BsyncBackgroundDownloadInbox(BsyncAccountScope account, IBsyncOrchestrationStore store, IBsyncBlobCacheLock locks,
        string directory, long budgetBytes = 512L * 1024 * 1024)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(budgetBytes, 0);
        Account = account; _store = store; _locks = locks; _budget = budgetBytes;
        _directory = Path.GetFullPath(directory);
        Directory.CreateDirectory(_directory);
    }

    private static string Key(string id)
    {
        if (!IsId(id))
            throw new ArgumentException("A download ID is a lowercase GUID in N format.", nameof(id));
        return Prefix + id;
    }
    private static bool IsId(string id) => Guid.TryParseExact(id, "N", out var parsed) && parsed.ToString("N") == id;
    private string FilePath(string id) { _ = Key(id); return Path.Combine(_directory, id + ".download"); }
    private BsyncBackgroundDownloadReceipt Decode(BsyncOrchestrationRecord record)
    {
        var receipt = JsonSerializer.Deserialize(record.Payload, BsyncDownloadInboxJson.Default.BsyncBackgroundDownloadReceipt)
            ?? throw new InvalidDataException("Missing download receipt.");
        if (receipt.SchemaVersion != 1 || receipt.AccountKey != Account.StorageKey || Key(receipt.Id) != record.Key ||
            receipt.Size < 0 || receipt.Size > _budget || string.IsNullOrWhiteSpace(receipt.PinOwner) || receipt.PinOwner.Length > 256 ||
            receipt.Sha256 is null)
            throw new InvalidDataException("Unsupported or mismatched download receipt; retained.");
        ValidateHash(receipt.Sha256);
        return receipt;
    }
    // A receipt this inbox cannot read (another format, another account, or a size above a budget lowered since) is
    // retained for inspection and never blocks the others.
    private bool TryDecode(BsyncOrchestrationRecord record, [NotNullWhen(true)] out BsyncBackgroundDownloadReceipt? receipt)
    {
        try { receipt = Decode(record); return true; }
        catch (Exception error) when (error is InvalidDataException or JsonException or ArgumentException) { receipt = null; return false; }
    }
    private static void ValidateHash(string hash)
    {
        if (hash.Length != 64 || hash.Any(c => !(c is >= 'a' and <= 'f' or >= '0' and <= '9')))
            throw new ArgumentException("Expected a lowercase SHA-256.", nameof(hash));
    }
    private async Task<IReadOnlyList<BsyncOrchestrationRecord>> Records(CancellationToken ct)
    {
        var records = await _store.ReadPageAsync(Prefix, null, 101, ct).ConfigureAwait(false);
        if (records.Count > 100) throw new InvalidDataException("Download catalog exceeds the 100-job bound.");
        return records;
    }

    /// <summary>Persist before creating/resuming an OS task. No URL, token or cookie enters this catalog.</summary>
    public async Task<string> PrepareAsync(string hash, long size, string pinOwner, CancellationToken ct = default)
    {
        ValidateHash(hash);
        ArgumentOutOfRangeException.ThrowIfNegative(size);
        ArgumentException.ThrowIfNullOrWhiteSpace(pinOwner);
        if (pinOwner.Length > 256) throw new ArgumentException("Pin owner exceeds 256 characters.", nameof(pinOwner));
        await using var held = await _locks.AcquireAsync("metadata", ct).ConfigureAwait(false);
        var records = await Records(ct).ConfigureAwait(false);
        if (records.Count >= 100) throw new BsyncBlobCapacityException();
        long reserved = 0;
        var known = new HashSet<string>(StringComparer.Ordinal);
        foreach (var record in records)
        {
            // An unreadable receipt reserves nothing itself; its spool file, if any, is charged below like any unknown file.
            if (!TryDecode(record, out var existing)) continue;
            var path = FilePath(existing.Id); known.Add(path);
            reserved = checked(reserved + Math.Max(existing.Size, LengthOf(path)));
        }
        // Unknown files are retained and charged, never swept merely because their record is missing.
        var files = Directory.EnumerateFiles(_directory).Take(1001).ToArray();
        if (files.Length > 1000) throw new BsyncBlobCapacityException();
        foreach (var file in files.Where(file => !known.Contains(file))) reserved = checked(reserved + LengthOf(file));
        if (size > _budget || reserved > _budget - size) throw new BsyncBlobCapacityException();
        var id = Guid.NewGuid().ToString("N");
        var receipt = new BsyncBackgroundDownloadReceipt(1, Account.StorageKey, id, hash, size, pinOwner);
        if (!await _store.TryWriteAsync([new(Key(id), null, JsonSerializer.Serialize(receipt, BsyncDownloadInboxJson.Default.BsyncBackgroundDownloadReceipt))], cancellationToken: ct).ConfigureAwait(false))
            throw new IOException("Download catalog changed outside its lock.");
        return id;
    }

    // A file the OS or a completed import removes between listing and measuring counts as no bytes, instead of failing the
    // reservation with FileNotFoundException.
    private static long LengthOf(string path)
    {
        try { var file = new FileInfo(path); return file.Exists ? file.Length : 0; }
        catch (FileNotFoundException) { return 0; }
        catch (DirectoryNotFoundException) { return 0; }
    }

    /// <summary>The receipt of download <paramref name="id"/>, if any.</summary>
    /// <exception cref="InvalidDataException">The receipt exists but cannot be read; it is retained (see <see cref="DrainAsync"/>).</exception>
    public async Task<BsyncBackgroundDownloadReceipt?> GetAsync(string id, CancellationToken ct = default) =>
        await _store.ReadAsync(Key(id), ct).ConfigureAwait(false) is { } record ? Decode(record) : null;

    /// <summary>
    /// Every readable receipt (at most 100). Receipts that cannot be read are left out; <see cref="DrainAsync"/> reports
    /// them and <see cref="ForgetAsync"/> removes them.
    /// </summary>
    public async Task<IReadOnlyList<BsyncBackgroundDownloadReceipt>> ListAsync(CancellationToken ct = default)
    {
        var receipts = new List<BsyncBackgroundDownloadReceipt>();
        foreach (var record in await Records(ct).ConfigureAwait(false))
            if (TryDecode(record, out var receipt)) receipts.Add(receipt);
        return receipts;
    }

    /// <summary>Whether the OS delivered the bytes of <paramref name="id"/> to the spool.</summary>
    public bool HasStagedFile(string id) => File.Exists(FilePath(id));

    /// <summary>
    /// Call synchronously before returning from the OS temporary-file callback. Moving bytes before any state update
    /// makes a process death recoverable by the deterministic spool name. Bytes remain untrusted until DrainAsync.
    /// </summary>
    public async Task AcceptAsync(string id, string temporaryPath, int httpStatus, CancellationToken ct = default)
    {
        await using var held = await _locks.AcquireAsync("metadata", ct).ConfigureAwait(false);
        var receipt = await GetAsync(id, ct).ConfigureAwait(false) ?? throw new InvalidDataException("Unknown OS download.");
        if (receipt.Imported) return; // Late/duplicate OS callback cannot replace completed content.
        if (httpStatus != 200 || new FileInfo(temporaryPath).Length != receipt.Size)
            throw new InvalidDataException("Download HTTP status or length does not match its receipt.");
        var destination = FilePath(id);
        if (File.Exists(destination)) return; // First delivery wins; verification occurs before import.
        File.Move(temporaryPath, destination);
    }

    /// <summary>
    /// Run on launch/foreground or within an OS-granted budget. Locked keys, wrong accounts and interrupted imports retain
    /// the receipt and spool. Replays after import use the same durable pin owner. No UI is required.
    /// A download whose spooled bytes fail verification, whose size is above the largest blob the account's cache can hold,
    /// or whose receipt is unreadable (for example its size is above a budget lowered by an update), does not stop the
    /// others: a verification failure or an oversized download is recorded on the receipt
    /// (<see cref="BsyncBackgroundDownloadReceipt.Failure"/>), an unreadable receipt is retained unchanged and the drain
    /// remembers which revision of it was reported, later drains skip them (an oversized download is imported once the
    /// cache can hold it), and once every other download was drained this throws <see cref="InvalidDataException"/> naming
    /// the newly failed ones. Remove any of them with <see cref="ForgetAsync"/>. A cache that is full of protected content
    /// for now refuses an import with <see cref="BsyncBlobCapacityException"/>: that download is retained for a later drain,
    /// the others are drained, and the exception is thrown at the end.
    /// The bytes are hashed and imported outside the inbox's metadata lock, so <see cref="AcceptAsync"/> (which the OS
    /// download callback awaits within seconds) never waits for an import; a second lock keeps another drain and
    /// <see cref="ForgetAsync"/> waiting until this drain ends.
    /// </summary>
    /// <exception cref="InvalidDataException">Downloads failed verification, are larger than the cache can hold or have unreadable receipts that no earlier drain reported; the others were imported.</exception>
    /// <exception cref="BsyncBlobCapacityException">The cache refused an import for lack of space; it is retained and the others were imported.</exception>
    public async Task<int> DrainAsync(Func<string, CancellationToken, Task<IBsyncBackgroundDownloadScope?>> openAccount, CancellationToken ct = default)
    {
        var imported = 0;
        var failed = new List<string>();
        var full = 0;
        // One drain at a time; ForgetAsync waits for it too. Receipts change only under this lock (PrepareAsync only adds
        // new ones), so each is read under the metadata lock and written back after its import with the same revision.
        await using var draining = await _locks.AcquireAsync(DrainLock, ct).ConfigureAwait(false);
        foreach (var candidate in await Records(ct).ConfigureAwait(false))
        {
            var name = candidate.Key[Prefix.Length..];
            BsyncOrchestrationRecord? current;
            BsyncBackgroundDownloadReceipt? receipt;
            string path;
            await using (var held = await _locks.AcquireAsync("metadata", ct).ConfigureAwait(false))
            {
                current = await _store.ReadAsync(candidate.Key, ct).ConfigureAwait(false);
                if (current is null) continue;
                if (!TryDecode(current, out receipt))
                {
                    // Retained for inspection; it cannot be imported, nor may it block the others. Reported once per revision.
                    var reported = await _store.ReadAsync(ReportedPrefix + name, ct).ConfigureAwait(false);
                    if (reported?.Payload == current.Revision) continue;
                    if (!await _store.TryWriteAsync([new(ReportedPrefix + name, reported?.Revision, current.Revision)], cancellationToken: ct).ConfigureAwait(false))
                        throw new IOException("Download catalog changed outside its lock.");
                    failed.Add(name);
                    continue;
                }
                path = FilePath(receipt.Id);
                if (receipt.Imported) { File.Delete(path); continue; }
            }
            // Waits for explicit repair; a download too large for the cache is checked again below, the limit may have grown.
            if (receipt.Failure is not null and not TooLarge) continue;
            if (!File.Exists(path)) continue; // Missing OS task is rescheduled by the host with a fresh ticket.
            await using var scope = await openAccount(receipt.AccountKey, ct).ConfigureAwait(false);
            if (scope is null) continue;
            if (scope.Account.StorageKey != receipt.AccountKey) throw new InvalidOperationException("Account resolver returned another account.");
            if (receipt.Size > ((IBsyncBlobSizeLimit)scope.Cache).MaximumBlobBytes)
            {
                // Retained: a later drain imports it once the cache's budget can hold it. Reported once.
                if (receipt.Failure is null)
                {
                    await Commit(current, receipt with { Failure = TooLarge }, ct).ConfigureAwait(false);
                    failed.Add(receipt.Id);
                }
                continue;
            }
            await using (var input = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                var verified = input.Length == receipt.Size && Convert.ToHexStringLower(await SHA256.HashDataAsync(input, ct).ConfigureAwait(false)) == receipt.Sha256;
                if (!verified)
                {
                    // Receipt and spool are retained for explicit repair; the failure is recorded so no later drain stops at it.
                    await Commit(current, receipt with { Failure = "verification-failed" }, ct).ConfigureAwait(false);
                    failed.Add(receipt.Id);
                    continue;
                }
                input.Position = 0;
                try { await scope.Cache.ImportPinnedAsync(input, receipt.PinOwner, ct).ConfigureAwait(false); }
                catch (BsyncBlobCapacityException) { full++; continue; } // Retained for a later drain; the others go on.
            }
            await using (var held = await _locks.AcquireAsync("metadata", ct).ConfigureAwait(false))
            {
                await Write(current, receipt with { Imported = true, Failure = null }, ct).ConfigureAwait(false);
                File.Delete(path);
            }
            imported++;
        }
        if (failed.Count > 0)
            throw new InvalidDataException($"Downloads failed verification, are larger than the cache can hold or have unreadable receipts ({string.Join(", ", failed)}); receipts and spool retained for explicit repair. {imported} other download(s) were imported.");
        if (full > 0) throw new BsyncBlobCapacityException();
        return imported;
    }

    private async Task Commit(BsyncOrchestrationRecord current, BsyncBackgroundDownloadReceipt receipt, CancellationToken ct)
    {
        await using var held = await _locks.AcquireAsync("metadata", ct).ConfigureAwait(false);
        await Write(current, receipt, ct).ConfigureAwait(false);
    }

    // The drain lock keeps every other writer of a receipt (another drain, ForgetAsync) away, so its revision is unchanged.
    private async Task Write(BsyncOrchestrationRecord current, BsyncBackgroundDownloadReceipt receipt, CancellationToken ct)
    {
        if (!await _store.TryWriteAsync([new(current.Key, current.Revision,
            JsonSerializer.Serialize(receipt, BsyncDownloadInboxJson.Default.BsyncBackgroundDownloadReceipt))], cancellationToken: ct).ConfigureAwait(false))
            throw new IOException("Download receipt changed outside its lock.");
    }

    /// <summary>
    /// Only after the host cancels/joins this OS task. Removes the receipt (also one that cannot be read) and its spool.
    /// Does not release the application's content pin. Waits for a running <see cref="DrainAsync"/> to end.
    /// </summary>
    public async Task ForgetAsync(string id, CancellationToken ct = default)
    {
        var key = Key(id);
        // The drain lock first, as a drain takes it: a drain that may be importing this download ends before it is forgotten.
        await using var draining = await _locks.AcquireAsync(DrainLock, ct).ConfigureAwait(false);
        await using var held = await _locks.AcquireAsync("metadata", ct).ConfigureAwait(false);
        var record = await _store.ReadAsync(key, ct).ConfigureAwait(false);
        var reported = await _store.ReadAsync(ReportedPrefix + id, ct).ConfigureAwait(false);
        var mutations = new List<BsyncOrchestrationMutation>(2);
        if (record is not null)
        {
            // By key alone: a receipt that cannot be read must still be removable.
            File.Delete(FilePath(id));
            mutations.Add(new(record.Key, record.Revision, null));
        }
        if (reported is not null) mutations.Add(new(reported.Key, reported.Revision, null));
        if (mutations.Count > 0 && !await _store.TryWriteAsync(mutations, cancellationToken: ct).ConfigureAwait(false))
            throw new IOException("Download receipt changed outside its lock.");
    }
}
