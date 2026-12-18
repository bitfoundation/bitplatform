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
        ParamsType = typeof(IBitComponentParams);
    }

    private protected BitDeferredParams(string? name, Func<IBitComponentParams> factory, Type paramsType)
    {
        ArgumentNullException.ThrowIfNull(factory);

        _name = string.IsNullOrWhiteSpace(name) ? null : name;
        _factory = factory;
        ParamsType = paramsType;
    }



    /// <summary>
    /// The name of the params object the factory makes, which the components reading it ask for.
    /// </summary>
    public string Name => _name ?? Make().Name;

    /// <summary>
    /// The type the params object is declared to be, or <see cref="IBitComponentParams"/> where only its name is known.
    /// </summary>
    internal Type ParamsType { get; }

    /// <summary>
    /// Whether the factory has made the params object.
    /// </summary>
    internal bool IsMade => Volatile.Read(ref _isMade);



    /// <summary>
    /// The params object the factory made, made on the first call.
    /// </summary>
    internal IBitComponentParams Make()
    {
        if (Volatile.Read(ref _isMade)) return _value!;

        // A BitParams of a server app may be shared by the circuits rendering at the same time, and the factory still
        // runs once.
        lock (LazyInitializer.EnsureInitialized(ref _syncLock))
        {
            if (_isMade) return _value!;

            var value = _factory() ?? throw new InvalidOperationException($"The factory of the {nameof(BitDeferredParams)} named '{_name}' made no params object.");

            if (value is BitDeferredParams deferred) value = deferred.Make();

            if (_name is not null && string.Equals(value.Name, _name, StringComparison.OrdinalIgnoreCase) is false)
            {
                throw new InvalidOperationException($"The {nameof(BitDeferredParams)} named '{_name}' made a {value.GetType().Name}, whose name is '{value.Name}', so the components that read it would never get it. Name it after the params object its factory makes: {value.GetType().Name}.ParamName.");
            }

            _value = value;
            Volatile.Write(ref _isMade, true);

            return value;
        }
    }
}



/// <summary>
/// A params object for <see cref="BitParams"/> that its factory makes only when the first component reading it asks for
/// it, so the params of a component no page renders are never made (see <see cref="BitDeferredParams"/>).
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
    public BitDeferredParams(Func<TParams> factory) : base(_paramName, factory, typeof(TParams)) { }



    private static string? ReadParamName()
    {
        var field = typeof(TParams).GetField("ParamName", BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy);

        if (field is null || field.FieldType != typeof(string)) return null;

        return (field.IsLiteral ? field.GetRawConstantValue() : field.GetValue(null)) as string;
    }
}
