using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq.Expressions;
using System.Text.Json;

namespace Bit.BlazorUI;

/// <summary>
/// Applies, checks, describes and stores a filter tree (a <see cref="BitDataGridFilterGroup"/> of conditions and
/// groups) without a grid: over rows in memory, over an <see cref="IQueryable{T}"/> on a server, as a sentence and as
/// JSON.
/// </summary>
/// <remarks>
/// <para><b>The fields are an allow-list.</b> A condition is applied only when it names the <see cref="BitDataGridFilterField.Id"/>
/// of a field given, and only through that field's <see cref="BitDataGridFilterField.Path"/>, so a tree that comes
/// from outside - a request, a URL, storage - cannot read a property the app did not list. Nothing in a tree is ever
/// compiled from text: a path is resolved to properties, an operator is an enum member and a value a constant of the
/// property's type.</para>
/// <para>What cannot be applied is left out, never read as false: a condition with no field, an unknown field, a field
/// whose path names no property, no operator, no value, a value that cannot be of the property's type, an operator the
/// field does not list or the type cannot compare by; a group with nothing left in it; and the parts past
/// <see cref="MaxDepth"/> or <see cref="MaxNodes"/>. <see cref="Validate{TItem}"/> says which and why.</para>
/// <para><b>Text ignores case</b>, by <see cref="StringComparison.OrdinalIgnoreCase"/> wherever the rows are in memory,
/// an <c>AsQueryable()</c> over them included. A provider has no such comparison to translate: it is given both sides in
/// lower case, and the database's own lower-casing and collation decide the rest (accents, the Turkish dotless I).</para>
/// </remarks>
public static class BitDataGridFilter
{
    /// <summary>How deep groups may nest, the root being the first. Deeper groups are left out of a tree, and JSON
    /// nesting them deeper is refused.</summary>
    public const int MaxDepth = 32;

    /// <summary>How many parts, groups and conditions together, a tree may hold. The parts past it are left out of a
    /// tree, and JSON holding more is refused.</summary>
    public const int MaxNodes = 1000;

    /// <summary>The rows of <paramref name="source"/> the filter keeps; all of them when it has nothing to apply.</summary>
    public static IEnumerable<TItem> Apply<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TItem>(
        IEnumerable<TItem> source, BitDataGridFilterNode? filter, IEnumerable<BitDataGridFilterField> fields)
    {
        ArgumentNullException.ThrowIfNull(source);

        return BitDataGridFilterTree<TItem>.Prepare(filter, fields) is { } tree ? source.Where(tree.Compile()) : source;
    }

    /// <summary>The filter composed onto <paramref name="source"/> as one <c>Where</c>, which a provider such as EF Core
    /// runs at the source (one SQL <c>WHERE</c>); <paramref name="source"/> itself when the filter has nothing to apply.</summary>
    [RequiresDynamicCode(BitDataGridQueryableProcessor.RequiresDynamicCodeMessage)]
    public static IQueryable<TItem> Apply<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TItem>(
        IQueryable<TItem> source, BitDataGridFilterNode? filter, IEnumerable<BitDataGridFilterField> fields)
    {
        ArgumentNullException.ThrowIfNull(source);

        var tree = BitDataGridFilterTree<TItem>.Prepare(filter, fields);
        // LINQ to Objects runs the expression as it is, so there the text is compared exactly as in memory.
        return BitDataGridFilterExpressions.Build(tree, inMemory: source.Provider is EnumerableQuery) is { } predicate ? source.Where(predicate) : source;
    }

    /// <summary>The filter as a predicate expression for a provider to translate, or <c>null</c> when it has nothing to
    /// apply. It lowers the text of the rows by <see cref="string.ToLower()"/>, the form a provider translates, which
    /// follows the current culture where the expression is compiled and run here: use <see cref="ToPredicate{TItem}"/> for that.</summary>
    [RequiresDynamicCode(BitDataGridQueryableProcessor.RequiresDynamicCodeMessage)]
    public static Expression<Func<TItem, bool>>? ToExpression<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TItem>(
        BitDataGridFilterNode? filter, IEnumerable<BitDataGridFilterField> fields)
        => BitDataGridFilterExpressions.Build(BitDataGridFilterTree<TItem>.Prepare(filter, fields));

