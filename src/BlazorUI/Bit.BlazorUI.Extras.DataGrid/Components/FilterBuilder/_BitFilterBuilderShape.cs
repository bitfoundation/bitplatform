namespace Bit.BlazorUI;

// What the value of a condition is by its operator: none, one value, a set of them or the two bounds of a range. Not nested
// in the component: a nested enum is kept for reflection with it, and brings Enum.GetValues into a Native AOT app's warnings.
internal enum _BitFilterBuilderShape
{
    None,
    Single,
    Set,
    Range,
}
