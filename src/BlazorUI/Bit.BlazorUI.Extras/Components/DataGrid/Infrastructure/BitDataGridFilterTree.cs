using System.Diagnostics.CodeAnalysis;

namespace Bit.BlazorUI;

/// <summary>
/// A filter tree made ready to apply over rows of <typeparamref name="TItem"/>: every condition resolved to the property
/// it reads and its values coerced once, everything incomplete left out, the limits of
/// <see cref="BitDataGridFilter.MaxDepth"/> and <see cref="BitDataGridFilter.MaxNodes"/> enforced. A tree with nothing
/// left to apply prepares to null.
/// </summary>
internal abstract class BitDataGridFilterTree<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TItem>
{
    /// <summary>Prepares a tree whose conditions name the fields given, each read through its path and by the operators
    /// it allows.</summary>
    public static BitDataGridFilterTree<TItem>? Prepare(BitDataGridFilterNode? root, IEnumerable<BitDataGridFilterField> fields)
    {
        ArgumentNullException.ThrowIfNull(fields);

        var byId = BitDataGridFilterField.ById(fields);
        var count = 0;
        return Prepare(root, byId, new(StringComparer.Ordinal), depth: 1, ref count);
    }

    /// <summary>
    /// Reads a condition against its field and the property the field's path names. Returns null when it can be applied,
    /// with <paramref name="prepared"/> set, otherwise what keeps it from being applied. <paramref name="accessors"/>
    /// keeps the properties already resolved, by field id.
    /// </summary>
    public static BitDataGridFilterIssueKind? TryPrepare(BitDataGridFilterDescriptor descriptor, Dictionary<string, BitDataGridFilterField> fields,
        Dictionary<string, BitDataGridPropertyAccessor<TItem>?> accessors, out Condition? prepared)
    {
        prepared = null;
        if (string.IsNullOrWhiteSpace(descriptor.ColumnId)) return BitDataGridFilterIssueKind.MissingField;
        if (fields.TryGetValue(descriptor.ColumnId, out var field) is false) return BitDataGridFilterIssueKind.UnknownField;

        if (accessors.TryGetValue(field.Id, out var accessor) is false)
        {
            BitDataGridPropertyAccessor<TItem>.TryFor(field.Path ?? field.Id, out accessor);
            accessors[field.Id] = accessor;
        }

        if (accessor is null) return BitDataGridFilterIssueKind.UnknownProperty;

        var issue = BitDataGridFilterCondition.TryRead(descriptor, field, accessor.PropertyType, accessor.ValueCanBeNull, out var condition);
        if (condition is not null) prepared = new(accessor, condition, field.ShownText);
        return issue;
    }

    private static BitDataGridFilterTree<TItem>? Prepare(BitDataGridFilterNode? node, Dictionary<string, BitDataGridFilterField> fields,
        Dictionary<string, BitDataGridPropertyAccessor<TItem>?> accessors, int depth, ref int count)
    {
        if (node is null || ++count > BitDataGridFilter.MaxNodes) return null;

        if (node is BitDataGridFilterDescriptor descriptor)
        {
            TryPrepare(descriptor, fields, accessors, out var condition);
            return condition;
        }

        if (node is not BitDataGridFilterGroup group || depth > BitDataGridFilter.MaxDepth || group.Children is not { } children) return null;

        List<BitDataGridFilterTree<TItem>>? kept = null;
        foreach (var child in children)
        {
            if (count >= BitDataGridFilter.MaxNodes) break;
            if (Prepare(child, fields, accessors, depth + 1, ref count) is { } prepared) (kept ??= []).Add(prepared);
        }

        return kept is null ? null : new Group(group.Logic, group.Negated, [.. kept]);
    }

    /// <summary>How many conditions the tree applies.</summary>
    public abstract int ConditionCount { get; }

    /// <summary>The tree as a test of one row, run with nothing more to prepare and nothing allocated.</summary>
    public abstract Func<TItem, bool> Compile();

    /// <param name="shownText">What a text operator matches in place of the value's own text (see
    /// <see cref="BitDataGridFilterField.ShownText"/>). A row with no value still has none, whatever it is shown by.</param>
    internal sealed class Condition(BitDataGridPropertyAccessor<TItem> accessor, BitDataGridFilterCondition condition, Func<object?, string>? shownText) : BitDataGridFilterTree<TItem>
    {
        public BitDataGridPropertyAccessor<TItem> Accessor { get; } = accessor;

        public BitDataGridFilterCondition Read { get; } = condition;

        public override int ConditionCount => 1;

        public override Func<TItem, bool> Compile()
        {
            var accessor = Accessor;
            var read = Read;
            if (shownText is { } shown && BitDataGridFilterCondition.IsText(read.Operator))
            {
                return item => read.Matches(accessor.GetValue(item) is { } value ? shown(value) : null);
            }

            return item => read.Matches(accessor.GetValue(item));
        }
    }

    internal sealed class Group(BitDataGridFilterLogic logic, bool negated, BitDataGridFilterTree<TItem>[] children) : BitDataGridFilterTree<TItem>
    {
        public BitDataGridFilterLogic Logic { get; } = logic;

        public bool Negated { get; } = negated;

        public BitDataGridFilterTree<TItem>[] Children { get; } = children;

        public override int ConditionCount => Children.Sum(c => c.ConditionCount);

        public override Func<TItem, bool> Compile()
        {
            var tests = Array.ConvertAll(Children, c => c.Compile());
            var any = Logic is BitDataGridFilterLogic.Or;
            var negated = Negated;

            if (tests.Length == 1)
            {
                var only = tests[0];
                return negated ? item => only(item) is false : only;
            }

            return item =>
            {
                var result = any is false;
                foreach (var test in tests)
                {
                    if (test(item) == any)
                    {
                        result = any;
                        break;
                    }
                }

                return result != negated;
            };
        }
    }
}
