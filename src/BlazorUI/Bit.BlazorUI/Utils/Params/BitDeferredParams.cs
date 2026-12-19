using System.Diagnostics.CodeAnalysis;
using System.Reflection;

namespace Bit.BlazorUI;

/// <summary>
/// A params object for <see cref="BitParams"/> that its factory makes only when the first component reading params of
/// its name asks for them, so the params of a component no page renders are never made.
/// </summary>
/// <remarks>
/// It holds the params object's name and a factory, and nothing of the params type itself: the name is a constant the
/// compiler writes in place (<c>BitMarkdownViewerParams.ParamName</c>), and the body of the factory runs only once a
/// component asks for it. So an app can set the params of a component whose assembly Blazor WebAssembly loads lazily
/// (BlazorWebAssemblyLazyLoad) in a <see cref="BitParams"/> it renders at startup:
/// <code>
/// new BitDeferredParams(BitMarkdownViewerParams.ParamName, () => new BitMarkdownViewerParams { ... })
/// </code>
/// Where that assembly is loaded anyway, <see cref="BitDeferredParams{TParams}"/> reads the name off the type.
/// <br />
/// The factory runs once, and the object it makes stands for this one from then on, merged like any other params
/// object. A <see cref="BitParams"/> rendered again with this very object sees no change, so a factory that reads
/// state of the app is not run again when that state changes: hand the <see cref="BitParams"/> a new
/// <see cref="BitDeferredParams"/> instead.
/// </remarks>
public class BitDeferredParams : IBitComponentParams
{
    private readonly string? _name;
    private readonly Func<IBitComponentParams> _factory;

    private IBitComponentParams? _value;
    private bool _isMade;
    private object? _syncLock;

    // What the factory returned, which is the params object itself unless it is another BitDeferredParams, and whether
    // the factory is running on the thread holding the lock - which only a factory reading this very object can see.
    private object? _made;
    private bool _hasRun;
    private bool _isRunning;



    /// <summary>
    /// A params object of the given name, made by the factory the first time a component asks for it.
    /// </summary>
    /// <param name="name">The name of the params object the factory makes: its ParamName, such as <c>BitButtonParams.ParamName</c>.</param>
    /// <param name="factory">Makes the params object, once.</param>
    public BitDeferredParams(string name, Func<IBitComponentParams> factory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(factory);

        _name = name;
        _factory = factory;
    }

    private protected BitDeferredParams(Func<IBitComponentParams> factory, string? name)
    {
        ArgumentNullException.ThrowIfNull(factory);

        _name = string.IsNullOrWhiteSpace(name) ? null : name;
        _factory = factory;
    }



    /// <summary>
    /// The name of the params object the factory makes, which the components reading it ask for.
    /// </summary>
    public string Name => _name ?? Make().Name;

    /// <summary>
    /// Whether the factory has made the params object.
    /// </summary>
    internal bool IsMade => Volatile.Read(ref _isMade);



    /// <summary>
    /// The params object the factory made, made on the first call.
    /// </summary>
    /// <remarks>
    /// A factory may hand back another <see cref="BitDeferredParams"/>, which stands for what its own factory makes. Each
    /// factory runs under the lock of its own object alone, never inside another one's, so two threads making the same
    /// objects from opposite ends cannot wait on each other; and a factory that hands back an object it was reached from,
    /// or that reads the name of the very object it makes, is reported rather than run again until the stack runs out.
    /// </remarks>
    internal IBitComponentParams Make()
    {
        if (Volatile.Read(ref _isMade)) return _value!;

        var made = RunFactory();
        HashSet<BitDeferredParams>? reached = null;

        while (made is BitDeferredParams deferred)
        {
            if (ReferenceEquals(deferred, this) || (reached ??= new(ReferenceEqualityComparer.Instance)).Add(deferred) is false)
            {
                throw new InvalidOperationException($"The factory of the {nameof(BitDeferredParams)} named '{_name}' hands back a {nameof(BitDeferredParams)} that leads back to one it was reached from, so no params object is ever made. Make the params object in the factory itself.");
            }

            made = deferred.RunFactory();
        }

        var value = (IBitComponentParams)made!;

        // What it made stands for every object of the chain, so it is held to the name of each that has one, this one first.
        EnsureNamed(value);

        if (reached is not null)
        {
            foreach (var deferred in reached)
            {
                deferred.EnsureNamed(value);
            }
        }

        lock (LazyInitializer.EnsureInitialized(ref _syncLock))
        {
            if (_isMade is false)
            {
                _value = value;
                Volatile.Write(ref _isMade, true);
            }

            return _value!;
        }
    }



    private void EnsureNamed(IBitComponentParams value)
    {
        if (_name is null || string.Equals(value.Name, _name, StringComparison.OrdinalIgnoreCase)) return;

        throw new InvalidOperationException($"The {nameof(BitDeferredParams)} named '{_name}' made a {value.GetType().Name}, whose name is '{value.Name}', so the components that read it would never get it. Name it after the params object its factory makes: {value.GetType().Name}.ParamName.");
    }

    /// <summary>
    /// Runs the factory once, and answers what it returned: a params object, or another <see cref="BitDeferredParams"/>.
    /// </summary>
    private object RunFactory()
    {
        // A BitParams of a server app may be shared by the circuits rendering at the same time, and the factory still
        // runs once.
        lock (LazyInitializer.EnsureInitialized(ref _syncLock))
        {
            if (_hasRun) return _made!;

            // The lock lets the thread holding it in again, which only the factory itself can be on.
            if (_isRunning)
            {
                throw new InvalidOperationException($"The factory of the {nameof(BitDeferredParams)} named '{_name}' reads the very {nameof(BitDeferredParams)} it makes the params object of - its Name, which a type without a ParamName is made to answer - so no params object is ever made. Give it a name, or make the params object without reading it.");
            }

            _isRunning = true;

            try
            {
                _made = _factory() ?? throw new InvalidOperationException($"The factory of the {nameof(BitDeferredParams)} named '{_name}' made no params object.");
            }
            finally
            {
                _isRunning = false;
            }

            _hasRun = true;

            return _made;
        }
    }
}



/// <summary>
/// A params object for <see cref="BitParams"/> that its factory makes only when the first component reading params of
/// its name asks for them, so the params of a component no page renders are never made (see <see cref="BitDeferredParams"/>).
/// </summary>
/// <remarks>
/// The name is read off the type's ParamName constant, so the method creating it needs the assembly of
/// <typeparamref name="TParams"/> loaded: for the params of a component whose assembly is loaded lazily, use
/// <see cref="BitDeferredParams(string, Func{IBitComponentParams})"/> with the ParamName. A type without a ParamName
/// is made at once, to read its name off the object.
/// </remarks>
/// <typeparam name="TParams">The type of the params object the factory makes, such as <see cref="BitButtonParams"/>.</typeparam>
public sealed class BitDeferredParams<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicFields)] TParams> : BitDeferredParams
    where TParams : class, IBitComponentParams
{
    // Read once per type rather than off an instance, which would have to be made for it.
    private static readonly string? _paramName = ReadParamName();



    /// <summary>
    /// A params object made by the factory the first time a component asks for it.
    /// </summary>
    /// <param name="factory">Makes the params object, once.</param>
    public BitDeferredParams(Func<TParams> factory) : base(factory, _paramName) { }



    private static string? ReadParamName()
    {
        var field = typeof(TParams).GetField("ParamName", BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy);

        if (field is null || field.FieldType != typeof(string)) return null;

        return (field.IsLiteral ? field.GetRawConstantValue() : field.GetValue(null)) as string;
    }
}
