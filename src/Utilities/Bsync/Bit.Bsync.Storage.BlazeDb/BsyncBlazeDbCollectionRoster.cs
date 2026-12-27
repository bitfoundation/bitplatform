using System.Security.Cryptography;
using System.Text;
using Bit.BlazeDb;

namespace Bit.Bsync;

/// <summary>
/// The names of every collection an account's database may hold, in a file beside it that needs no key to read
/// (<see cref="FileName"/>). A database whose key is gone is deleted unread only when this names nothing else: what the
/// application registers today does not say what an earlier version of it left there, unsynced changes included.
/// </summary>
/// <remarks>
/// The writer writes it when it opens the database, from what is in there and what the application registers, and adds a
/// collection before its first row. It may name too many collections, never too few: when it cannot be written it is removed,
/// and a missing or damaged one says nothing, so the database stays.
/// </remarks>
internal sealed class BsyncBlazeDbCollectionRoster
{
    internal const string FileName = "bsync-collections.blz";

    private const char LineEnd = '\n';

    private readonly IBlazeDbStorage _inner;
    private HashSet<string> _names;

    private BsyncBlazeDbCollectionRoster(IBlazeDbStorage inner, HashSet<string> names) => (_inner, _names) = (inner, names);

    /// <summary>Records that the database on <paramref name="inner"/> may hold <paramref name="names"/> and nothing else. The caller holds its writer lock.</summary>
    public static async Task<BsyncBlazeDbCollectionRoster> CreateAsync(IBlazeDbStorage inner, IEnumerable<string> names, CancellationToken cancellationToken)
    {
        var held = new HashSet<string>(names, StringComparer.Ordinal);
        var recorded = await ReadAsync(inner, cancellationToken).ConfigureAwait(false);
        if (recorded is null || !recorded.SetEquals(held))
        {
            await WriteAsync(inner, held, covered: recorded?.IsSupersetOf(held) == true, cancellationToken).ConfigureAwait(false);
        }

        return new BsyncBlazeDbCollectionRoster(inner, held);
    }

    /// <summary>Adds the collections that are about to get their first row. Calls must not overlap.</summary>
    public async Task AddAsync(IEnumerable<string> names, CancellationToken cancellationToken)
    {
        var held = new HashSet<string>(_names, StringComparer.Ordinal);
        held.UnionWith(names);
        if (held.Count > _names.Count)
        {
            await WriteAsync(_inner, held, covered: false, cancellationToken).ConfigureAwait(false);
            _names = held;
        }
    }

    /// <summary>The collections the database may hold, or null when that is not known.</summary>
    public static async Task<HashSet<string>?> ReadAsync(IBlazeDbStorage inner, CancellationToken cancellationToken)
    {
        if (await inner.ReadAsync(FileName, cancellationToken).ConfigureAwait(false) is not { } bytes)
        {
            return null;
        }

        // The first line checks the others: a damaged file must not pass for one that names fewer collections.
        var text = Encoding.UTF8.GetString(bytes);
        var end = text.IndexOf(LineEnd, StringComparison.Ordinal);
        return end >= 0 && text[..end] == Check(text[(end + 1)..])
            ? new HashSet<string>(text[(end + 1)..].Split(LineEnd, StringSplitOptions.RemoveEmptyEntries), StringComparer.Ordinal)
            : null;
    }

    private static string Check(string names) => "1 " + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(names)));

    /// <param name="inner">The database's storage as the backend keeps it.</param>
    /// <param name="held">The collections.</param>
    /// <param name="covered">Whether the file there already names them all, so it may stay when it cannot be replaced.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    private static async Task WriteAsync(IBlazeDbStorage inner, HashSet<string> held, bool covered, CancellationToken cancellationToken)
    {
        // No collection name holds a control character (BsyncIds.IsValid).
        var names = string.Join(LineEnd, held.Order(StringComparer.Ordinal));
        try
        {
            await inner.WriteAtomicAsync(FileName, Encoding.UTF8.GetBytes(Check(names) + LineEnd + names), cancellationToken).ConfigureAwait(false);
        }
        catch (Exception error) when (!covered && error is not OutOfMemoryException)
        {
            // A full device, say, which removing a file needs no room on. If that fails too, no row may follow.
            await inner.DeleteAsync(FileName, CancellationToken.None).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
        }
        catch (Exception error) when (error is not (OutOfMemoryException or OperationCanceledException))
        {
            // The next writer tries again.
        }
    }
}
