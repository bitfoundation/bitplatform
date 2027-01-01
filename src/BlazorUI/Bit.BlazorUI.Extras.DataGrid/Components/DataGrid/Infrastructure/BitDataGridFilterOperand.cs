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
    private Type? _rangeType;
    private bool _invalidRange;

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
        else if (filter.Operator is BitDataGridFilterOperator.Between or BitDataGridFilterOperator.NotBetween &&
                 BitDataGridFilterCondition.TryGetRange(filter.Value, out var from, out var to))
        {
            // Each bound is a comparison of its own, so it is coerced to the row's type like any single value.
            Lower = from is null ? null : new(new BitDataGridFilterDescriptor { ColumnId = filter.ColumnId, Operator = BitDataGridFilterOperator.GreaterThanOrEqual, Value = from });
            Upper = to is null ? null : new(new BitDataGridFilterDescriptor { ColumnId = filter.ColumnId, Operator = BitDataGridFilterOperator.LessThanOrEqual, Value = to });
        }
    }

    /// <summary>The lower bound of a range filter; null for an open one and for any other operator.</summary>
    public BitDataGridFilterOperand? Lower { get; }

    /// <summary>The upper bound of a range filter; null for an open one and for any other operator.</summary>
    public BitDataGridFilterOperand? Upper { get; }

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

    /// <summary>
    /// Whether this is a range with a bound that cannot be a value of a property of <paramref name="propertyType"/>. Such
    /// a filter is left out whole, before any row is read, as it is over an <see cref="IQueryable{T}"/> source.
    /// </summary>
    public bool IsInvalidRange(Type propertyType)
    {
        if (Lower is null && Upper is null) return false;
        if (_rangeType != propertyType)
        {
            _invalidRange = IsInvalid(Lower) || IsInvalid(Upper);
            _rangeType = propertyType;
        }

        return _invalidRange;

        bool IsInvalid(BitDataGridFilterOperand? bound)
            => bound is not null && (BitDataGridFilterCondition.TryCoerce(bound.Filter.Value, propertyType, out var value) is false || value is null);
    }

    public static List<BitDataGridFilterOperand> From(IReadOnlyList<BitDataGridFilterDescriptor> filters)
    {
        var operands = new List<BitDataGridFilterOperand>(filters.Count);
        foreach (var filter in filters) operands.Add(new(filter));

        return operands;
    }
}
