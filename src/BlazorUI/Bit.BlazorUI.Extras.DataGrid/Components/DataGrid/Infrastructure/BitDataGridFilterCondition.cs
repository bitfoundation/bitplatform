using System.Collections;
using System.Globalization;
using System.Text.Json;

namespace Bit.BlazorUI;

/// <summary>
/// A condition of a filter tree as it is applied: its operator and its value(s) turned into values of the property's
/// type once, or the reason it is left out. Both evaluators of a tree - the rows in memory and the expression an
/// <see cref="IQueryable{T}"/> provider runs - start from it, so what they leave out and what they compare is decided in
/// one place, and their results agree.
/// </summary>
internal sealed class BitDataGridFilterCondition
{
    private BitDataGridFilterCondition(BitDataGridFilterOperator op, Type propertyType)
    {
        Operator = op;
        PropertyType = propertyType;
        Underlying = Nullable.GetUnderlyingType(propertyType) ?? propertyType;
    }

    public BitDataGridFilterOperator Operator { get; }

    /// <summary>The type of the property the condition is about.</summary>
    public Type PropertyType { get; }

    /// <summary><see cref="PropertyType"/> without its <see cref="Nullable{T}"/>.</summary>
    public Type Underlying { get; }

    /// <summary>The operand of a single-value operator, of <see cref="Underlying"/>; never null.</summary>
    public object? Value { get; private set; }

    /// <summary>Whether <see cref="Value"/> is a date at midnight compared as a whole day (Equals, NotEquals).</summary>
    public bool Day { get; private set; }

    /// <summary>The members of a set operator, each of <see cref="Underlying"/> or null; at least one.</summary>
    public object?[] Set { get; private set; } = [];

    /// <summary>The bounds of a range operator; a null one is open. At least one is set.</summary>
    public object? From { get; private set; }

    /// <inheritdoc cref="From"/>
    public object? To { get; private set; }

    /// <summary>Whether a bound is a date at midnight, compared as a whole day.</summary>
    public bool FromDay { get; private set; }

    /// <inheritdoc cref="FromDay"/>
    public bool ToDay { get; private set; }

    /// <summary>
    /// Reads a condition on <paramref name="field"/>: an operator the field's own list leaves out is refused, whatever
    /// the property could compare by, and the rest is read against the property. What is applied, validated and described
    /// all goes through here, so the three agree.
    /// </summary>
    public static BitDataGridFilterIssueKind? TryRead(BitDataGridFilterDescriptor descriptor, BitDataGridFilterField field, Type? propertyType, bool canBeNull, out BitDataGridFilterCondition? condition)
    {
        condition = null;
        var op = descriptor.Operator;
        if (op is BitDataGridFilterOperator.Unspecified || Enum.IsDefined(op) is false) return BitDataGridFilterIssueKind.MissingOperator;

        return field.Allows(op) ? TryRead(descriptor, propertyType, canBeNull, out condition) : BitDataGridFilterIssueKind.OperatorNotAllowed;
    }

