using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;
using System.Reflection;

namespace Bit.BlazorUI;

/// <summary>
/// Writes a prepared filter tree as one expression an <see cref="IQueryable{T}"/> provider translates (EF Core: one SQL
/// <c>WHERE</c>). Every operand is a constant of the property's type and every member one a field's path names, so
/// nothing in the tree is ever compiled from text.
/// </summary>
/// <remarks>
/// A condition on a property that can be null tests for null first, so it is never <c>UNKNOWN</c> in SQL's three-valued
/// logic: NOT of a condition then means in a database what it means in memory (<c>NOT (Price &gt; 10)</c> matches a
/// row whose Price is null in both).
/// <para>Text ignores case in one of two ways. Rows in memory are compared by
/// <see cref="StringComparison.OrdinalIgnoreCase"/>, as <see cref="BitDataGridFilterCondition.Matches"/> compares them,
/// whatever the culture is. A provider translates no <see cref="StringComparison"/>, so for one the text of the row is
/// lowered by <see cref="string.ToLower()"/> (SQL <c>LOWER</c>) and compared with an operand lowered invariantly: the
/// culture of the server the query is written on is not that of the database.</para>
/// </remarks>
[RequiresDynamicCode(BitDataGridQueryableProcessor.RequiresDynamicCodeMessage)]
internal static class BitDataGridFilterExpressions
{
    private static readonly MethodInfo ToLower = typeof(string).GetMethod(nameof(string.ToLower), Type.EmptyTypes)!;
    private static readonly MethodInfo StringContains = typeof(string).GetMethod(nameof(string.Contains), [typeof(string)])!;
    private static readonly MethodInfo StringStartsWith = typeof(string).GetMethod(nameof(string.StartsWith), [typeof(string)])!;
    private static readonly MethodInfo StringEndsWith = typeof(string).GetMethod(nameof(string.EndsWith), [typeof(string)])!;
    private static readonly MethodInfo OrdinalContains = typeof(string).GetMethod(nameof(string.Contains), [typeof(string), typeof(StringComparison)])!;
    private static readonly MethodInfo OrdinalStartsWith = typeof(string).GetMethod(nameof(string.StartsWith), [typeof(string), typeof(StringComparison)])!;
    private static readonly MethodInfo OrdinalEndsWith = typeof(string).GetMethod(nameof(string.EndsWith), [typeof(string), typeof(StringComparison)])!;
    private static readonly MethodInfo OrdinalEquals = typeof(string).GetMethod(nameof(string.Equals), [typeof(string), typeof(string), typeof(StringComparison)])!;
    private static readonly PropertyInfo DateTimeDate = typeof(DateTime).GetProperty(nameof(DateTime.Date))!;
    private static readonly PropertyInfo DateTimeOffsetDate = typeof(DateTimeOffset).GetProperty(nameof(DateTimeOffset.Date))!;

    /// <summary>The tree as a predicate over one parameter, or null for no tree. <paramref name="inMemory"/> says the
    /// expression runs over rows in memory, not through a provider that has to translate it.</summary>
    public static Expression<Func<TItem, bool>>? Build<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TItem>(BitDataGridFilterTree<TItem>? tree, bool inMemory = false)
    {
        if (tree is null) return null;

        var param = Expression.Parameter(typeof(TItem), "x");
        return Expression.Lambda<Func<TItem, bool>>(Build(tree, param, inMemory), param);
    }

    private static Expression Build<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TItem>(BitDataGridFilterTree<TItem> tree, ParameterExpression param, bool inMemory)
    {
        if (tree is BitDataGridFilterTree<TItem>.Condition condition)
        {
            var lambda = condition.Accessor.PropertyLambda;
            var member = BitDataGridQueryableProcessor.ReplaceParameter(lambda.Body, lambda.Parameters[0], param);
            return Condition(condition.Read, member, inMemory);
        }

        var group = (BitDataGridFilterTree<TItem>.Group)tree;
        var body = Build(group.Children[0], param, inMemory);
        for (var i = 1; i < group.Children.Length; i++)
        {
            var next = Build(group.Children[i], param, inMemory);
            body = group.Logic is BitDataGridFilterLogic.Or ? Expression.OrElse(body, next) : Expression.AndAlso(body, next);
        }

        return group.Negated ? Expression.Not(body) : body;
    }