    /// <summary>
    /// The filter as a test of one row, prepared once (fields resolved, values coerced) and then run with nothing more
    /// to work out; a test every row passes when the filter has nothing to apply. It agrees with both <c>Apply</c>
    /// overloads on every row in memory, nulls included, in every culture; a provider running
    /// <see cref="ToExpression{TItem}"/> can differ only in how it compares text.
    /// </summary>
    public static Func<TItem, bool> ToPredicate<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TItem>(
        BitDataGridFilterNode? filter, IEnumerable<BitDataGridFilterField> fields)
        => BitDataGridFilterTree<TItem>.Prepare(filter, fields)?.Compile() ?? (static _ => true);

    /// <summary>
    /// What keeps parts of the filter from being applied, in the order they appear, as far as the fields say: an empty list
    /// when nothing does. Never throws over what the tree holds. It does not know the rows, so a field whose path names no
    /// property of theirs, or whose <see cref="BitDataGridFilterField.ValueType"/> is not the property's, goes unnoticed;
    /// <see cref="Validate{TItem}"/> checks those too.
    /// </summary>
    public static IReadOnlyList<BitDataGridFilterIssue> Validate(BitDataGridFilterNode? filter, IEnumerable<BitDataGridFilterField> fields)
    {
        ArgumentNullException.ThrowIfNull(fields);

        var byId = BitDataGridFilterField.ById(fields);
        return FindIssues(filter, condition => CheckCondition(condition, byId));
    }

    /// <summary>
    /// What keeps parts of the filter from being applied over rows of <typeparamref name="TItem"/>, in the order they
    /// appear: an empty list when every part can be. Never throws over what the tree holds; the parts it reports are
    /// exactly the ones <c>Apply</c>, <see cref="ToExpression{TItem}"/> and <see cref="ToPredicate{TItem}"/> leave out.
    /// </summary>
    public static IReadOnlyList<BitDataGridFilterIssue> Validate<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TItem>(
        BitDataGridFilterNode? filter, IEnumerable<BitDataGridFilterField> fields)
    {
        ArgumentNullException.ThrowIfNull(fields);

        var byId = BitDataGridFilterField.ById(fields);
        var accessors = new Dictionary<string, BitDataGridPropertyAccessor<TItem>?>(StringComparer.Ordinal);
        return FindIssues(filter, condition => BitDataGridFilterTree<TItem>.TryPrepare(condition, byId, accessors, out _));
    }

    private static List<BitDataGridFilterIssue> FindIssues(BitDataGridFilterNode? filter, Func<BitDataGridFilterDescriptor, BitDataGridFilterIssueKind?> check)
    {
        var issues = new List<BitDataGridFilterIssue>();
        if (filter is null) return issues;

        var count = 0;
        var tooLarge = false;
        Visit(filter, 1);
        return issues;

        void Visit(BitDataGridFilterNode node, int depth)
        {
            if (++count > MaxNodes)
            {
                if (tooLarge is false) issues.Add(new(node, BitDataGridFilterIssueKind.TooLarge));
                tooLarge = true;
                return;
            }

            if (node is BitDataGridFilterDescriptor condition)
            {
                if (check(condition) is { } kind) issues.Add(new(condition, kind));
                return;
            }

            if (node is not BitDataGridFilterGroup group) return;
            if (depth > MaxDepth)
            {
                issues.Add(new(group, BitDataGridFilterIssueKind.TooDeep));
                return;
            }

            var children = group.Children?.Where(c => c is not null).ToList() ?? [];
            if (children.Count == 0 && depth > 1) issues.Add(new(group, BitDataGridFilterIssueKind.EmptyGroup));
            foreach (var child in children)
            {
                if (tooLarge) break;
                Visit(child, depth + 1);
            }
        }
    }

