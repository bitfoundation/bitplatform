namespace Bit.BlazorUI;

/// <summary>
/// A part of a filter tree: a condition (<see cref="BitDataGridFilterDescriptor"/>) or a group of parts
/// (<see cref="BitDataGridFilterGroup"/>). Those two are the only kinds of node there are.
/// </summary>
/// <remarks>
/// A tree is evaluated, validated, described and written as JSON by <see cref="BitDataGridFilter"/>, and edited by
/// the <c>BitFilterBuilder</c> component.
/// </remarks>
public abstract class BitDataGridFilterNode
{
    // Only the two kinds of this assembly derive from it, so every reader of a tree knows each node it can meet.
    internal BitDataGridFilterNode() { }
}
