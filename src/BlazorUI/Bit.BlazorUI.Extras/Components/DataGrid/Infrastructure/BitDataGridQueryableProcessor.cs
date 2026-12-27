using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;
using System.Reflection;

namespace Bit.BlazorUI;

/// <summary>
/// Translates the grid's filter and sort descriptors into expression trees composed onto an
/// <see cref="IQueryable{T}"/>, so a remote LINQ provider (e.g. EF Core) executes them at the source
/// (SQL WHERE/ORDER BY/OFFSET) instead of the grid materializing the whole dataset into memory.
/// A descriptor that cannot be translated (unknown column, delegate-based sort key, or an operator
/// the member type does not support) is skipped rather than failing the query.
/// </summary>
[RequiresDynamicCode(RequiresDynamicCodeMessage)]
internal static class BitDataGridQueryableProcessor
{
    internal const string RequiresDynamicCodeMessage = "Translating the grid's search, filters and sorts onto an IQueryable composes expression trees and generic methods over types known only at run time.";

    /// <summary>Applies the active filters then sorts onto the queryable (no paging).</summary>
    public static IQueryable<TItem> Apply<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TItem>(
        IQueryable<TItem> source,
        IReadOnlyList<BitDataGridFilterDescriptor> filters,
        IReadOnlyList<BitDataGridSortDescriptor> sorts,
        IReadOnlyDictionary<string, BitDataGridColumn<TItem>> columns)
        => ApplySorts(ApplyFilters(source, filters, columns), sorts, columns);

    /// <summary>Applies the quick-search term, then the filters and sorts, onto the queryable.</summary>
    public static IQueryable<TItem> Apply<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TItem>(
        IQueryable<TItem> source,
        string? search,
        IReadOnlyList<BitDataGridFilterDescriptor> filters,
        IReadOnlyList<BitDataGridSortDescriptor> sorts,
        IReadOnlyDictionary<string, BitDataGridColumn<TItem>> columns)
        => ApplySorts(ApplyFilters(ApplySearch(source, search, columns.Values), filters, columns), sorts, columns);

    /// <summary>
    /// Translates the grid-wide quick search into a single OR of case-insensitive <c>Contains</c>
    /// predicates over the searchable <b>string</b> columns, so the provider runs it at the source
    /// (e.g. one SQL <c>WHERE … LIKE … OR … LIKE …</c>). An <b>enum</b> column (other than a flags one)
    /// is matched by the text its cells show its members by - its <c>ValueText</c> or their
    /// <c>[Display]</c> names - worked out here for each member and sent as the members that match
    /// (SQL <c>IN</c>). Other columns are skipped: their text is produced by .NET formatting the
    /// provider cannot reproduce, so matching them would need the rows in memory; when a searchable
    /// column exists but none of them translate, the search is left off rather than silently emptying
    /// the grid. A string column is matched by its stored text, even one with a <c>ValueText</c>, which
    /// a provider cannot run. With <b>no</b> searchable column at all there is nothing a term could
    /// ever match, so it matches no row - the same contract as
    /// <see cref="BitDataGridDataProcessor.Search"/> over an in-memory source.
    /// </summary>
    public static IQueryable<TItem> ApplySearch<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TItem>(
        IQueryable<TItem> source,
        string? search,
        IEnumerable<BitDataGridColumn<TItem>> columns)
    {
        if (string.IsNullOrWhiteSpace(search)) return source;

        var needle = search.Trim();
        var term = needle.ToLower();
        var toLower = typeof(string).GetMethod(nameof(string.ToLower), Type.EmptyTypes)!;
        var contains = typeof(string).GetMethod(nameof(string.Contains), new[] { typeof(string) })!;

        var anySearchable = false;
        ParameterExpression? param = null;
        Expression? body = null;
        foreach (var column in columns)
        {
            if (!column.IsSearchable) continue;
            anySearchable = true;
            if (column.Accessor is null) continue;
            var lambda = column.Accessor.PropertyLambda;

            Expression match;
            if (lambda.Body.Type == typeof(string))
            {
                // Every column accessor builds its lambda over its own parameter instance, so rebind the
                // member expressions onto one shared parameter before OR-ing them into a single predicate.
                param ??= lambda.Parameters[0];
                var member = ReplaceParameter(lambda.Body, lambda.Parameters[0], param);

                match = Expression.AndAlso(
                    Expression.NotEqual(member, Expression.Constant(null, typeof(string))),
                    Expression.Call(Expression.Call(member, toLower), contains, Expression.Constant(term)));
            }
            else if (column.EnumValuesMatching(needle) is { } values)
            {
                // An enum has a member list to read its text off here, so the search sends the members whose text
                // matches; none matching is a column that matches no row, not one left out.
                param ??= lambda.Parameters[0];
                var member = ReplaceParameter(lambda.Body, lambda.Parameters[0], param);

                if (values.Count == 0)
                {
                    match = Expression.Constant(false);
                }
                else
                {
                    var array = Array.CreateInstance(member.Type, values.Count);
                    for (int i = 0; i < values.Count; i++) array.SetValue(values[i], i);
                    match = Expression.Call(typeof(Enumerable), nameof(Enumerable.Contains), [member.Type],
                        Expression.Constant(array, array.GetType()), member);
                }
            }
            else
            {
                continue;
            }

            body = body is null ? match : Expression.OrElse(body, match);
        }

        if (body is null || param is null)
        {
            // No searchable column at all: nothing to match against, so the term excludes every row
            // (what the in-memory pipeline does). Some searchable columns exist but none translate:
            // leave the search off rather than emptying a grid the provider simply cannot filter.
            return anySearchable ? source : source.Where(_ => false);
        }

        return source.Where(Expression.Lambda<Func<TItem, bool>>(body, param));
    }