    /// <summary>
    /// The filter as a sentence for people: <i>Category is any of Books, Music and not (Price is at least 10 or Stock is
    /// blank)</i>. Parts that cannot be applied are left out; an empty string when nothing is left. Values are written in
    /// <paramref name="culture"/> (the current culture when null), enum members by their <c>[Display]</c> name and a
    /// field's options by their text. It is text only: nothing reads it back.
    /// </summary>
    public static string Describe(BitDataGridFilterNode? filter, IEnumerable<BitDataGridFilterField> fields,
        BitFilterBuilderStrings? strings = null, IFormatProvider? culture = null)
    {
        ArgumentNullException.ThrowIfNull(fields);

        strings ??= BitFilterBuilderStrings.Default;
        culture ??= CultureInfo.CurrentCulture;
        var byId = BitDataGridFilterField.ById(fields);
        var count = 0;
        return Write(filter, 1, out _) ?? string.Empty;

        string? Write(BitDataGridFilterNode? node, int depth, out int parts)
        {
            parts = 0;
            if (node is null || ++count > MaxNodes) return null;

            if (node is BitDataGridFilterDescriptor condition)
            {
                parts = 1;
                return DescribeCondition(condition, byId, strings, culture);
            }

            if (node is not BitDataGridFilterGroup group || depth > MaxDepth || group.Children is null) return null;

            var texts = new List<string>();
            foreach (var child in group.Children)
            {
                if (count >= MaxNodes) break;
                if (Write(child, depth + 1, out var childParts) is not { } text) continue;
                // A group of more than one part inside another is set apart, so the reader sees what binds to what.
                texts.Add(childParts > 1 && child is BitDataGridFilterGroup { Negated: false } ? strings.Format(culture, s => s.GroupFormat, text) : text);
            }

            if (texts.Count == 0) return null;

            parts = texts.Count;
            var joined = string.Join($" {(group.Logic is BitDataGridFilterLogic.Or ? strings.Or : strings.And)} ", texts);
            if (group.Negated)
            {
                parts = 1;
                return strings.Format(culture, s => s.NotFormat, joined);
            }

            return joined;
        }
    }

    /// <summary>
    /// The filter as JSON, which <see cref="FromJson(string)"/> reads back:
    /// <c>{ "v": 1, "logic": "and", "rules": [ { "field": "Price", "op": "greaterThan", "value": 10 }, ... ] }</c>.
    /// Operators are written by name and values as JSON values (dates in ISO 8601, enum members by name). A null filter
    /// is written as an empty one, and a lone condition as the group of one it stands for.
    /// </summary>
    public static string ToJson(BitDataGridFilterNode? filter) => BitDataGridFilterJson.Write(filter);

    /// <summary>
    /// Reads a filter written by <see cref="ToJson"/>. Values stay <see cref="JsonElement"/>s, which are turned into
    /// values of each property's type when the filter is applied; read with the fields
    /// (<see cref="FromJson(string, IEnumerable{BitDataGridFilterField}?)"/>) to have them typed at once.
    /// </summary>
    /// <exception cref="JsonException">The text is not JSON, not a filter, nests its groups deeper than
    /// <see cref="MaxDepth"/> or holds more than <see cref="MaxNodes"/> parts.</exception>
    /// <exception cref="NotSupportedException">The filter is of a newer version than this release reads.</exception>
    public static BitDataGridFilterGroup FromJson(string json) => BitDataGridFilterJson.Read(json, null);

    /// <summary>
    /// Reads a filter written by <see cref="ToJson"/>, each value turned into one of its field's
    /// <see cref="BitDataGridFilterField.ValueType"/>. A value that cannot be one is kept as it is, so
    /// <see cref="Validate{TItem}"/> reports it, and applying the filter leaves its condition out.
    /// </summary>
    /// <inheritdoc cref="FromJson(string)" path="/exception"/>
    public static BitDataGridFilterGroup FromJson(string json, IEnumerable<BitDataGridFilterField>? fields) => BitDataGridFilterJson.Read(json, fields);

    /// <summary><see cref="FromJson(string, IEnumerable{BitDataGridFilterField}?)"/> that returns <c>false</c> rather
    /// than throwing over JSON it cannot read.</summary>
    public static bool TryFromJson(string? json, IEnumerable<BitDataGridFilterField>? fields, [NotNullWhen(true)] out BitDataGridFilterGroup? filter)
    {
        filter = null;
        if (json is null) return false;

        try
        {
            filter = BitDataGridFilterJson.Read(json, fields);
            return true;
        }
        catch (Exception e) when (e is JsonException or NotSupportedException)
        {
            return false;
        }
    }

