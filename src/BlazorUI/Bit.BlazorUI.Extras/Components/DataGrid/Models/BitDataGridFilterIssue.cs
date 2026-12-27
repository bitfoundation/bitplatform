namespace Bit.BlazorUI;

/// <summary>A problem <see cref="BitDataGridFilter.Validate{TItem}"/> found in a filter tree. Evaluating the tree leaves the
/// part out, so an issue says why a part does not filter, never that the tree cannot be applied.</summary>
public sealed class BitDataGridFilterIssue
{
    internal BitDataGridFilterIssue(BitDataGridFilterNode node, BitDataGridFilterIssueKind kind)
    {
        Node = node;
        Kind = kind;
    }

    /// <summary>What is wrong.</summary>
    public BitDataGridFilterIssueKind Kind { get; }

    /// <summary>The condition or the group the problem is in.</summary>
    public BitDataGridFilterNode Node { get; }
}