    /// <summary>
    /// Reads a condition against a property of <paramref name="propertyType"/>. Returns null when it can be applied,
    /// with <paramref name="condition"/> set, otherwise what keeps it from being applied. With no type known (a field
    /// whose type is not given), only the shape of the value is checked and no condition comes out.
    /// <paramref name="canBeNull"/> says whether a row can have no value there, which the type alone does not: a null on
    /// the way to a nested property is one.
    /// </summary>
    public static BitDataGridFilterIssueKind? TryRead(BitDataGridFilterDescriptor descriptor, Type? propertyType, bool canBeNull, out BitDataGridFilterCondition? condition)
    {
        condition = null;
        var op = descriptor.Operator;
        if (op is BitDataGridFilterOperator.Unspecified || Enum.IsDefined(op) is false) return BitDataGridFilterIssueKind.MissingOperator;

        var type = propertyType ?? typeof(object);
        var underlying = Nullable.GetUnderlyingType(type) ?? type;
        if (propertyType is not null && Supports(op, underlying) is false) return BitDataGridFilterIssueKind.OperatorNotAllowed;

        var read = new BitDataGridFilterCondition(op, type);
        var value = Unwrap(descriptor.Value);

        if (IsValueless(op))
        {
            condition = propertyType is null ? null : read;
            return null;
        }

        if (IsSet(op))
        {
            if (value is null) return BitDataGridFilterIssueKind.MissingValue;
            if (value is string || value is not IEnumerable items) return BitDataGridFilterIssueKind.InvalidValue;

            var members = ReadSet(items, propertyType, canBeNull, out var invalid);
            if (members.Count == 0) return invalid ? BitDataGridFilterIssueKind.InvalidValue : BitDataGridFilterIssueKind.EmptySet;
            read.Set = [.. members];
            condition = propertyType is null ? null : read;
            return null;
        }

        if (IsRange(op))
        {
            if (value is null) return BitDataGridFilterIssueKind.MissingValue;
            if (TryGetRange(value, out var from, out var to) is false) return BitDataGridFilterIssueKind.InvalidValue;
            if (from is null && to is null) return BitDataGridFilterIssueKind.MissingValue;

            if (propertyType is not null)
            {
                if (from is not null)
                {
                    if (TryCoerce(from, type, out var f) is false || f is null) return BitDataGridFilterIssueKind.InvalidValue;
                    read.From = f;
                    read.FromDay = IsMidnight(f);
                }

                if (to is not null)
                {
                    if (TryCoerce(to, type, out var t) is false || t is null) return BitDataGridFilterIssueKind.InvalidValue;
                    read.To = t;
                    read.ToDay = IsMidnight(t);
                }
            }

            condition = propertyType is null ? null : read;
            return null;
        }

        // A single value: a null one is missing (IsEmpty is what matches null), and so is blank text.
        if (value is null || IsBlank(value)) return BitDataGridFilterIssueKind.MissingValue;
        if (value is IEnumerable and not string) return BitDataGridFilterIssueKind.InvalidValue;
        if (propertyType is null) return null;

        if (TryCoerce(value, type, out var operand) is false || operand is null || IsBlank(operand)) return BitDataGridFilterIssueKind.InvalidValue;
        read.Value = operand;
        read.Day = op is BitDataGridFilterOperator.Equals or BitDataGridFilterOperator.NotEquals && IsMidnight(operand);
        condition = read;
        return null;
    }

    /// <summary>The members of a set operand that are compared with: a blank one, a null one where there is never a null
    /// to match and one that cannot be of the property's type (<paramref name="invalid"/>) are left out.</summary>
    public static List<object?> ReadSet(IEnumerable items, Type? propertyType, bool canBeNull, out bool invalid)
    {
        invalid = false;
        var members = new List<object?>();
        foreach (var item in items)
        {
            var member = Unwrap(item);
            if (IsBlank(member)) continue;
            if (member is null)
            {
                if (canBeNull) members.Add(null);
                continue;
            }

            if (propertyType is null)
            {
                members.Add(member);
            }
            else if (TryCoerce(member, propertyType, out var coerced) && coerced is not null)
            {
                members.Add(coerced);
            }
            else
            {
                invalid = true;
            }
        }

        return members;
    }

    /// <summary>Whether a property of <paramref name="underlying"/> type can be compared by <paramref name="op"/> in both
    /// evaluators: text operators need text, orderings and ranges a type with an order a provider can translate.</summary>
    public static bool Supports(BitDataGridFilterOperator op, Type underlying)
    {
        if (IsValueless(op)) return true;
        if (IsText(op)) return underlying == typeof(string);
        if (IsOrdering(op) || IsRange(op)) return SupportsOrdering(underlying);
        return SupportsEquality(underlying);
    }

    public static bool SupportsOrdering(Type t)
        => (t.IsPrimitive && t != typeof(bool) && t != typeof(char) && t != typeof(IntPtr) && t != typeof(UIntPtr))
           || t == typeof(decimal) || t == typeof(DateTime) || t == typeof(DateTimeOffset)
           || t == typeof(DateOnly) || t == typeof(TimeOnly) || t == typeof(TimeSpan);

    public static bool SupportsEquality(Type t)
        => SupportsOrdering(t) || t == typeof(string) || t == typeof(bool) || t == typeof(Guid) || t.IsEnum;

    public static bool IsValueless(BitDataGridFilterOperator op)
        => op is BitDataGridFilterOperator.IsEmpty or BitDataGridFilterOperator.IsNotEmpty;

    public static bool IsSet(BitDataGridFilterOperator op)
        => op is BitDataGridFilterOperator.In or BitDataGridFilterOperator.NotIn;

    public static bool IsRange(BitDataGridFilterOperator op)
        => op is BitDataGridFilterOperator.Between or BitDataGridFilterOperator.NotBetween;

    public static bool IsText(BitDataGridFilterOperator op)
        => op is BitDataGridFilterOperator.Contains or BitDataGridFilterOperator.DoesNotContain
            or BitDataGridFilterOperator.StartsWith or BitDataGridFilterOperator.EndsWith;

    public static bool IsOrdering(BitDataGridFilterOperator op)
        => op is BitDataGridFilterOperator.GreaterThan or BitDataGridFilterOperator.GreaterThanOrEqual
            or BitDataGridFilterOperator.LessThan or BitDataGridFilterOperator.LessThanOrEqual;

