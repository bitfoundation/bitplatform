using System.Globalization;

namespace Bit.Bsync;

/// <summary>
/// The position part of a reference authority's checkpoint (<c>{epoch}~{scope}:{position}</c>): the version read through,
/// then optionally <c>h{floor}</c> and <c>l</c>.
/// </summary>
/// <remarks>
/// <para>The floor is the retention horizon when the replica's snapshot started. Tombstones purged up to it were purged
/// before the replica saw anything, so they cannot be deletes it still needs: a snapshot read in several pages keeps going
/// even when its documents are older than the horizon, and only a purge past both the version and the floor expires the
/// checkpoint. Once the version passes the floor the suffix is dropped.</para>
/// <para><c>l</c> marks a leaving scan (C1): it reads the subscription from the start and evicts what only it held. Its floor
/// is what the replica's last checkpoint of the subscription covered, so a purge the replica never caught up with still
/// resets it instead of leaving documents behind.</para>
/// <para>The snapshot mark (<c>s{head}</c>) is the feed's sequence when a snapshot from the start began. A membership row
/// revoked at or below it was revoked before the snapshot read anything, so the replica never got that document: a later
/// page of the snapshot skips it instead of asking for a removal (or a resnapshot, which would meet the same row again).
/// Once the version passes the mark the suffix is dropped.</para>
/// <para><see cref="Issued"/> tells a position parsed from a checkpoint the authority issued from the start of the feed
/// (<see cref="BsyncCheckpoint.Start"/>, which parses to <see langword="default"/>). An issued <c>0</c> (a pull that found the
/// feed empty) still covers only what existed then: a replica holding it may hold documents it wrote itself afterwards, so a
/// purge past it must expire it like any other position, and a membership row revoked after it is a removal (<see cref="MayHold"/>).
/// A pull from the start (<see cref="BsyncCheckpoint.Start"/>) claims to hold nothing: a replica that pushed before its first
/// pull holds documents its first snapshot does not account for, so a revocation at or below the snapshot mark sends it no
/// removal. A replica should therefore pull before its first push, as the reference engine does (docs/protocol.md section 3.2).</para>
/// </remarks>
internal readonly record struct BsyncFeedPosition(long Version, long Floor = 0, bool Leaving = false, long Snapshot = 0, bool Issued = false)
{
    /// <summary>
    /// Whether a membership row revoked at <paramref name="version"/> may name a document the replica holds: false on the
    /// first page of a snapshot and, on its later pages, for rows revoked before it began. An issued position may hold
    /// documents even at <c>0</c> (a pull that found the feed empty): the replica may since hold documents it wrote itself.
    /// </summary>
    public bool MayHold(long version) => (Issued || Version > 0) && version > Snapshot;

    /// <summary>
    /// Whether the authority purged tombstones this position may still need (reason <c>expired</c>). A pull from the start
    /// needs none; an issued position needs every tombstone above its version and floor, including when both are zero.
    /// </summary>
    public bool IsBehind(long purgedThrough) => Issued && purgedThrough > Math.Max(Version, Floor);

    /// <summary>Throws <see cref="BsyncResetRequiredException"/> (<c>expired</c>) when <see cref="IsBehind"/>.</summary>
    public void CheckHorizon(long purgedThrough)
    {
        if (IsBehind(purgedThrough))
        {
            throw new BsyncResetRequiredException("The checkpoint is older than the retention horizon.", BsyncResetReasons.Expired);
        }
    }

    /// <summary>
    /// Where a pull reads from, given the requested position (already checked against the horizon) and the horizon read
    /// before the page. A pull from the start records the horizon as its floor, and <paramref name="head"/> (the feed's
    /// sequence, read before the page) as its snapshot mark; a leaving pull scans from the start.
    /// </summary>
    public static BsyncFeedPosition Begin(BsyncCheckpoint since, BsyncFeedPosition requested, bool leaving, long purgedThrough, long head = 0)
    {
        if (leaving)
        {
            return requested.Leaving ? requested
                : since.IsStart ? new(0, purgedThrough, Leaving: true)
                : new(0, Math.Max(requested.Version, requested.Floor), Leaving: true);
        }

        if (requested.Leaving)
        {
            // An eviction's position names no place in the subscription's feed.
            throw new BsyncResetRequiredException("The checkpoint belongs to a subscription being left.", BsyncResetReasons.ScopeChanged);
        }

        return since.IsStart ? new(0, purgedThrough, Snapshot: head) : requested;
    }

    /// <summary>The position after a page that read through <paramref name="version"/>.</summary>
    public BsyncFeedPosition Advance(long version) => this with { Version = version, Floor = Floor > version ? Floor : 0, Snapshot = Snapshot > version ? Snapshot : 0 };

    /// <summary>The position after a page that read <paramref name="rows"/> rows, the last at <paramref name="last"/>.</summary>
    public BsyncFeedPosition After(int rows, long last) => rows > 0 ? Advance(last) : Advance(Version);

    /// <summary>The text after the checkpoint's last <c>:</c>.</summary>
    public string Format() => string.Create(CultureInfo.InvariantCulture, $"{Version}{(Floor > Version ? $"h{Floor}" : string.Empty)}{(Snapshot > Version ? $"s{Snapshot}" : string.Empty)}{(Leaving ? "l" : string.Empty)}");

    /// <summary>Parses <see cref="Format"/>'s text; false when it is malformed.</summary>
    public static bool TryParse(ReadOnlySpan<char> text, out BsyncFeedPosition position)
    {
        position = default;
        var leaving = text.EndsWith("l", StringComparison.Ordinal);
        if (leaving)
        {
            text = text[..^1];
        }

        long snapshot = 0;
        var snapshotMark = text.IndexOf('s');
        if (snapshotMark >= 0)
        {
            if (!long.TryParse(text[(snapshotMark + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out snapshot))
            {
                return false;
            }

            text = text[..snapshotMark];
        }

        long floor = 0;
        var mark = text.IndexOf('h');
        if (mark >= 0)
        {
            if (!long.TryParse(text[(mark + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out floor))
            {
                return false;
            }

            text = text[..mark];
        }

        if (!long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var version))
        {
            return false;
        }

        position = new(version, floor, leaving, snapshot, Issued: true);
        return true;
    }
}
