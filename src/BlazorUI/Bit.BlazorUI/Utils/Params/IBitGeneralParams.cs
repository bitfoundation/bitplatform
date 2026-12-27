namespace Bit.BlazorUI;

/// <summary>
/// A params object that every component of a generic type reads, whatever its type arguments, beside the generic params
/// object of the component's own: a <see cref="BitDropdownParams"/> beside a
/// <see cref="BitDropdownParams{TItem, TValue}"/>. Both have the same name and the same class name.
/// </summary>
/// <remarks>
/// A component holds one params object, so <see cref="BitParamsScope"/> merges the two into one of the component's own type.
/// The class has a <c>For</c> method, generic over the type arguments of the component, that makes that object out of what
/// it holds, which the source generator calls in the code it writes for the component.
/// </remarks>
internal interface IBitGeneralParams : IBitComponentParams
{
}