    /// <summary>A copy of the filter that shares nothing with it but the values themselves (a list of values is
    /// copied), so editing one leaves the other as it was. Parts past the limits are not copied.</summary>
    [return: NotNullIfNotNull(nameof(filter))]
    public static BitDataGridFilterGroup? Clone(BitDataGridFilterGroup? filter)
    {
        if (filter is null) return null;

        var count = 0;
        return CloneGroup(filter, 1, ref count);

        static BitDataGridFilterGroup CloneGroup(BitDataGridFilterGroup group, int depth, ref int count)
        {
            ++count;
            var copy = new BitDataGridFilterGroup { Logic = group.Logic, Negated = group.Negated };
            if (group.Children is null) return copy;

            foreach (var child in group.Children)
            {
                if (count >= MaxNodes) break;
                switch (child)
                {
                    case BitDataGridFilterGroup g when depth < MaxDepth:
                        copy.Children.Add(CloneGroup(g, depth + 1, ref count));
                        break;
                    case BitDataGridFilterDescriptor d:
                        ++count;
                        copy.Children.Add(new BitDataGridFilterDescriptor
                        {
                            ColumnId = d.ColumnId,
                            Operator = d.Operator,
                            Value = d.Value is System.Collections.IEnumerable items and not string
                                ? items.Cast<object?>().ToList()
                                : d.Value,
                        });
                        break;
                }
            }

            return copy;
        }
    }

    /// <summary>The conditions of the filter in the order they appear, the incomplete ones included, those past the limits not.</summary>
    internal static List<BitDataGridFilterDescriptor> Conditions(BitDataGridFilterNode? filter)
    {
        var conditions = new List<BitDataGridFilterDescriptor>();
        var count = 0;
        Visit(filter, 1);
        return conditions;

        void Visit(BitDataGridFilterNode? node, int depth)
        {
            if (node is null || ++count > MaxNodes) return;

            if (node is BitDataGridFilterDescriptor condition) conditions.Add(condition);
            else if (node is BitDataGridFilterGroup { Children: { } children } && depth <= MaxDepth)
            {
                foreach (var child in children)
                {
                    if (count >= MaxNodes) break;
                    Visit(child, depth + 1);
                }
            }
        }
    }

    /// <summary>A copy of the filter whose values read from JSON are of their fields' types, as far as the fields say.</summary>
    [return: NotNullIfNotNull(nameof(filter))]
    internal static BitDataGridFilterGroup? CloneTyped(BitDataGridFilterGroup? filter, IEnumerable<BitDataGridFilterField> fields)
    {
        var copy = Clone(filter);
        var byId = BitDataGridFilterField.ById(fields);
        foreach (var condition in Conditions(copy))
        {
            if (condition.ColumnId is null || byId.TryGetValue(condition.ColumnId, out var field) is false || field.ValueType is not { } type) continue;

            condition.Value = condition.Value switch
            {
                JsonElement json => BitDataGridFilterJson.Coerce(json, type),
                List<object?> items => items.ConvertAll(item => item is JsonElement json ? BitDataGridFilterJson.Coerce(json, type) : item),
                var value => value,
            };
        }

        return copy;
    }

    // What keeps one condition from being applied, read against its field alone: null when nothing does.
    internal static BitDataGridFilterIssueKind? CheckCondition(BitDataGridFilterDescriptor condition, Dictionary<string, BitDataGridFilterField> fields)
    {
        if (string.IsNullOrWhiteSpace(condition.ColumnId)) return BitDataGridFilterIssueKind.MissingField;
        if (fields.TryGetValue(condition.ColumnId, out var field) is false) return BitDataGridFilterIssueKind.UnknownField;

        return BitDataGridFilterCondition.TryRead(condition, field, field.ValueType, field.ValueCanBeNull, out _);
    }

