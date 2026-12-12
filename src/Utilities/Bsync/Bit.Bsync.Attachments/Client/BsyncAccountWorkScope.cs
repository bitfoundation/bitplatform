
namespace Bit.Bsync;

/// <summary>A fresh account resource lifetime. Never share this scope across accounts or release it before its readers finish.</summary>
public sealed class BsyncAccountWorkScope : IAsyncDisposable
{
    private readonly List<(string Name, IAsyncDisposable Value)> _resources = [];
    private IAsyncDisposable? _access;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly bool _exclusive;
    internal BsyncAccountWorkScope(BsyncAccountScope account, IAsyncDisposable access, bool exclusive) { Account = account; _access = access; _exclusive = exclusive; }
    internal void RequireMaintenance()
    {
        ObjectDisposedException.ThrowIf(_access is null, this);
        if (!_exclusive) throw new InvalidOperationException("Reconciliation requires an exclusive account maintenance scope.");
    }
    internal void Add(string name, IAsyncDisposable value) { ArgumentNullException.ThrowIfNull(value); _resources.Add((name, value)); }
    /// <summary>The sole account authorized for this local resource scope.</summary>
    public BsyncAccountScope Account { get; }
    /// <summary>Returns a registered resource; callers must stop using it before scope disposal.</summary>
    public T Get<T>(string name) where T : class, IAsyncDisposable
    {
        ObjectDisposedException.ThrowIf(_access is null, this);
        return _resources.Single(r => r.Name == name).Value as T ?? throw new InvalidOperationException("Registered resource type mismatch.");
    }
    /// <summary>Joins resources in reverse order. A failing close retains account ownership; retry disposal to finish.</summary>
    public async ValueTask DisposeAsync()
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            while (_resources.Count > 0)
            {
                await _resources[^1].Value.DisposeAsync().ConfigureAwait(false);
                _resources.RemoveAt(_resources.Count - 1);
            }
            if (_access is { } access) await access.DisposeAsync().ConfigureAwait(false);
            _access = null;
        }
        finally { _gate.Release(); }
    }
}