    /// <summary>
    /// The two bounds of a range operand: the first two members of a collection other than text, a null or blank one
    /// read as open. False for anything that is not such a collection.
    /// </summary>
    public static bool TryGetRange(object? value, out object? from, out object? to)
    {
        from = to = null;
        if (value is null or string || value is not IEnumerable items) return false;

        var index = 0;
        foreach (var item in items)
        {
            var bound = Unwrap(item);
            if (IsBlank(bound)) bound = null;
            if (index == 0) from = bound;
            else to = bound;
            if (++index == 2) break;
        }

        return true;
    }

    /// <summary>A value read from JSON as the CLR value it holds: text, a number, a boolean, null, or a list of them.</summary>
    public static object? Unwrap(object? value)
    {
        if (value is not JsonElement json) return value;

        return json.ValueKind switch
        {
            JsonValueKind.Array => json.EnumerateArray().Select(e => Unwrap(e)).ToList(),
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.Number => json.TryGetInt64(out var l) ? l : json.TryGetDecimal(out var m) ? m : json.GetDouble(),
            JsonValueKind.String => json.GetString(),
            JsonValueKind.Null or JsonValueKind.Undefined => null,
            _ => json.GetRawText(),
        };
    }

    /// <summary>
    /// A value as one of <paramref name="propertyType"/>, by the grid's own conversion; an ISO 8601 date written in UTC
    /// or with an offset keeps its kind rather than turning into the machine's local time.
    /// </summary>
    public static bool TryCoerce(object? value, Type propertyType, out object? result)
    {
        value = Unwrap(value);
        var underlying = Nullable.GetUnderlyingType(propertyType) ?? propertyType;
        if (value is string text && underlying == typeof(DateTime) && text.Length > 0)
        {
            if (DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var date))
            {
                result = date;
                return true;
            }

            result = null;
            return false;
        }