    private static string? DescribeCondition(BitDataGridFilterDescriptor condition, Dictionary<string, BitDataGridFilterField> fields,
        BitFilterBuilderStrings strings, IFormatProvider culture)
    {
        if (CheckCondition(condition, fields) is not null) return null;

        var field = fields[condition.ColumnId];
        var title = field.Title ?? field.Id;
        var type = field.ValueType;

        // The values as the field's type when it is known, so an option or an enum member is found by its value.
        object? Typed(object? value) => type is not null && BitDataGridFilterCondition.TryCoerce(value, type, out var t) ? t : BitDataGridFilterCondition.Unwrap(value);
        string Text(object? value) => FormatValue(Typed(value), field, strings, culture);
        string F(Func<BitFilterBuilderStrings, string> format, params object?[] args) => strings.Format(culture, format, [title, .. args]);

        // A date comes after another rather than being greater than it.
        var date = field.IsDate;
        Func<BitFilterBuilderStrings, string> greater = date ? s => s.AfterFormat : s => s.GreaterThanFormat;
        Func<BitFilterBuilderStrings, string> atLeast = date ? s => s.OnOrAfterFormat : s => s.GreaterThanOrEqualFormat;
        Func<BitFilterBuilderStrings, string> less = date ? s => s.BeforeFormat : s => s.LessThanFormat;
        Func<BitFilterBuilderStrings, string> atMost = date ? s => s.OnOrBeforeFormat : s => s.LessThanOrEqualFormat;

        var value = condition.Value;
        switch (condition.Operator)
        {
            case BitDataGridFilterOperator.IsEmpty: return F(s => s.IsEmptyFormat);
            case BitDataGridFilterOperator.IsNotEmpty: return F(s => s.IsNotEmptyFormat);
            case BitDataGridFilterOperator.In or BitDataGridFilterOperator.NotIn:
            {
                // The members the condition compares with, null included, not the ones it leaves out.
                var members = BitDataGridFilterCondition.Unwrap(value) is System.Collections.IEnumerable items and not string
                    ? BitDataGridFilterCondition.ReadSet(items, type, field.ValueCanBeNull, out _)
                    : [];
                var list = string.Join(strings.ListSeparator, members.Select(Text));
                return F(condition.Operator is BitDataGridFilterOperator.In ? s => s.InFormat : s => s.NotInFormat, list);
            }
            case BitDataGridFilterOperator.Between or BitDataGridFilterOperator.NotBetween:
            {
                BitDataGridFilterCondition.TryGetRange(value, out var from, out var to);
                var between = condition.Operator is BitDataGridFilterOperator.Between;
                if (from is null) return F(between ? atMost : greater, Text(to));
                if (to is null) return F(between ? atLeast : less, Text(from));
                return F(between ? s => s.BetweenFormat : s => s.NotBetweenFormat, Text(from), Text(to));
            }
        }

        Func<BitFilterBuilderStrings, string> format = condition.Operator switch
        {
            BitDataGridFilterOperator.Contains => s => s.ContainsFormat,
            BitDataGridFilterOperator.DoesNotContain => s => s.DoesNotContainFormat,
            BitDataGridFilterOperator.StartsWith => s => s.StartsWithFormat,
            BitDataGridFilterOperator.EndsWith => s => s.EndsWithFormat,
            BitDataGridFilterOperator.Equals => s => s.EqualsFormat,
            BitDataGridFilterOperator.NotEquals => s => s.NotEqualsFormat,
            BitDataGridFilterOperator.GreaterThan => greater,
            BitDataGridFilterOperator.GreaterThanOrEqual => atLeast,
            BitDataGridFilterOperator.LessThan => less,
            _ => atMost,
        };
        return F(format, Text(value));
    }

    private static string FormatValue(object? value, BitDataGridFilterField field, BitFilterBuilderStrings strings, IFormatProvider culture)
    {
        if (field.Options is { Count: > 0 } options)
        {
            foreach (var option in options)
            {
                if (option is not null && Equals(BitDataGridFilterCondition.Unwrap(option.Value), value)) return option.Text ?? Plain(value);
            }
        }

        return Plain(value);

        string Plain(object? v) => v switch
        {
            null => strings.BlankValue,
            string s => strings.Format(culture, w => w.TextValueFormat, s),
            bool b => b ? strings.True : strings.False,
            Enum e => e.GetDisplayName() ?? e.ToString(),
            DateTime dt => dt.ToString(dt.TimeOfDay == TimeSpan.Zero ? "d" : "g", culture),
            DateTimeOffset dto => dto.ToString(dto.TimeOfDay == TimeSpan.Zero ? "d" : "g", culture),
            DateOnly d => d.ToString("d", culture),
            IFormattable f => f.ToString(null, culture),
            _ => v.ToString() ?? string.Empty,
        };
    }
}