    internal static Expression ReplaceParameter(Expression body, ParameterExpression from, ParameterExpression to)
        => ReferenceEquals(from, to) ? body : new ParameterRebinder(from, to).Visit(body);

    private sealed class ParameterRebinder : ExpressionVisitor
    {
        private readonly ParameterExpression _from;
        private readonly ParameterExpression _to;
        public ParameterRebinder(ParameterExpression from, ParameterExpression to) { _from = from; _to = to; }
        protected override Expression VisitParameter(ParameterExpression node)
            => ReferenceEquals(node, _from) ? _to : base.VisitParameter(node);
    }

    public static IQueryable<TItem> ApplyFilters<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TItem>(
        IQueryable<TItem> source,
        IReadOnlyList<BitDataGridFilterDescriptor> filters,
        IReadOnlyDictionary<string, BitDataGridColumn<TItem>> columns)
    {
        foreach (var filter in filters)
        {
            if (!columns.TryGetValue(filter.ColumnId, out var column) || column.Accessor is null) continue;
            if (BuildPredicate<TItem>(column.Accessor, filter) is { } predicate)
            {
                source = source.Where(predicate);
            }
        }
        return source;
    }

    public static IQueryable<TItem> ApplySorts<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TItem>(
        IQueryable<TItem> source,
        IReadOnlyList<BitDataGridSortDescriptor> sorts,
        IReadOnlyDictionary<string, BitDataGridColumn<TItem>> columns)
    {
        var active = sorts.Where(s => s.Direction != BitDataGridSortDirection.None).OrderBy(s => s.Priority);
        var first = true;
        foreach (var sort in active)
        {
            // Only field-backed columns translate; a SortBy delegate has no expression to compose.
            if (!columns.TryGetValue(sort.ColumnId, out var column) || column.Accessor is null) continue;

            var lambda = column.Accessor.PropertyLambda;
            var ascending = sort.Direction != BitDataGridSortDirection.Descending;
            var method = first
                ? (ascending ? nameof(Queryable.OrderBy) : nameof(Queryable.OrderByDescending))
                : (ascending ? nameof(Queryable.ThenBy) : nameof(Queryable.ThenByDescending));

            source = (IQueryable<TItem>)source.Provider.CreateQuery(Expression.Call(
                typeof(Queryable), method,
                new[] { typeof(TItem), lambda.Body.Type },
                source.Expression, Expression.Quote(lambda)));
            first = false;
        }
        return source;
    }