    /// <summary>One condition over <paramref name="member"/>, the property's value read off the row.</summary>
    public static Expression Condition(BitDataGridFilterCondition c, Expression member, bool inMemory = false)
    {
        var type = member.Type;
        var underlying = Nullable.GetUnderlyingType(type) ?? type;
        var canBeNull = type.IsValueType is false || underlying != type;

        Expression IsNull() => canBeNull ? Expression.Equal(member, Expression.Constant(null, type)) : Expression.Constant(false);
        Expression Guard(Expression test) => canBeNull ? Expression.AndAlso(Expression.NotEqual(member, Expression.Constant(null, type)), test) : test;
        Expression Constant(object value) => Expression.Constant(value, type);
        Expression Lowered() => Expression.Call(member, ToLower);
        Expression DateOf() => Expression.Property(underlying != type ? Expression.Convert(member, underlying) : member,
            underlying == typeof(DateTimeOffset) ? DateTimeOffsetDate : DateTimeDate);
        Expression Day(object value) => Expression.Constant(value is DateTimeOffset dto ? dto.Date : ((DateTime)value).Date, typeof(DateTime));

        Expression Equal(object value, bool day)
            => underlying == typeof(string) ? TextEqual((string)value)
             : day ? Expression.Equal(DateOf(), Day(value))
             : Expression.Equal(member, Constant(value));

        Expression TextEqual(string value)
            => inMemory ? Expression.Call(OrdinalEquals, member, Expression.Constant(value), Expression.Constant(StringComparison.OrdinalIgnoreCase))
             : Expression.Equal(Lowered(), Expression.Constant(value.ToLowerInvariant()));

        Expression TextMatch(string term, MethodInfo translated, MethodInfo ordinal)
            => inMemory ? Expression.Call(member, ordinal, Expression.Constant(term), Expression.Constant(StringComparison.OrdinalIgnoreCase))
             : Expression.Call(Lowered(), translated, Expression.Constant(term.ToLowerInvariant()));

        switch (c.Operator)
        {
            case BitDataGridFilterOperator.IsEmpty:
                return IsEmpty();
            case BitDataGridFilterOperator.IsNotEmpty:
                return Expression.Not(IsEmpty());
            case BitDataGridFilterOperator.Contains:
            case BitDataGridFilterOperator.DoesNotContain:
            case BitDataGridFilterOperator.StartsWith:
            case BitDataGridFilterOperator.EndsWith:
            {
                var term = (string)c.Value!;
                var match = c.Operator switch
                {
                    BitDataGridFilterOperator.StartsWith => TextMatch(term, StringStartsWith, OrdinalStartsWith),
                    BitDataGridFilterOperator.EndsWith => TextMatch(term, StringEndsWith, OrdinalEndsWith),
                    _ => TextMatch(term, StringContains, OrdinalContains),
                };
                return c.Operator is BitDataGridFilterOperator.DoesNotContain
                    ? Expression.OrElse(IsNull(), Expression.Not(match))
                    : Guard(match);
            }
            case BitDataGridFilterOperator.Equals:
                return Guard(Equal(c.Value!, c.Day));
            case BitDataGridFilterOperator.NotEquals:
                return canBeNull ? Expression.OrElse(IsNull(), Expression.Not(Equal(c.Value!, c.Day))) : Expression.Not(Equal(c.Value!, c.Day));
            case BitDataGridFilterOperator.GreaterThan:
                return Guard(Expression.GreaterThan(member, Constant(c.Value!)));
            case BitDataGridFilterOperator.GreaterThanOrEqual:
                return Guard(Expression.GreaterThanOrEqual(member, Constant(c.Value!)));
            case BitDataGridFilterOperator.LessThan:
                return Guard(Expression.LessThan(member, Constant(c.Value!)));
            case BitDataGridFilterOperator.LessThanOrEqual:
                return Guard(Expression.LessThanOrEqual(member, Constant(c.Value!)));
            case BitDataGridFilterOperator.In:
                return InSet();
            case BitDataGridFilterOperator.NotIn:
                return Expression.Not(InSet());
            case BitDataGridFilterOperator.Between:
                return Guard(InRange());
            case BitDataGridFilterOperator.NotBetween:
                return Guard(Expression.Not(InRange()));
            default:
                return Expression.Constant(true);
        }

        Expression IsEmpty()
            => underlying == typeof(string)
                ? Expression.OrElse(IsNull(), Expression.Equal(member, Expression.Constant(string.Empty)))
                : IsNull();

        Expression InSet()
        {
            var members = c.Set.Where(m => m is not null).ToArray();
            var withNull = members.Length < c.Set.Length;

            Expression? match = null;
            if (members.Length > 0)
            {
                if (underlying == typeof(string) && inMemory)
                {
                    match = Expression.Call(typeof(Enumerable), nameof(Enumerable.Contains), [typeof(string)],
                        Expression.Constant(members.Cast<string>().ToArray(), typeof(string[])), member,
                        Expression.Constant(StringComparer.OrdinalIgnoreCase, typeof(IEqualityComparer<string>)));
                }
                else if (underlying == typeof(string))
                {
                    var lowered = members.Select(m => ((string)m!).ToLowerInvariant()).Distinct().ToArray();
                    match = Expression.Call(typeof(Enumerable), nameof(Enumerable.Contains), [typeof(string)],
                        Expression.Constant(lowered, typeof(string[])), Lowered());
                }
                else if (underlying == typeof(DateTime) || underlying == typeof(DateTimeOffset))
                {
                    // A midnight member means its whole day, which no IN list can say, so the members are an OR.
                    foreach (var m in members)
                    {
                        var equal = Equal(m!, BitDataGridFilterCondition.IsMidnight(m!));
                        match = match is null ? equal : Expression.OrElse(match, equal);
                    }
                }
                else
                {
                    var array = Array.CreateInstance(type, members.Length);
                    for (var i = 0; i < members.Length; i++) array.SetValue(members[i], i);
                    match = Expression.Call(typeof(Enumerable), nameof(Enumerable.Contains), [type],
                        Expression.Constant(array, array.GetType()), member);
                }
            }

            if (match is null) return IsNull();
            return withNull ? Expression.OrElse(IsNull(), Guard(match)) : Guard(match);
        }

        Expression InRange()
        {
            Expression? low = c.From is null ? null
                : c.FromDay ? Expression.GreaterThanOrEqual(DateOf(), Day(c.From))
                : Expression.GreaterThanOrEqual(member, Constant(c.From));
            Expression? high = c.To is null ? null
                : c.ToDay ? Expression.LessThanOrEqual(DateOf(), Day(c.To))
                : Expression.LessThanOrEqual(member, Constant(c.To));

            return low is null ? high! : high is null ? low : Expression.AndAlso(low, high);
        }
    }
}
