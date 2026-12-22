namespace Bit.Bsync;

/// <summary>
/// The sync-rule subscriptions of a collection's replicas (C1): which server-defined rules, with which parameters, the
/// replica holds. Changes take effect at the next sync (requested at once): a new subscription downloads its documents, and
/// a dropped one evicts the documents no other subscription holds. Progress is kept per subscription in the replica's
/// checkpoint, so subscriptions survive restarts until changed.
/// </summary>
/// <remarks>
/// <para><see cref="Subscribe"/> and <see cref="Unsubscribe"/> change the subscriptions the replica already holds;
/// <see cref="Set"/> replaces them. Upload local changes before unsubscribing: an evicted document with changes not yet
/// uploaded is hidden and parked as <c>forbidden</c>, like any document that leaves the caller's view.</para>
/// <para>Each account's replica holds its own subscriptions. Changes, refusals, <see cref="Current"/> and
/// <see cref="Refused"/> belong to the account whose replica is open; changes made while no replica is open apply to the
/// next account whose replica opens, not to another account synced in the background meanwhile.</para>
/// <para>A replica holds at most <see cref="MaxSubscriptions"/> subscriptions per collection: every pull names the others
/// it holds, and the server refuses a pull that names more (protocol section 8).</para>
/// </remarks>
public class BsyncSubscriptions
{
    /// <summary>
    /// The most distinct subscriptions a collection's replica may hold (<see cref="Current"/>): 256. Each pull names the
    /// subscription it pulls and, as <see cref="BsyncPullRequest.Also"/>, the others the replica holds; a pull that leaves a
    /// dropped subscription names all of them, and the server refuses a pull whose <c>also</c> names more than 256 (protocol
    /// section 8). <see cref="Subscribe"/> and <see cref="Set"/> refuse more at once instead of failing every later sync.
    /// </summary>
    public static int MaxSubscriptions { get; } = 256;

    private const string Unbound = "";

    private readonly Lock _gate = new();
    private readonly Dictionary<string, Pending> _accounts = new(StringComparer.Ordinal);

    /// <summary>Raised after every change, so the session can sync; a call that changes nothing (subscribing again to what is
    /// already subscribed, setting the same set again) does not raise it.</summary>
    public event Action? Changed;

    /// <summary>The account whose replica is open, as the session reports it; null outside a session.</summary>
    internal Func<string?>? ActiveAccount { get; set; }

    /// <summary>The subscriptions the replica holds or will hold at the next sync.</summary>
    public IReadOnlyList<BsyncSubscription> Current
    {
        get
        {
            var key = Active();
            lock (_gate)
            {
                return Of(key).Desired(null);
            }
        }
    }

    /// <summary>
    /// Subscriptions the server refused (the caller may not hold them, or no longer may), and subscriptions the replica could
    /// not hold: added while the subscriptions it holds were not known yet (no replica open, or before its first pull after
    /// a restart) and found beyond <see cref="MaxSubscriptions"/> at the next sync, the latest additions first. They are not
    /// pulled again until subscribed again (which then refuses at once while the replica is full); a refused subscription the
    /// replica held is evicted through a reset of the replica.
    /// </summary>
    public IReadOnlyList<BsyncSubscription> Refused
    {
        get
        {
            var key = Active();
            lock (_gate)
            {
                return [.. Of(key).Refused];
            }
        }
    }

    /// <summary>Holds <paramref name="rule"/> with <paramref name="parameter"/> (none for a rule bound to the caller).</summary>
    /// <exception cref="InvalidOperationException">The replica would hold more than <see cref="MaxSubscriptions"/> subscriptions;
    /// nothing changes.</exception>
    public void Subscribe(string rule, string? parameter = null) => Change(new BsyncSubscription(rule, parameter), add: true);

    /// <summary>Stops holding <paramref name="rule"/> with <paramref name="parameter"/>.</summary>
    public void Unsubscribe(string rule, string? parameter = null) => Change(new BsyncSubscription(rule, parameter), add: false);

    /// <summary>Holds exactly <paramref name="subscriptions"/>.</summary>
    /// <exception cref="ArgumentException"><paramref name="subscriptions"/> names more than <see cref="MaxSubscriptions"/>
    /// distinct subscriptions; nothing changes.</exception>
    public void Set(IEnumerable<BsyncSubscription> subscriptions)
    {
        ArgumentNullException.ThrowIfNull(subscriptions);
        List<BsyncSubscription> distinct = [.. subscriptions.Distinct()];
        if (distinct.Count > MaxSubscriptions)
        {
            throw new ArgumentException($"A collection's replica holds at most {MaxSubscriptions} subscriptions; {distinct.Count} were given.", nameof(subscriptions));
        }

        var key = Active();
        bool changed;
        lock (_gate)
        {
            changed = Of(key).Set(distinct);
        }

        if (changed)
        {
            Changed?.Invoke();
        }
    }

    private void Change(BsyncSubscription subscription, bool add)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(subscription.Rule);
        var key = Active();
        bool changed;
        lock (_gate)
        {
            var pending = Of(key);
            if (add && pending.Desired(null) is var desired && desired.Count >= MaxSubscriptions && !desired.Contains(subscription))
            {
                throw new InvalidOperationException($"A collection's replica holds at most {MaxSubscriptions} subscriptions; unsubscribe one first.");
            }

            changed = pending.Change(subscription, add);
        }

