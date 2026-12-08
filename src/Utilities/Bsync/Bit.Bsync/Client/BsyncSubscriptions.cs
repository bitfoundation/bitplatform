
namespace Bit.Bsync;

/// <summary>
/// The sync-rule subscriptions of a collection's replicas (C1): which server-defined rules, with which parameters, the
/// replica holds. Changes take effect at the next sync (requested at once): a new subscription downloads its documents, and
/// a dropped one evicts the documents no other subscription holds. Progress is kept per subscription in the replica's
/// checkpoint, so subscriptions survive restarts until changed.
/// </summary>
/// <remarks>
/// <see cref="Subscribe"/> and <see cref="Unsubscribe"/> change the subscriptions the replica already holds;
/// <see cref="Set"/> replaces them. Upload local changes before unsubscribing: an evicted document with changes not yet
/// uploaded is hidden and parked as <c>forbidden</c>, like any document that leaves the caller's view.
/// </remarks>
public class BsyncSubscriptions
{
    private readonly Lock _gate = new();
    private readonly List<BsyncSubscription> _adds = [];
    private readonly List<BsyncSubscription> _removes = [];
    private readonly HashSet<BsyncSubscription> _refused = [];
    private List<BsyncSubscription>? _replace;
    private IReadOnlyList<BsyncSubscription> _held = [];

    /// <summary>Raised after every change, so the session can sync.</summary>
    public event Action? Changed;

    /// <summary>The subscriptions the replica holds or will hold at the next sync.</summary>
    public IReadOnlyList<BsyncSubscription> Current
    {
        get
        {
            lock (_gate)
            {
                return Desired(_held);
            }
        }
    }

    /// <summary>
    /// Subscriptions the server refused (the caller may not hold them, or no longer may). They are not pulled again until
    /// subscribed again; a refused subscription the replica held is evicted through a reset of the replica.
    /// </summary>
    public IReadOnlyList<BsyncSubscription> Refused
    {
        get
        {
            lock (_gate)
            {
                return [.. _refused];
            }
        }
    }

    /// <summary>Holds <paramref name="rule"/> with <paramref name="parameter"/> (none for a rule bound to the caller).</summary>
    public void Subscribe(string rule, string? parameter = null) => Change(new BsyncSubscription(rule, parameter), add: true);

    /// <summary>Stops holding <paramref name="rule"/> with <paramref name="parameter"/>.</summary>
    public void Unsubscribe(string rule, string? parameter = null) => Change(new BsyncSubscription(rule, parameter), add: false);

    /// <summary>Holds exactly <paramref name="subscriptions"/>.</summary>
    public void Set(IEnumerable<BsyncSubscription> subscriptions)
    {
        ArgumentNullException.ThrowIfNull(subscriptions);
        lock (_gate)
        {
            _replace = [.. subscriptions.Distinct()];
            _adds.Clear();
            _removes.Clear();
            _refused.Clear();
        }

        Changed?.Invoke();
    }

    private void Change(BsyncSubscription subscription, bool add)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(subscription.Rule);
        lock (_gate)
        {
            (add ? _removes : _adds).Remove(subscription);
            if (add)
            {
                _refused.Remove(subscription);
            }

            var list = add ? _adds : _removes;
            if (!list.Contains(subscription))
            {
                list.Add(subscription);
            }
        }

        Changed?.Invoke();
    }

    /// <summary>The desired set given what the replica holds; called by the transport before each pull.</summary>
    internal IReadOnlyList<BsyncSubscription> Desired(IReadOnlyList<BsyncSubscription> held)
    {
        lock (_gate)
        {
            IEnumerable<BsyncSubscription> desired = _replace ?? held;
            return [.. desired.Concat(_adds).Except(_removes).Except(_refused).Distinct()];
        }
    }

    /// <summary>Records a refusal by the server.</summary>
    internal void Refuse(BsyncSubscription subscription)
    {
        lock (_gate)
        {
            _refused.Add(subscription);
        }
    }

    /// <summary>Records what the replica now holds; pending changes stay until the state that includes them is stored.</summary>
    internal void Held(IReadOnlyList<BsyncSubscription> held)
    {
        lock (_gate)
        {
            _held = held;
        }
    }
}