    /// <summary>
    /// Builds a translatable predicate for one filter descriptor, or <c>null</c> when the filter
    /// carries no criteria (empty value) or cannot be expressed for the member's type.
    /// </summary>
    private static Expression<Func<TItem, bool>>? BuildPredicate<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TItem>(
        BitDataGridPropertyAccessor<TItem> accessor, BitDataGridFilterDescriptor filter)
    {
        var lambda = accessor.PropertyLambda;
        var param = lambda.Parameters[0];
        var member = lambda.Body;

        Expression? body = filter.Operator switch
        {
            BitDataGridFilterOperator.Unspecified => null,
            BitDataGridFilterOperator.IsEmpty => BuildEmptiness(member, negate: false),
            BitDataGridFilterOperator.IsNotEmpty => BuildEmptiness(member, negate: true),
            BitDataGridFilterOperator.Contains or BitDataGridFilterOperator.DoesNotContain
                or BitDataGridFilterOperator.StartsWith or BitDataGridFilterOperator.EndsWith
                => BuildStringMatch(member, filter),
            BitDataGridFilterOperator.In => BuildSetMatch(accessor, member, filter, negate: false),
            BitDataGridFilterOperator.NotIn => BuildSetMatch(accessor, member, filter, negate: true),
            // A range is written the way a filter tree writes it: both bounds coerced to the member's type, a midnight
            // date bound comparing whole days, a null value never matching either operator.
            BitDataGridFilterOperator.Between or BitDataGridFilterOperator.NotBetween
                => BitDataGridFilterCondition.TryRead(filter, accessor.PropertyType, accessor.ValueCanBeNull, out var range) is null && range is not null
                    ? BitDataGridFilterExpressions.Condition(range, member)
                    : null,
            _ => BuildComparison(accessor, member, filter),
        };

        return body is null ? null : Expression.Lambda<Func<TItem, bool>>(body, param);
    }

    /// <summary>
    /// Translates a set operand into one <c>Enumerable.Contains</c> over a typed array (SQL <c>IN</c>),
    /// or - for a DateTime/DateTimeOffset member, whose midnight members mean a whole day - into an OR
    /// of the same per-member equalities a single <see cref="BitDataGridFilterOperator.Equals"/> builds.
    /// Members that cannot be coerced to the member type are dropped; a set left empty applies no filter.
    /// </summary>
    private static Expression? BuildSetMatch<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TItem>(
        BitDataGridPropertyAccessor<TItem> accessor, Expression member, BitDataGridFilterDescriptor filter, bool negate)
    {
        if (!BitDataGridDataProcessor.TryGetSetMembers(filter.Value, out var members) || members.Count == 0) return null;

        var underlying = Nullable.GetUnderlyingType(member.Type) ?? member.Type;
        var nullable = !member.Type.IsValueType || member.Type != underlying;

        Expression? body;
        if (underlying == typeof(DateTime) || underlying == typeof(DateTimeOffset))
        {
            body = null;
            foreach (var m in members)
            {
                var eq = BuildComparison(accessor, member, new BitDataGridFilterDescriptor { ColumnId = filter.ColumnId, Operator = BitDataGridFilterOperator.Equals, Value = m });
                if (eq is null) continue;
                body = body is null ? eq : Expression.OrElse(body, eq);
            }
        }
        else
        {
            var values = new List<object?>(members.Count);
            foreach (var m in members)
            {
                if (m is null)
                {
                    if (nullable) values.Add(null);
                    continue;
                }
                if (accessor.TryConvertValue(m, out var converted) && converted is not null) values.Add(converted);
            }
            if (values.Count == 0)
            {
                body = null;
            }
            else if (member.Type == typeof(string))
            {
                // Case-insensitive like the in-memory pipeline (BitDataGridValueComparer) and BuildStringMatch:
                // both sides are lowered with the same culture-aware ToLower(), and a null row value is matched
                // separately since ToLower() cannot be called on it.
                var toLower = typeof(string).GetMethod(nameof(string.ToLower), Type.EmptyTypes)!;
                var lowered = values.OfType<string>().Select(v => v.ToLower()).Distinct().ToArray();
                var isNull = Expression.Equal(member, Expression.Constant(null, typeof(string)));
                Expression? match = lowered.Length == 0 ? null : Expression.AndAlso(Expression.Not(isNull),
                    Expression.Call(typeof(Enumerable), nameof(Enumerable.Contains), [typeof(string)],
                        Expression.Constant(lowered, typeof(string[])), Expression.Call(member, toLower)));
                body = values.Contains(null)
                    ? (match is null ? isNull : Expression.OrElse(isNull, match))
                    : match;
            }
            else
            {
                var array = Array.CreateInstance(member.Type, values.Count);
                for (int i = 0; i < values.Count; i++) array.SetValue(values[i], i);
                body = Expression.Call(typeof(Enumerable), nameof(Enumerable.Contains), [member.Type],
                    Expression.Constant(array, array.GetType()), member);
            }
        }

        if (body is null) return null;
        return negate ? Expression.Not(body) : body;
    }

