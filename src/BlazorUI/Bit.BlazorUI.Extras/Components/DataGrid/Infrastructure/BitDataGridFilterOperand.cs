namespace Bit.BlazorUI;

/// <summary>
/// A filter as the rows are compared with it. What the filter is given as - text typed in its box, a set of values - is
/// turned into what the column's values can be compared with once, rather than parsed again, and thrown at again when it
/// is malformed, for every row.
/// </summary>
internal sealed class BitDataGridFilterOperand
{
    private Type? _type;
    private bool _coerced;
    private object? _operand;

    public BitDataGridFilterOperand(BitDataGridFilterDescriptor filter)
    {
        Filter = filter;

        if (filter.Operator is BitDataGridFilterOperator.In or BitDataGridFilterOperator.NotIn &&
            BitDataGridDataProcessor.TryGetSetMembers(filter.Value, out var members))
        {
            Members = members.ConvertAll(member => new BitDataGridFilterOperand(new BitDataGridFilterDescriptor
            {
                ColumnId = filter.ColumnId,
                Operator = BitDataGridFilterOperator.Equals,
                Value = member
            }));
        }
    }

    public BitDataGridFilterDescriptor Filter { get; }

    /// <summary>The members of a set filter, each an equality of its own; null for any other operator.</summary>
    public List<BitDataGridFilterOperand>? Members { get; }

    /// <summary>
    /// The filter's value as the type of the row's value, or false when it cannot be one. The values of a column are of
    /// one type but for a property typed as an object, so the last type asked about is the one kept.
    /// </summary>
    public bool TryCoerceTo(object value, out object? operand)
    {
        var type = value.GetType();
        if (_type != type)
        {
            _coerced = BitDataGridDataProcessor.TryCoerceToValueType(value, Filter.Value!, out _operand);
            _type = type;
        }

        operand = _operand;
        return _coerced;
    }

    public static List<BitDataGridFilterOperand> From(IReadOnlyList<BitDataGridFilterDescriptor> filters)
    {
        var operands = new List<BitDataGridFilterOperand>(filters.Count);
        foreach (var filter in filters) operands.Add(new(filter));

        return operands;
    }
}