        if (changed)
        {
            Changed?.Invoke();
        }
    }

    /// <summary>
    /// The desired set of <paramref name="account"/>'s replica given what it holds; called by the transport before each
    /// pull. Changes made while no replica was open are taken over by the account whose replica the session opens next
    /// (without a session, by the first account that asks).
    /// </summary>
    internal IReadOnlyList<BsyncSubscription> Desired(string? account, IReadOnlyList<BsyncSubscription> held)
    {
        var key = account ?? Unbound;

        // Read outside the gate (see Active). Another account's replica may sync in the background while none is open.
        var adopt = key != Unbound && (ActiveAccount is not { } active || active() == key);
        lock (_gate)
        {
            var pending = Of(key);
            if (adopt && _accounts.Remove(Unbound, out var unbound))
            {
                pending.Adopt(unbound);
            }

            // Additions checked against a set the replica was not known to hold (Held is empty until the first pull of a
            // replica) may not fit: the latest are refused rather than failing every pull, which would block uploads too.
            pending.RefuseOverflow(held);
            return pending.Desired(held);
        }
    }

    /// <summary>
    /// The subscriptions <paramref name="account"/>'s replica holds or will hold at its next sync, as <see cref="Current"/>
    /// for that account (the subscriptions a multiplexed hint stream names, C1); changes made while no replica is open are
    /// not taken over by asking.
    /// </summary>
    internal IReadOnlyList<BsyncSubscription> For(string? account)
    {
        lock (_gate)
        {
            return _accounts.TryGetValue(account ?? Unbound, out var pending) ? pending.Desired(null) : [];
        }
    }

    /// <summary>Records a refusal by <paramref name="account"/>'s server.</summary>
    internal void Refuse(string? account, BsyncSubscription subscription)
    {
        lock (_gate)
        {
            Of(account ?? Unbound).Refused.Add(subscription);
        }
    }

    /// <summary>
    /// Raised after a replica's held subscriptions changed (a pull stored a new set), so a multiplexed hint stream names what
    /// the replica holds now (C1).
    /// </summary>
    internal event Action? HeldChanged;

    /// <summary>Records what <paramref name="account"/>'s replica now holds; pending changes stay until the state that includes them is stored.</summary>
    internal void Held(string? account, IReadOnlyList<BsyncSubscription> held)
    {
        bool changed;
        lock (_gate)
        {
            var pending = Of(account ?? Unbound);
            changed = !pending.Held.ToHashSet().SetEquals(held);
            pending.Held = held;
        }

        if (changed)
        {
            HeldChanged?.Invoke();
        }
    }

    // Read outside the gate: it asks the service provider for the session.
    private string Active() => ActiveAccount?.Invoke() ?? Unbound;

    private Pending Of(string key)
    {
        if (!_accounts.TryGetValue(key, out var pending))
        {
            _accounts[key] = pending = new Pending();
        }

        return pending;
    }

    /// <summary>One account's changes not yet stored in its replica, its refusals, and what its replica holds.</summary>
    private sealed class Pending
    {
        private readonly List<BsyncSubscription> _adds = [];
        private readonly List<BsyncSubscription> _removes = [];
        private List<BsyncSubscription>? _replace;

        public HashSet<BsyncSubscription> Refused { get; } = [];

        public IReadOnlyList<BsyncSubscription> Held { get; set; } = [];

        public IReadOnlyList<BsyncSubscription> Desired(IReadOnlyList<BsyncSubscription>? held)
        {
            IEnumerable<BsyncSubscription> desired = _replace ?? held ?? Held;
            return [.. desired.Concat(_adds).Except(_removes).Except(Refused).Distinct()];
        }

        /// <summary>Refuses the latest additions that make the replica hold more than <see cref="MaxSubscriptions"/>.</summary>
        public void RefuseOverflow(IReadOnlyList<BsyncSubscription> held)
        {
            var excess = Desired(held).Count - MaxSubscriptions;
            if (excess <= 0)
            {
                return;
            }

            // Only an addition outside the base set leaves the desired set when refused; one the base holds would be evicted.
            var kept = (_replace ?? held).ToHashSet();
            for (var i = _adds.Count - 1; i >= 0 && excess > 0; i--)
            {
                if (!kept.Contains(_adds[i]) && !_removes.Contains(_adds[i]) && Refused.Add(_adds[i]))
                {
                    excess--;
                }
            }
        }

        // Both return whether the pending state changed.
        public bool Set(List<BsyncSubscription> subscriptions)
        {
            var changed = _replace is null || !_replace.ToHashSet().SetEquals(subscriptions) || _adds.Count > 0 || _removes.Count > 0 || Refused.Count > 0;
            _replace = subscriptions;
            _adds.Clear();
            _removes.Clear();
            Refused.Clear();
            return changed;
        }

        public bool Change(BsyncSubscription subscription, bool add)
        {
            var changed = (add ? _removes : _adds).Remove(subscription);
            if (add)
            {
                changed |= Refused.Remove(subscription);
            }

            var list = add ? _adds : _removes;
            if (!list.Contains(subscription))
            {
                list.Add(subscription);
                changed = true;
            }

            return changed;
        }

        // Replays the changes made while no replica was open, in effect order: a replacement first, then the edits.
        public void Adopt(Pending unbound)
        {
            if (unbound._replace is { } replace)
            {
                Set(replace);
            }

            foreach (var subscription in unbound._removes)
            {
                Change(subscription, add: false);
            }

            foreach (var subscription in unbound._adds)
            {
                Change(subscription, add: true);
            }
        }
    }
}
