namespace Bit.Bsync;

/// <summary>
/// A thread-safe Hybrid Logical Clock implementing the algorithm of Kulkarni et al.
/// <para>
/// Call <see cref="Now"/> when generating a local event (for example stamping a write) and
/// <see cref="Update"/> when a timestamp is received from a remote peer. Generated timestamps are
/// strictly monotonic for the lifetime of the instance, even if the physical clock jumps backward.
/// </para>
/// </summary>
/// <remarks>
/// <para>
/// <b>Counter overflow.</b> The logical counter is bounded by <see cref="BsyncHlcTimestamp.MaxCounter"/>.
/// When an event would exceed it, the clock advances its wall component by one millisecond and resets
/// the counter, which preserves strict monotonicity at the cost of running slightly ahead of physical
/// time.
/// </para>
/// <para>
/// <b>Restart.</b> Monotonicity across process restarts requires seeding a new instance with the
/// greatest timestamp it may previously have issued (the <em>high-water mark</em>), either through the
/// constructor or by calling <see cref="Update"/>. <c>BsyncEngine</c> does this automatically from its
/// store before its first write.
/// </para>
/// </remarks>
public sealed class BsyncHybridLogicalClock
{
    private readonly IBsyncPhysicalClock _physical;
    private readonly TimeSpan? _maxForwardDrift;
    private readonly object _gate = new();
    private long _wallTime;
    private int _counter;
    private long _offset;

    /// <summary>
    /// Creates a clock for the given <paramref name="node"/>. The node id should be stable and
    /// unique per replica (for example a persisted GUID in "N" format).
    /// </summary>
    /// <param name="node">A valid node id (see <see cref="BsyncHlcTimestamp.IsValidNode"/>).</param>
    /// <param name="physicalClock">The physical time source; defaults to the system clock.</param>
    /// <param name="highWaterMark">
    /// The greatest timestamp this node may have issued before a restart. Subsequent timestamps are
    /// strictly greater.
    /// </param>
    /// <param name="maxForwardDrift">
    /// When set, <see cref="Update"/> throws <see cref="BsyncClockDriftException"/> for remote timestamps
    /// further than this ahead of local physical time, rather than dragging the clock forward.
    /// </param>
    public BsyncHybridLogicalClock(
        string node,
        IBsyncPhysicalClock? physicalClock = null,
        BsyncHlcTimestamp? highWaterMark = null,
        TimeSpan? maxForwardDrift = null)
    {
        if (!BsyncHlcTimestamp.IsValidNode(node))
        {
            throw new ArgumentException(
                $"HLC node ids must be 1-{BsyncHlcTimestamp.MaxNodeLength} characters from [A-Za-z0-9._~-].", nameof(node));
        }

        if (maxForwardDrift is { } drift)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(drift, TimeSpan.Zero, nameof(maxForwardDrift));
        }