        return BitDataGridValueConversion.TryConvert(value, propertyType, out result);
    }

    private static bool IsBlank(object? value) => value is string s && string.IsNullOrWhiteSpace(s);

    internal static bool IsMidnight(object value)
        => value is DateTime dt ? dt.TimeOfDay == TimeSpan.Zero : value is DateTimeOffset dto && dto.TimeOfDay == TimeSpan.Zero;

    // ------------------------------------------------------------------------------------------------- In memory

    /// <summary>
    /// The condition as a test of one row, whose value <paramref name="read"/> reads; the values compared the way the
    /// expression of <see cref="BitDataGridFilterExpressions"/> compares them, nulls included. What the operator, the type
    /// and the operand decide is decided here, once, and nothing of it again for each row.
    /// </summary>
    public Func<TItem, bool> Compile<TItem>(Func<TItem, object?> read)
    {
        switch (Operator)
        {
            case BitDataGridFilterOperator.IsEmpty:
                return item => IsEmpty(read(item));
            case BitDataGridFilterOperator.IsNotEmpty:
                return item => IsEmpty(read(item)) is false;
            case BitDataGridFilterOperator.Contains:
            {
                var term = (string)Value!;
                return item => read(item) is string text && text.Contains(term, StringComparison.OrdinalIgnoreCase);
            }
            case BitDataGridFilterOperator.DoesNotContain:
            {
                var term = (string)Value!;
                return item => read(item) is not string text || text.Contains(term, StringComparison.OrdinalIgnoreCase) is false;
            }
            case BitDataGridFilterOperator.StartsWith:
            {
                var term = (string)Value!;
                return item => read(item) is string text && text.StartsWith(term, StringComparison.OrdinalIgnoreCase);
            }
            case BitDataGridFilterOperator.EndsWith:
            {
                var term = (string)Value!;
                return item => read(item) is string text && text.EndsWith(term, StringComparison.OrdinalIgnoreCase);
            }
            case BitDataGridFilterOperator.Equals:
                return CompileEqual(read);
            case BitDataGridFilterOperator.NotEquals:
            {
                var equal = CompileEqual(read);
                return item => equal(item) is false;
            }
            case BitDataGridFilterOperator.In:
                return CompileInSet(read);
            case BitDataGridFilterOperator.NotIn:
            {
                var inSet = CompileInSet(read);
                return item => inSet(item) is false;
            }
            case BitDataGridFilterOperator.Between:
            {
                var inRange = CompileInRange();
                return item => read(item) is { } value && inRange(value);
            }
            case BitDataGridFilterOperator.NotBetween:
            {
                var inRange = CompileInRange();
                return item => read(item) is { } value && inRange(value) is false;
            }
            case BitDataGridFilterOperator.GreaterThan:
            case BitDataGridFilterOperator.GreaterThanOrEqual:
            case BitDataGridFilterOperator.LessThan:
            case BitDataGridFilterOperator.LessThanOrEqual:
                return CompileOrdering(read);
            default:
                return static _ => true;
        }
    }

    private static bool IsEmpty(object? value) => value is null || value is string { Length: 0 };

    // A single value: a null is equal to none, and neither is NaN, by ==, which is what the expression compares by.
    private Func<TItem, bool> CompileEqual<TItem>(Func<TItem, object?> read)
    {
        var operand = Value!;
        if (operand is string term) return item => read(item) is string text && string.Equals(text, term, StringComparison.OrdinalIgnoreCase);

        if (Day)
        {
            var day = DateOf(operand);
            return item => read(item) is { } value && DateOf(value) == day;
        }

        if (IsNaN(operand)) return static _ => false;

        return item => operand.Equals(read(item));
    }

    private Func<TItem, bool> CompileOrdering<TItem>(Func<TItem, object?> read)
    {
        var operand = (IComparable)Value!;
        if (IsFloating)
        {
            // Any order with NaN is null, which none of these holds for.
            return Operator switch
            {
                BitDataGridFilterOperator.GreaterThan => item => read(item) is { } value && Compare(value, operand) > 0,
                BitDataGridFilterOperator.GreaterThanOrEqual => item => read(item) is { } value && Compare(value, operand) >= 0,
                BitDataGridFilterOperator.LessThan => item => read(item) is { } value && Compare(value, operand) < 0,
                _ => item => read(item) is { } value && Compare(value, operand) <= 0,
            };
        }

        // The operand is compared with the value rather than the value with it, so the signs are the other way around.
        return Operator switch
        {
            BitDataGridFilterOperator.GreaterThan => item => read(item) is { } value && operand.CompareTo(value) < 0,
            BitDataGridFilterOperator.GreaterThanOrEqual => item => read(item) is { } value && operand.CompareTo(value) <= 0,
            BitDataGridFilterOperator.LessThan => item => read(item) is { } value && operand.CompareTo(value) > 0,
            _ => item => read(item) is { } value && operand.CompareTo(value) >= 0,
        };
    }

    private Func<object, bool> CompileInRange()
    {
        if (IsFloating || (From is not null && FromDay) || (To is not null && ToDay)) return InRange;

        var (from, to) = ((IComparable?)From, (IComparable?)To);
        return value => (from is null || from.CompareTo(value) <= 0) && (to is null || to.CompareTo(value) >= 0);
    }

    private bool InRange(object value)
    {
        if (From is not null && (FromDay ? DateOf(value).CompareTo(DateOf(From)) : Compare(value, From)) >= 0 is false) return false;
        if (To is not null && (ToDay ? DateOf(value).CompareTo(DateOf(To)) : Compare(value, To)) <= 0 is false) return false;
        return true;
    }

    // The members are looked up rather than gone through, so a row costs the same however many there are. A set goes by
    // Equals, as Enumerable.Contains does in the expression, so unlike a single value it finds NaN.
    private Func<TItem, bool> CompileInSet<TItem>(Func<TItem, object?> read)
    {
        var withNull = Array.IndexOf(Set, null) >= 0;
        if (Underlying == typeof(string))
        {
            var texts = Set.OfType<string>().ToHashSet(StringComparer.OrdinalIgnoreCase);
            return item => read(item) is string text ? texts.Contains(text) : withNull;
        }

        // A date at midnight stands for its whole day.
        var days = Set.Where(m => m is not null && IsMidnight(m)).Select(m => DateOf(m!)).ToHashSet();
        var values = Set.Where(m => m is not null && IsMidnight(m) is false).ToHashSet();
        if (days.Count == 0) return item => read(item) is { } value ? values.Contains(value) : withNull;

        return item => read(item) is { } value ? days.Contains(DateOf(value)) || values.Contains(value) : withNull;
    }

    private bool IsFloating => Underlying == typeof(double) || Underlying == typeof(float);

    // Null when either is NaN, so that no ordering holds, as with the operators of the expression; CompareTo ranks NaN
    // below every number.
    private static int? Compare(object value, object operand)
        => IsNaN(value) || IsNaN(operand) ? null : ((IComparable)value).CompareTo(operand);

    private static bool IsNaN(object value) => value is double d ? double.IsNaN(d) : value is float f && float.IsNaN(f);

    // The calendar day of a date: a DateTimeOffset's in its own offset, as the expression's .Date reads it.
    private static DateTime DateOf(object value)
        => value is DateTimeOffset dto ? dto.Date : ((DateTime)value).Date;
}
