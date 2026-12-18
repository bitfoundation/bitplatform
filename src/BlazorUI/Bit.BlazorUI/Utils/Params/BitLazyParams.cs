using System.Diagnostics.CodeAnalysis;
using System.Reflection;

namespace Bit.BlazorUI;

/// <summary>
/// A params object for <see cref="BitParams"/> that is made by its factory only when the first component of its kind
/// under the <see cref="BitParams"/> asks for it, so the params of the components a page never renders cost nothing.
/// </summary>
/// <typeparam name="TParams">The type of the params object the factory makes, such as <see cref="BitButtonParams"/>.</typeparam>
public sealed class BitLazyParams<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicFields)] TParams> : IBitComponentParams, IBitLazyParams
    where TParams : class, IBitComponentParams
{
    // The name every params object of the type has (its ParamName), read once rather than made of an instance.
    private static readonly string? _typeName = typeof(TParams).GetField("ParamName", BindingFlags.Public | BindingFlags.Static)?.GetRawConstantValue() as string;

    private readonly Func<TParams> _factory;
    private TParams? _value;



    public BitLazyParams(Func<TParams> factory)
    {
        _factory = factory ?? throw new ArgumentNullException(nameof(factory));
    }



    public string Name => _typeName ?? Value.Name;

    Type IBitLazyParams.ParamsType => typeof(TParams);

    IBitComponentParams IBitLazyParams.Value => Value;

    private TParams Value => _value ??= _factory();
}



/// <summary>
/// A params object made only when it is first asked for (see <see cref="BitLazyParams{TParams}"/>).
/// </summary>
internal interface IBitLazyParams
{
    Type ParamsType { get; }

    IBitComponentParams Value { get; }
}
