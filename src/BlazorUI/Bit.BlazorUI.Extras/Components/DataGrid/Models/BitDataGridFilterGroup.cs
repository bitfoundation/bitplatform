namespace Bit.BlazorUI;

/// <summary>
/// A group of a filter tree: conditions (<see cref="BitDataGridFilterDescriptor"/>) and other groups, combined by
/// <see cref="Logic"/>. The root of every filter is a group, so a filter of one condition is a group of one, and an
/// empty group is no filter at all.
/// </summary>
/// <remarks>
/// <para>A condition that is not complete - no field, an operator of <see cref="BitDataGridFilterOperator.Unspecified"/>,
/// no value for an operator that needs one, a value that cannot be of the field's type - is left out, never read as
/// false, and so is a group with nothing left in it. That keeps a condition that is still being filled in from hiding
/// every row.</para>
/// <para>The order of <see cref="Children"/> is the order they are shown in, and never changes which rows match.</para>
/// </remarks>
public sealed class BitDataGridFilterGroup : BitDataGridFilterNode
{
    /// <summary>The conditions and the groups this group holds, in the order they are shown.</summary>
    public List<BitDataGridFilterNode> Children { get; set; } = [];

    /// <summary>How the parts are combined: a row matches every one of them (<see cref="BitDataGridFilterLogic.And"/>,
    /// the default) or any of them (<see cref="BitDataGridFilterLogic.Or"/>).</summary>
    public BitDataGridFilterLogic Logic { get; set; }

    /// <summary>Whether the group matches the rows its parts do not: NOT ( ... ). A group with nothing in it to apply
    /// is no filter whether it is negated or not.</summary>
    public bool Negated { get; set; }
}