        Node = node;
        _physical = physicalClock ?? BsyncSystemPhysicalClock.Instance;
        _maxForwardDrift = maxForwardDrift;
        if (highWaterMark is { } seed)
        {
            _wallTime = seed.WallTime;
            _counter = seed.Counter;
        }
    }

    /// <summary>
    /// A correction added to the physical clock: the server's time minus this device's (task D2). The engine sets it from
    /// the time a server advertises (feature <c>server-time</c>), so a device whose clock is wrong stamps writes the
    /// server accepts. It never makes timestamps go backwards: <see cref="Now"/> stays strictly greater than
    /// <see cref="Last"/>.
    /// </summary>
    public TimeSpan PhysicalOffset
    {
        get
        {
            lock (_gate)
            {
                return TimeSpan.FromMilliseconds(_offset);
            }
        }

        set
        {
            lock (_gate)
            {
                _offset = (long)value.TotalMilliseconds;
            }
        }
    }

    /// <summary>
    /// Moves the clock back to <paramref name="last"/> if it is ahead of it (ADR-017 part 2). Only for timestamps no peer
    /// has seen: the engine rewinds after a <c>clock-skew</c> rejection and re-stamps the rejected writes.
    /// </summary>
    internal void Rewind(BsyncHlcTimestamp last)
    {
        lock (_gate)
        {
            if (new BsyncHlcTimestamp(_wallTime, _counter, Node) > last)
            {
                _wallTime = last.WallTime;
                _counter = last.Counter;
            }
        }
    }

    /// <summary>The uncorrected physical time, for measuring the offset.</summary>
    internal long PhysicalMilliseconds() => _physical.NowMilliseconds();

    /// <summary>Identifies this clock's node; used as the final tie-breaker in timestamp ordering.</summary>
    public string Node { get; }

    /// <summary>
    /// The stable id of the replica this clock stamps writes for when the clock was made by <see cref="ForInstance"/>, whose
    /// <see cref="Node"/> is unique to one engine instance; <see langword="null"/> for a clock made with the constructor,
    /// whose node is the replica's id itself. The engine sends it to the server as the replica's identity (the pull
    /// request's <c>replica</c>), which must not change from one session to the next.
    /// </summary>
    public string? Replica { get; private init; }

    /// <summary>
    /// Creates a clock for one engine instance of the replica with node id <paramref name="replicaNode"/> (for example its
    /// store's <see cref="BsyncReplicaIdentity.Incarnation"/>): the clock's node is the replica's node id with a random
    /// suffix (<c>.</c> and 8 hexadecimal digits), so engines writing to the same replica at once (tabs, processes sharing a
    /// store) never issue the same timestamp, and the replica's identity sent to the server stays
    /// <paramref name="replicaNode"/> (<see cref="Replica"/>). Sessions use it for every engine they create; use it for
    /// explicit engines too.
    /// </summary>
    /// <remarks>
    /// A node id longer than <see cref="BsyncHlcTimestamp.MaxNodeLength"/> minus 9 characters leaves no room for the suffix:
    /// the clock's node is then the replica's node id itself, and two instances may issue the same timestamp. The engine
    /// then recognizes its own write in a conflict only by comparing contents (protocol section 5).
    /// </remarks>
    /// <param name="replicaNode">The replica's stable node id (see <see cref="BsyncHlcTimestamp.IsValidNode"/>).</param>
    /// <param name="physicalClock">The physical time source; defaults to the system clock.</param>
    /// <param name="maxForwardDrift">As for the constructor: the furthest a remote timestamp may be ahead of local time.</param>
    /// <exception cref="ArgumentException"><paramref name="replicaNode"/> is not a valid node id.</exception>
    public static BsyncHybridLogicalClock ForInstance(string replicaNode, IBsyncPhysicalClock? physicalClock = null, TimeSpan? maxForwardDrift = null)
    {
        var node = BsyncHlcTimestamp.IsValidNode(replicaNode) && replicaNode.Length + InstanceSuffixLength <= BsyncHlcTimestamp.MaxNodeLength
            ? $"{replicaNode}.{System.Security.Cryptography.RandomNumberGenerator.GetHexString(InstanceSuffixLength - 1, lowercase: true)}"
            : replicaNode;
        return new BsyncHybridLogicalClock(node, physicalClock, maxForwardDrift: maxForwardDrift) { Replica = replicaNode };
    }

    // The length of the suffix ForInstance appends: a dot and 8 lower-case hexadecimal digits.
    private const int InstanceSuffixLength = 9;

    /// <summary>
    /// Whether <paramref name="timestamp"/> was issued by a per-instance clock of this clock's replica (<see cref="ForInstance"/>
    /// with a suffix, in this process or an earlier one). Such a node belongs to one clock instance, whose timestamps are
    /// strictly monotonic, so the timestamp identifies one write. <see langword="false"/> for a clock without a suffixed node:
    /// a shared or bare node may issue the same timestamp from two writers.
    /// </summary>
    internal bool IssuedByAnInstance(BsyncHlcTimestamp timestamp)
    {
        if (Replica is not { } replica || Node.Length != replica.Length + InstanceSuffixLength)
        {
            return false;
        }

        var node = timestamp.Node;
        if (node.Length != replica.Length + InstanceSuffixLength || !node.StartsWith(replica, StringComparison.Ordinal) || node[replica.Length] != '.')
        {
            return false;
        }

        foreach (var c in node.AsSpan(replica.Length + 1))
        {
            if (!char.IsAsciiHexDigitLower(c))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>The most recent state of the clock (the greatest timestamp issued or observed so far).</summary>
    public BsyncHlcTimestamp Last
    {
        get
        {
            lock (_gate)
            {
                return new BsyncHlcTimestamp(_wallTime, _counter, Node);
            }
        }
    }

    /// <summary>Generates the next timestamp for a local event.</summary>
    public BsyncHlcTimestamp Now()
    {
        lock (_gate)
        {
            var physicalNow = _physical.NowMilliseconds() + _offset;
            var newWall = Math.Max(_wallTime, physicalNow);
            var newCounter = newWall == _wallTime ? (long)_counter + 1 : 0;
            return Commit(newWall, newCounter);
        }
    }

    /// <summary>
    /// Advances the clock on receipt of a <paramref name="remote"/> timestamp and returns a new
    /// local timestamp that causally follows both the local state and the remote event.
    /// </summary>
    /// <exception cref="BsyncClockDriftException">
    /// A maximum forward drift is configured and <paramref name="remote"/> exceeds it.
    /// </exception>
    public BsyncHlcTimestamp Update(BsyncHlcTimestamp remote)
    {
        lock (_gate)
        {
            var physicalNow = _physical.NowMilliseconds() + _offset;
            if (_maxForwardDrift is { } drift && remote.WallTime - physicalNow > (long)drift.TotalMilliseconds)
            {
                throw new BsyncClockDriftException(remote, physicalNow, drift);
            }

            var lastWall = _wallTime;
            var newWall = Math.Max(Math.Max(lastWall, remote.WallTime), physicalNow);

            long newCounter;
            if (newWall == lastWall && newWall == remote.WallTime)
            {
                newCounter = (long)Math.Max(_counter, remote.Counter) + 1;
            }
            else if (newWall == lastWall)
            {
                newCounter = (long)_counter + 1;
            }
            else if (newWall == remote.WallTime)
            {
                newCounter = (long)remote.Counter + 1;
            }
            else
            {
                newCounter = 0;
            }

            return Commit(newWall, newCounter);
        }
    }

    private BsyncHlcTimestamp Commit(long wall, long counter)
    {
        if (counter > BsyncHlcTimestamp.MaxCounter)
        {
            // Borrow from the physical component rather than overflow the logical one.
            wall++;
            counter = 0;
        }

        if (wall > BsyncHlcTimestamp.MaxWallTime)
        {
            throw new OverflowException("The hybrid logical clock has exceeded its maximum wall time.");
        }

        _wallTime = wall;
        _counter = (int)counter;
        return new BsyncHlcTimestamp(_wallTime, _counter, Node);
    }
}