    private static Expression? BuildEmptiness(Expression member, bool negate)
    {
        Expression empty;
        if (member.Type == typeof(string))
        {
            empty = Expression.OrElse(
                Expression.Equal(member, Expression.Constant(null, typeof(string))),
                Expression.Equal(member, Expression.Constant(string.Empty)));
        }
        else if (!member.Type.IsValueType || Nullable.GetUnderlyingType(member.Type) is not null)
        {
            empty = Expression.Equal(member, Expression.Constant(null, member.Type));
        }
        else
        {
            // A non-nullable value type is never "empty".
            empty = Expression.Constant(false);
        }
        return negate ? Expression.Not(empty) : empty;
    }

    private static Expression? BuildStringMatch(Expression member, BitDataGridFilterDescriptor filter)
    {
        if (member.Type != typeof(string)) return null;
        var term = filter.Value?.ToString();
        if (string.IsNullOrWhiteSpace(term)) return null;

        // Case-insensitive via ToLower(), which LINQ providers translate (e.g. SQL LOWER()). The term
        // is lowered with the same culture-aware ToLower() so an in-memory queryable applies identical
        // casing rules to both sides (invariant lowering would mismatch e.g. the Turkish dotless I).
        var toLower = typeof(string).GetMethod(nameof(string.ToLower), Type.EmptyTypes)!;
        var methodName = filter.Operator switch
        {
            BitDataGridFilterOperator.StartsWith => nameof(string.StartsWith),
            BitDataGridFilterOperator.EndsWith => nameof(string.EndsWith),
            _ => nameof(string.Contains),
        };
        var match = (Expression)Expression.Call(
            Expression.Call(member, toLower),
            typeof(string).GetMethod(methodName, new[] { typeof(string) })!,
            Expression.Constant(term.ToLower()));

        var isNull = Expression.Equal(member, Expression.Constant(null, typeof(string)));
        return filter.Operator == BitDataGridFilterOperator.DoesNotContain
            // A null value trivially "does not contain" the term (matching the in-memory pipeline).
            ? Expression.OrElse(isNull, Expression.Not(match))
            : Expression.AndAlso(Expression.Not(isNull), match);
    }

    private static Expression? BuildComparison<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TItem>(
        BitDataGridPropertyAccessor<TItem> accessor, Expression member, BitDataGridFilterDescriptor filter)
    {
        if (filter.Value is string s && string.IsNullOrWhiteSpace(s)) return null;

        if (filter.Value is null)
        {
            // Null operand: only (in)equality is meaningful, and only for nullable member types.
            if (member.Type.IsValueType && Nullable.GetUnderlyingType(member.Type) is null) return null;
            return filter.Operator switch
            {
                BitDataGridFilterOperator.Equals => Expression.Equal(member, Expression.Constant(null, member.Type)),
                BitDataGridFilterOperator.NotEquals => Expression.NotEqual(member, Expression.Constant(null, member.Type)),
                _ => null,
            };
        }

        // Coerce the operand to the member's type the same way edits/in-memory filters do; an
        // uncoercible operand (malformed input) produces no predicate rather than a provider error.
        if (!accessor.TryConvertValue(filter.Value, out var converted) || converted is null) return null;
        var operand = Expression.Constant(converted, member.Type);

        // Text ignores case, as it does in memory, in a set and in a filter tree.
        if (converted is string text && filter.Operator is BitDataGridFilterOperator.Equals or BitDataGridFilterOperator.NotEquals
            && member.Type == typeof(string))
        {
            return BuildTextEquality(member, text, negate: filter.Operator == BitDataGridFilterOperator.NotEquals);
        }

        // The date filter editor emits a calendar day at midnight; the in-memory pipeline gives
        // Equals/NotEquals on DateTime/DateTimeOffset whole-day semantics for such operands
        // (BitDataGridDataProcessor.TryDateOnlyEquals). Mirror that here so paging/export over an
        // IQueryable source matches the descriptor contract instead of comparing exact timestamps.
        if (filter.Operator is BitDataGridFilterOperator.Equals or BitDataGridFilterOperator.NotEquals
            && BuildDayEquality(member, converted, negate: filter.Operator == BitDataGridFilterOperator.NotEquals) is { } dayBody)
        {
            return dayBody;
        }

        try
        {
            return filter.Operator switch
            {
                BitDataGridFilterOperator.Equals => Expression.Equal(member, operand),
                BitDataGridFilterOperator.NotEquals => Expression.NotEqual(member, operand),
                BitDataGridFilterOperator.GreaterThan => Expression.GreaterThan(member, operand),
                BitDataGridFilterOperator.GreaterThanOrEqual => Expression.GreaterThanOrEqual(member, operand),
                BitDataGridFilterOperator.LessThan => Expression.LessThan(member, operand),
                BitDataGridFilterOperator.LessThanOrEqual => Expression.LessThanOrEqual(member, operand),
                _ => null,
            };
        }
        catch (InvalidOperationException)
        {
            // The member type defines no such comparison operator (e.g. ordering a Guid); skip the
            // filter instead of surfacing an expression-construction error.
            return null;
        }
    }

