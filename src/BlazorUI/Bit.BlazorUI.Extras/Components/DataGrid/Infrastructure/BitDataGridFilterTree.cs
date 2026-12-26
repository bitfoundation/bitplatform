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
    /// <summary>Prepares a tree, reading each condition's field through <paramref name="resolve"/>: the property a field
    /// id stands for, or null for one that is not allowed.</summary>
    public static BitDataGridFilterTree<TItem>? Prepare(BitDataGridFilterNode? root, Func<string, BitDataGridPropertyAccessor<TItem>?> resolve)
    {
        var count = 0;
        return Prepare(root, resolve, depth: 1, ref count);
    }

    /// <summary>Prepares a tree whose conditions name the fields given, each read through its path.</summary>
    public static BitDataGridFilterTree<TItem>? Prepare(BitDataGridFilterNode? root, IEnumerable<BitDataGridFilterField> fields)
    {
        ArgumentNullException.ThrowIfNull(fields);

        var byId = BitDataGridFilterField.ById(fields);
        var accessors = new Dictionary<string, BitDataGridPropertyAccessor<TItem>?>(StringComparer.Ordinal);
        return Prepare(root, id =>
        {
            if (accessors.TryGetValue(id, out var known)) return known;
            var accessor = byId.TryGetValue(id, out var field) && BitDataGridPropertyAccessor<TItem>.TryFor(field.Path ?? field.Id, out var a) ? a : null;
            accessors[id] = accessor;
            return accessor;
        });
    }

    private static BitDataGridFilterTree<TItem>? Prepare(BitDataGridFilterNode? node, Func<string, BitDataGridPropertyAccessor<TItem>?> resolve, int depth, ref int count)
    {
        if (node is null || ++count > BitDataGridFilter.MaxNodes) return null;

        if (node is BitDataGridFilterDescriptor descriptor)
        {
            if (string.IsNullOrEmpty(descriptor.ColumnId) || resolve(descriptor.ColumnId) is not { } accessor) return null;
            BitDataGridFilterCondition.TryRead(descriptor, accessor.PropertyType, out var condition);
            return condition is null ? null : new Condition(accessor, condition);
        }

        if (node is not BitDataGridFilterGroup group || depth > BitDataGridFilter.MaxDepth || group.Children is not { } children) return null;

        List<BitDataGridFilterTree<TItem>>? kept = null;
        foreach (var child in children)
        {
            if (count >= BitDataGridFilter.MaxNodes) break;
            if (Prepare(child, resolve, depth + 1, ref count) is { } prepared) (kept ??= []).Add(prepared);
        }

        return kept is null ? null : new Group(group.Logic, group.Negated, [.. kept]);
    }

    /// <summary>The tree as a test of one row, run with nothing more to prepare and nothing allocated.</summary>
    public abstract Func<TItem, bool> Compile();

    internal sealed class Condition(BitDataGridPropertyAccessor<TItem> accessor, BitDataGridFilterCondition condition) : BitDataGridFilterTree<TItem>
    {
        public BitDataGridPropertyAccessor<TItem> Accessor { get; } = accessor;

        public BitDataGridFilterCondition Read { get; } = condition;

        public override Func<TItem, bool> Compile()
        {
            var accessor = Accessor;
            var read = Read;
            return item => read.Matches(accessor.GetValue(item));
        }
    }

    internal sealed class Group(BitDataGridFilterLogic logic, bool negated, BitDataGridFilterTree<TItem>[] children) : BitDataGridFilterTree<TItem>
    {
        public BitDataGridFilterLogic Logic { get; } = logic;

        public bool Negated { get; } = negated;

        public BitDataGridFilterTree<TItem>[] Children { get; } = children;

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