    // Both sides are lowered with the same culture-aware ToLower(), as BuildStringMatch does; a null row value equals no
    // text and differs from every one.
    private static Expression BuildTextEquality(Expression member, string text, bool negate)
    {
        var toLower = typeof(string).GetMethod(nameof(string.ToLower), Type.EmptyTypes)!;
        var isNull = Expression.Equal(member, Expression.Constant(null, typeof(string)));
        var equal = Expression.Equal(Expression.Call(member, toLower), Expression.Constant(text.ToLower()));
        return negate ? Expression.OrElse(isNull, Expression.Not(equal)) : Expression.AndAlso(Expression.Not(isNull), equal);
    }

    private static readonly PropertyInfo DateTimeDate = typeof(DateTime).GetProperty(nameof(DateTime.Date))!;
    private static readonly PropertyInfo DateTimeOffsetDate = typeof(DateTimeOffset).GetProperty(nameof(DateTimeOffset.Date))!;
    private static readonly PropertyInfo NullableDateTimeValue = typeof(DateTime?).GetProperty(nameof(Nullable<DateTime>.Value))!;
    private static readonly PropertyInfo NullableDateTimeHasValue = typeof(DateTime?).GetProperty(nameof(Nullable<DateTime>.HasValue))!;
    private static readonly PropertyInfo NullableDateTimeOffsetValue = typeof(DateTimeOffset?).GetProperty(nameof(Nullable<DateTimeOffset>.Value))!;
    private static readonly PropertyInfo NullableDateTimeOffsetHasValue = typeof(DateTimeOffset?).GetProperty(nameof(Nullable<DateTimeOffset>.HasValue))!;

    // Builds a calendar-day (in)equality for a DateTime/DateTimeOffset member and a midnight operand,
    // via the .Date property (which LINQ providers translate, e.g. EF Core → CONVERT(date, ...));
    // DateTimeOffset.Date uses the row's own offset, matching the in-memory behavior. Returns null
    // when the operand isn't a date-only value for such a member, so the caller falls back to the
    // exact comparison. A null row value is never equal to a day (and always not-equal), matching the
    // in-memory comparer.
    private static Expression? BuildDayEquality(Expression member, object converted, bool negate)
    {
        var underlying = Nullable.GetUnderlyingType(member.Type) ?? member.Type;

        DateTime day;
        if (underlying == typeof(DateTime) && converted is DateTime dt && dt.TimeOfDay == TimeSpan.Zero)
            day = dt.Date;
        else if (underlying == typeof(DateTimeOffset) && converted is DateTimeOffset dto && dto.TimeOfDay == TimeSpan.Zero)
            day = dto.Date;
        else
            return null;

        // The members are named on the two closed types they can belong to rather than looked up by name on the
        // member's type, so the trimmer sees which ones are used and keeps them.
        var isDateTime = underlying == typeof(DateTime);
        var nullable = member.Type != underlying;
        var valueExpr = nullable
            ? Expression.Property(member, isDateTime ? NullableDateTimeValue : NullableDateTimeOffsetValue)
            : member;
        var dateExpr = Expression.Property(valueExpr, isDateTime ? DateTimeDate : DateTimeOffsetDate);
        var dayConst = Expression.Constant(day, typeof(DateTime));

        if (!nullable)
            return negate ? Expression.NotEqual(dateExpr, dayConst) : Expression.Equal(dateExpr, dayConst);

        var hasValue = Expression.Property(member, isDateTime ? NullableDateTimeHasValue : NullableDateTimeOffsetHasValue);
        return negate
            ? Expression.OrElse(Expression.Not(hasValue), Expression.NotEqual(dateExpr, dayConst))
            : Expression.AndAlso(hasValue, Expression.Equal(dateExpr, dayConst));
    }
}
