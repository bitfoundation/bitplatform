using System.Globalization;
using System.Diagnostics.CodeAnalysis;

namespace Bit.BlazorUI;

/// <summary>
/// Client-side data pipeline: filtering, multi-sorting, grouping and aggregation.
/// </summary>
internal static class BitDataGridDataProcessor
{
    public static IReadOnlyList<TItem> Filter<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TItem>(
        IEnumerable<TItem> source,
        IReadOnlyList<BitDataGridFilterDescriptor> filters,
        IReadOnlyDictionary<string, BitDataGridColumn<TItem>> columns)
    {
        if (filters.Count == 0)
            return source as IReadOnlyList<TItem> ?? source.ToList();

        var query = source;
        foreach (var filter in filters)
        {
            if (!columns.TryGetValue(filter.ColumnId, out var column) || column.Accessor is null)
                continue;
            var operand = new BitDataGridFilterOperand(filter);
            if (operand.IsInvalidRange(column.Accessor.PropertyType)) continue;
            var col = column;
            var text = column.FilterText;
            query = query.Where(item => Matches(col.Accessor!.GetValue(item), operand, text));
        }
        return query.ToList();
    }

    /// <summary>
    /// Whether a single row satisfies every filter descriptor - the per-row form of
    /// <see cref="Filter"/>, for pipelines that decide row by row rather than over a flat sequence
    /// (the tree grid, which must keep a non-matching row whose descendants match).
    /// </summary>
    public static bool MatchesFilters<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TItem>(
        TItem item,
        IReadOnlyList<BitDataGridFilterOperand> filters,
        IReadOnlyDictionary<string, BitDataGridColumn<TItem>> columns)
    {
        for (int i = 0; i < filters.Count; i++)
        {
            var operand = filters[i];
            if (!columns.TryGetValue(operand.Filter.ColumnId, out var column) || column.Accessor is null) continue;
            if (operand.IsInvalidRange(column.Accessor.PropertyType)) continue;
            if (!Matches(column.Accessor.GetValue(item), operand, column.FilterText)) return false;
        }
        return true;
    }

    /// <summary>
    /// Whether a single row matches the quick-search term - the per-row form of <see cref="Search"/>.
    /// A blank term matches every row; a term with no searchable column to read matches none.
    /// </summary>
    public static bool MatchesSearch<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TItem>(
        TItem item,
        string? term,
        IReadOnlyList<BitDataGridColumn<TItem>> columns)
    {
        if (string.IsNullOrWhiteSpace(term)) return true;

        var needle = term.Trim();
        for (int i = 0; i < columns.Count; i++)
        {
            var column = columns[i];
            if (!column.IsSearchable) continue;
            if (column.GetSearchText(item).Contains(needle, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    /// <summary>
    /// Applies the grid-wide quick-search term: a row matches when <b>any</b> searchable column's
    /// formatted display text (its <c>ValueText</c>, an enum member's <c>[Display]</c> name) contains
    /// the term (case-insensitively), so the user searches exactly what the grid renders. A blank term matches every row; a term with no searchable column to
    /// read matches none - the same contract <see cref="BitDataGridQueryableProcessor.ApplySearch"/>
    /// applies over an <see cref="IQueryable{T}"/> source.
    /// </summary>
    public static IReadOnlyList<TItem> Search<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TItem>(
        IEnumerable<TItem> source,
        string? term,
        IReadOnlyList<BitDataGridColumn<TItem>> columns)
    {
        if (string.IsNullOrWhiteSpace(term))
            return source as IReadOnlyList<TItem> ?? source.ToList();

        // Materialize the searchable columns once instead of re-filtering the column list per row.
        var searchable = columns.Where(c => c.IsSearchable).ToList();
        if (searchable.Count == 0) return Array.Empty<TItem>();

        var needle = term.Trim();
        var result = new List<TItem>();
        foreach (var item in source)
        {
            foreach (var column in searchable)
            {
                // GetSearchText is the column's "value as text": the ExportValue selector when one is
                // supplied (which is what makes a template-only column searchable), and the text the
                // cell shows the field value by otherwise (its ValueText, an enum's [Display] name).
                if (column.GetSearchText(item).Contains(needle, StringComparison.OrdinalIgnoreCase))
                {
                    result.Add(item);
                    break;
                }
            }
        }
        return result;
    }

    public static IReadOnlyList<TItem> Sort<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TItem>(
        IReadOnlyList<TItem> source,
        IReadOnlyList<BitDataGridSortDescriptor> sorts,
        IReadOnlyDictionary<string, BitDataGridColumn<TItem>> columns)
    {
        var levels = SortLevels(source, sorts, columns);
        return levels.Count == 0 ? source : SortByLevels(source, levels);
    }

    /// <summary>
    /// The levels of a sort, the first one first: each active sort whose column has a sort key, with the keys of the
    /// rows read once, in the rows' order.
    /// </summary>
    internal static List<BitDataGridSortLevel<TItem>> SortLevels<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TItem>(
        IReadOnlyList<TItem> source,
        IReadOnlyList<BitDataGridSortDescriptor> sorts,
        IReadOnlyDictionary<string, BitDataGridColumn<TItem>> columns)
    {
        var levels = new List<BitDataGridSortLevel<TItem>>();
        foreach (var sort in sorts.Where(s => s.Direction != BitDataGridSortDirection.None).OrderBy(s => s.Priority))
        {
            // SortKey resolves the column's custom SortBy selector when present, falling back to the
            // field accessor - so template-only columns with a SortBy participate in sorting too.
            if (!columns.TryGetValue(sort.ColumnId, out var column) || column.SortKey is not { } key)
                continue;

            var keys = new object?[source.Count];
            for (var i = 0; i < keys.Length; i++) keys[i] = key(source[i]);

            levels.Add(new(sort.ColumnId, sort.Direction == BitDataGridSortDirection.Descending, key, column.Comparer, keys));
        }
        return levels;
    }

    /// <summary>
    /// Sorts the rows by the keys of these levels: by the first level's, then the next one's among the rows the first
    /// ranks equal, and so on; stable, so rows every level ranks equal keep their order.
    /// </summary>
    internal static List<TItem> SortByLevels<TItem>(IReadOnlyList<TItem> source, IReadOnlyList<BitDataGridSortLevel<TItem>> levels)
    {
        var rows = new List<TItem>(source.Count);
        if (levels.Count == 0)
        {
            rows.AddRange(source);
            return rows;
        }

        // The positions are sorted in place rather than through OrderBy, which copies them and the keys of every level
        // once more: over 100,000 rows those copies are large objects, whose garbage a later sort waits for.
        var order = new int[source.Count];
        for (var i = 0; i < order.Length; i++) order[i] = i;

        // Built from the last level up, each one going on to the next where it ranks two rows equal.
        Comparison<int>? comparison = null;
        for (var l = levels.Count - 1; l >= 0; l--) comparison = LevelComparison(levels[l], comparison);
        Array.Sort(order, comparison!);

        foreach (var index in order) rows.Add(source[index]);
        return rows;
    }

    /// <summary>
    /// Compares the rows at two positions by one level, by the next one where it ranks them equal, and by the positions
    /// themselves after the last: rows every level ranks equal keep their order, whichever way the levels sort.
    /// </summary>
    private static Comparison<int> LevelComparison<TItem>(BitDataGridSortLevel<TItem> level, Comparison<int>? next)
    {
        // A column may supply its own comparer (e.g. a domain ordering the default value comparer
        // can't express); otherwise the shared null-safe value comparer's order is used, through the
        // comparer it picks for this column's keys (see BitDataGridValueComparer.For).
        var keys = level.Keys;
        var comparer = level.ColumnComparer ?? BitDataGridValueComparer.For(keys);
        var above = level.Descending ? -1 : 1;

        return (a, b) =>
        {
            // The sort may compare a position with itself, which a comparer of the app's is not asked about.
            if (a == b) return 0;

            var result = comparer.Compare(keys[a], keys[b]);
            if (result == 0) return next is null ? a - b : next(a, b);

            return result > 0 ? above : -above;
        };
    }

    public static List<BitDataGridGroup<TItem>> Group<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TItem>(
        IReadOnlyList<TItem> source,
        IReadOnlyList<BitDataGridGroupDescriptor> groups,
        IReadOnlyDictionary<string, BitDataGridColumn<TItem>> columns)
    {
        if (groups.Count == 0) return new List<BitDataGridGroup<TItem>>();

        // Drop stale descriptors that no longer map to a field-backed column up front, mirroring the
        // filter/sort paths that silently ignore unknown columns. Without this, a single invalid
        // descriptor would short-circuit BuildGroups and blank the entire grouped view instead of
        // degrading gracefully to the remaining valid groupings.
        var valid = groups
            .Where(g => columns.TryGetValue(g.ColumnId, out var c) && c.Accessor is not null)
            .ToList();
        if (valid.Count == 0) return new List<BitDataGridGroup<TItem>>();

        return BuildGroups(source, valid, columns, 0, string.Empty);
    }

    private static List<BitDataGridGroup<TItem>> BuildGroups<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TItem>(
        IReadOnlyList<TItem> source,
        IReadOnlyList<BitDataGridGroupDescriptor> groups,
        IReadOnlyDictionary<string, BitDataGridColumn<TItem>> columns,
        int level,
        string parentPath)
    {
        var result = new List<BitDataGridGroup<TItem>>();
        var descriptor = groups[level];
        if (!columns.TryGetValue(descriptor.ColumnId, out var column) || column.Accessor is null)
            return result;

        var grouped = source
            .GroupBy(item => column.Accessor!.GetValue(item), BitDataGridValueEqualityComparer.Instance)
            .Select(g =>
            {
                var keyText = column.FormatValue(g.Key);
                var items = g.ToList();
                // Use a culture-invariant, type-qualified identifier for the path so that distinct keys
                // never collide in collapse/expand state regardless of the current culture's formatting
                // (e.g. "1,5" vs "1.5") or display text shared across different key types.
                var keyId = g.Key switch
                {
                    null => "∅",
                    IFormattable f => $"{g.Key.GetType().FullName ?? g.Key.GetType().Name}:{f.ToString(null, CultureInfo.InvariantCulture)}",
                    _ => $"{g.Key.GetType().FullName ?? g.Key.GetType().Name}:{g.Key}"
                };
                // Include the grouping column id in the path so the collapse/expand state is scoped to
                // the column that produced the group. Without it, changing the grouped column would let
                // a same-valued key at the same level reuse another column's stale expansion state.
                var path = $"{parentPath}/{level}:{descriptor.ColumnId}:{keyId}";
                var isLeaf = level + 1 >= groups.Count;
                // Build the nested collections up front and assign them through the (read-only) init
                // members, so the public group shape stays immutable instead of being mutated via AddRange
                // after construction.
                var group = new BitDataGridGroup<TItem>
                {
                    ColumnId = descriptor.ColumnId,
                    Key = g.Key,
                    KeyText = keyText,
                    Level = level,
                    Path = path,
                    Count = items.Count,
                    // Only leaf groups retain the row list; parent groups rely on Count/Aggregates/SubGroups
                    // so a row isn't referenced again on every ancestor level.
                    Items = isLeaf ? items : new List<TItem>(),
                    SubGroups = isLeaf ? new List<BitDataGridGroup<TItem>>() : BuildGroups(items, groups, columns, level + 1, path),
                    Aggregates = Aggregate(items, columns.Values)
                };
                return group;
            });

        grouped = descriptor.Direction switch
        {
            // None: preserve the original group encounter order rather than implicitly sorting ascending.
            BitDataGridSortDirection.None => grouped,
            BitDataGridSortDirection.Descending => grouped.OrderByDescending(g => g.Key, BitDataGridValueComparer.Instance),
            _ => grouped.OrderBy(g => g.Key, BitDataGridValueComparer.Instance)
        };

        result = grouped.ToList();
        return result;
    }

    public static List<BitDataGridAggregateResult> Aggregate<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TItem>(
        IReadOnlyList<TItem> source,
        IEnumerable<BitDataGridColumn<TItem>> columns)
    {
        var results = new List<BitDataGridAggregateResult>();
        var nullsRemoved = false;
        foreach (var column in columns)
        {
            if (HasAggregate(column) is false) continue;

            // A null entry is no row (a page an OnRead or OnLoadMore handed over can hold one): it is neither counted nor
            // read, by the built-in aggregates or by an AggregateBy of the app's. Looked for once a column aggregates.
            if (nullsRemoved is false)
            {
                nullsRemoved = true;
                if (source.Any(item => item is null)) source = source.Where(item => item is not null).ToList();
            }

            var value = column.AggregateBy is not null ? column.AggregateBy(source) : ComputeAggregate(source, column);
            var type = AggregateType(column);
            results.Add(new BitDataGridAggregateResult
            {
                ColumnId = column.Id,
                Type = type,
                Value = value,
                // A Min or Max is one of the column's own values, written the way its cells write it.
                FormattedValue = column.FormatAggregateValue(type, value)
            });
        }
        return results;
    }

    /// <summary>The aggregates <see cref="Aggregate"/> computes for these columns, described for a data source that
    /// computes them in its place.</summary>
    internal static List<BitDataGridAggregateDescriptor> AggregateDescriptors<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TItem>(
        IEnumerable<BitDataGridColumn<TItem>> columns)
        => columns.Where(c => HasAggregate(c))
                  .Select(c => new BitDataGridAggregateDescriptor { ColumnId = c.Id, Type = AggregateType(c) })
                  .ToList();

    // A custom AggregateBy participates regardless of the declarative Aggregate type (and needs
    // no field accessor); built-in aggregations require both a type and a bound field.
    private static bool HasAggregate<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TItem>(BitDataGridColumn<TItem> column)
        => column.AggregateBy is not null || (column.Aggregate != BitDataGridAggregateType.None && column.Accessor is not null);

    // An AggregateBy value isn't the product of the declarative Aggregate function (which
    // may even be None), so it is reported as Custom instead of echoing a type it didn't run.
    private static BitDataGridAggregateType AggregateType<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TItem>(BitDataGridColumn<TItem> column)
        => column.AggregateBy is not null ? BitDataGridAggregateType.Custom : column.Aggregate;

    private static object? ComputeAggregate<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TItem>(IReadOnlyList<TItem> source, BitDataGridColumn<TItem> column)
    {
        var accessor = column.Accessor!;
        switch (column.Aggregate)
        {
            case BitDataGridAggregateType.Count:
                return source.Count;
            case BitDataGridAggregateType.Sum:
            case BitDataGridAggregateType.Average:
            {
                decimal sum = 0; int n = 0;
                try
                {
                    foreach (var item in source)
                    {
                        if (TryToDecimal(accessor.GetValue(item), out var d)) { sum += d; n++; }
                    }
                }
                catch (OverflowException)
                {
                    return ComputeLargeAggregate(source, column);
                }
                if (column.Aggregate == BitDataGridAggregateType.Sum) return sum;
                return n == 0 ? 0m : sum / n;
            }
            case BitDataGridAggregateType.Min:
            case BitDataGridAggregateType.Max:
            {
                object? best = null;
                foreach (var item in source)
                {
                    var v = accessor.GetValue(item);
                    if (v is null) continue;
                    if (best is null) { best = v; continue; }
                    var cmp = BitDataGridValueComparer.Instance.Compare(v, best);
                    if (column.Aggregate == BitDataGridAggregateType.Min ? cmp < 0 : cmp > 0) best = v;
                }
                return best;
            }
            default:
                return null;
        }
    }

    // A total past the range of a decimal, as a double: it holds one, short of its last digits, where the decimal would
    // take the grid down with an exception.
    private static object ComputeLargeAggregate<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TItem>(IReadOnlyList<TItem> source, BitDataGridColumn<TItem> column)
    {
        double sum = 0; int n = 0;
        foreach (var item in source)
        {
            if (TryToDecimal(column.Accessor!.GetValue(item), out var d)) { sum += (double)d; n++; }
        }

        return column.Aggregate == BitDataGridAggregateType.Average ? sum / n : sum;
    }

    private static bool TryToDecimal(object? value, out decimal result)
    {
        result = 0;
        // A value that is no number is told apart without an exception: a column of them (names, dates) would otherwise
        // throw and catch one per row.
        switch (value)
        {
            case null or DateTime or char:
                return false;
            case string text:
                return decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out result);
            case not IConvertible:
                return false;
        }
        try { result = Convert.ToDecimal(value, CultureInfo.InvariantCulture); return true; }
        catch { return false; }
    }

    // valueText is the text the column shows a value by (its ValueText), which the text operators match in place of the
    // value's own text; null for a column that shows a value by its own text.
    private static bool Matches(object? value, BitDataGridFilterOperand criterion, Func<object?, string>? valueText = null)
    {
        var filter = criterion.Filter;
        switch (filter.Operator)
        {
            case BitDataGridFilterOperator.Unspecified:
                // No operator selected: treat the filter as omitted so it doesn't exclude any rows.
                return true;
            case BitDataGridFilterOperator.IsEmpty:
                return value is null || string.IsNullOrEmpty(value.ToString());
            case BitDataGridFilterOperator.IsNotEmpty:
                return value is not null && !string.IsNullOrEmpty(value.ToString());
            case BitDataGridFilterOperator.In:
            case BitDataGridFilterOperator.NotIn:
            {
                // A set operand is a list of equality criteria OR-ed together; each member goes through
                // the same Equals path as a single value, so it is coerced and day-compared identically.
                if (criterion.Members is not { Count: > 0 } members) return true;
                var any = false;
                foreach (var member in members)
                {
                    if (Matches(value, member))
                    {
                        any = true;
                        break;
                    }
                }
                return filter.Operator is BitDataGridFilterOperator.In ? any : !any;
            }
            case BitDataGridFilterOperator.Between:
            case BitDataGridFilterOperator.NotBetween:
            {
                // Two open bounds carry no criterion; otherwise a null value matches neither operator. A bound that cannot
                // be the column's type left the filter out before any row was read (IsInvalidRange); one that cannot be
                // this row's, which only a property typed as an object can meet, matches neither operator.
                if (criterion.Lower is null && criterion.Upper is null) return true;
                if (value is null) return false;
                if (TryCompareBound(value, criterion.Lower, out var low) is false || TryCompareBound(value, criterion.Upper, out var high) is false) return false;
                var inRange = (criterion.Lower is null || low >= 0) && (criterion.Upper is null || high <= 0);
                return filter.Operator is BitDataGridFilterOperator.Between ? inRange : !inRange;
            }
        }

        // An empty or whitespace-only string filter value carries no criteria, so treat it like an
        // omitted filter and match every row. A *null* filter value, however, is a meaningful operand:
        // it must flow into the numeric/comparable branch below so Equals/NotEquals can distinguish null
        // rows from non-null rows (and string operators handle null via their own null guard).
        if (filter.Value is string blank && string.IsNullOrWhiteSpace(blank))
            return true;

        // Numeric / comparable operators
        if (filter.Operator is BitDataGridFilterOperator.GreaterThan or BitDataGridFilterOperator.GreaterThanOrEqual
            or BitDataGridFilterOperator.LessThan or BitDataGridFilterOperator.LessThanOrEqual
            or BitDataGridFilterOperator.Equals or BitDataGridFilterOperator.NotEquals)
        {
            // Handle nulls explicitly rather than letting the comparer order nulls-first, which would
            // otherwise make a null row value spuriously match LessThan/LessThanOrEqual filters.
            if (value is null)
            {
                return filter.Operator switch
                {
                    BitDataGridFilterOperator.Equals => filter.Value is null,
                    BitDataGridFilterOperator.NotEquals => filter.Value is not null,
                    _ => false
                };
            }

            if (filter.Value is null)
            {
                // Row value is non-null here, so equality against a null filter value is deterministic;
                // ordering operators have no meaningful null operand, so they don't match.
                return filter.Operator switch
                {
                    BitDataGridFilterOperator.Equals => false,
                    BitDataGridFilterOperator.NotEquals => true,
                    _ => false
                };
            }

            // Coerce the filter operand to the row value's runtime type once, up front. If it can't be
            // coerced (e.g. a malformed number/date/Guid typed into the filter box), there is no
            // meaningful comparison: fail closed rather than letting the comparer order mixed types by a
            // type-name discriminator, which would otherwise make every row spuriously match an ordering
            // operator (e.g. "Price < abc"). Only NotEquals stays true, since the values aren't provably
            // equal.
            if (!criterion.TryCoerceTo(value, out var operand))
            {
                return filter.Operator is BitDataGridFilterOperator.NotEquals;
            }

            // The date filter editor emits a calendar day at midnight (no time component). Comparing it
            // with strict equality against a DateTime/DateTimeOffset row value that carries a time-of-day
            // would never match, so equality filters on those types are evaluated on the calendar day
            // only (day-range semantics). DateOnly has no time component and keeps its existing behavior.
            if (filter.Operator is BitDataGridFilterOperator.Equals or BitDataGridFilterOperator.NotEquals
                && TryDateOnlyEquals(value, operand, out var sameDay))
            {
                return filter.Operator is BitDataGridFilterOperator.Equals ? sameDay : !sameDay;
            }

            var cmp = BitDataGridValueComparer.Instance.Compare(value, operand);
            return filter.Operator switch
            {
                BitDataGridFilterOperator.GreaterThan => cmp > 0,
                BitDataGridFilterOperator.GreaterThanOrEqual => cmp >= 0,
                BitDataGridFilterOperator.LessThan => cmp < 0,
                BitDataGridFilterOperator.LessThanOrEqual => cmp <= 0,
                BitDataGridFilterOperator.Equals => cmp == 0,
                BitDataGridFilterOperator.NotEquals => cmp != 0,
                _ => true
            };
        }

        if (filter.Value is null)
            return true;

        // String operators: the user types what the cell shows, so a column whose ValueText writes its values matches
        // that text rather than the stored one.
        var text = valueText is not null ? valueText(value) : value?.ToString() ?? string.Empty;
        var term = filter.Value.ToString() ?? string.Empty;
        return filter.Operator switch
        {
            BitDataGridFilterOperator.Contains => text.Contains(term, StringComparison.OrdinalIgnoreCase),
            BitDataGridFilterOperator.DoesNotContain => !text.Contains(term, StringComparison.OrdinalIgnoreCase),
            BitDataGridFilterOperator.StartsWith => text.StartsWith(term, StringComparison.OrdinalIgnoreCase),
            BitDataGridFilterOperator.EndsWith => text.EndsWith(term, StringComparison.OrdinalIgnoreCase),
            _ => true
        };
    }

    /// <summary>
    /// Reads the members of a set operand (<see cref="BitDataGridFilterOperator.In"/> /
    /// <see cref="BitDataGridFilterOperator.NotIn"/>): any enumerable other than a string. Blank string
    /// members are dropped - like a blank single value, they carry no criterion.
    /// </summary>
    internal static bool TryGetSetMembers(object? value, out List<object?> members)
    {
        members = [];
        if (value is null or string || value is not System.Collections.IEnumerable items) return false;
        foreach (var item in items)
        {
            if (item is string s && string.IsNullOrWhiteSpace(s)) continue;
            members.Add(item);
        }
        return true;
    }

    // Compares a row value with one bound of a range: a date bound at midnight by calendar day, so the upper bound of
    // [1 Jan, 31 Jan] takes in all of 31 January. False when the bound cannot be the row's type. An open (null) bound
    // compares as equal, which every caller reads as passing.
    private static bool TryCompareBound(object value, BitDataGridFilterOperand? bound, out int comparison)
    {
        comparison = 0;
        if (bound is null) return true;
        if (bound.TryCoerceTo(value, out var operand) is false || operand is null) return false;

        comparison = value switch
        {
            DateTime dt when operand is DateTime b && b.TimeOfDay == TimeSpan.Zero => dt.Date.CompareTo(b.Date),
            DateTimeOffset dto when operand is DateTimeOffset b && b.TimeOfDay == TimeSpan.Zero => dto.Date.CompareTo(b.Date),
            _ => BitDataGridValueComparer.Instance.Compare(value, operand),
        };
        return true;
    }

    // Returns true (via <paramref name="equal"/>) when a DateTime/DateTimeOffset row value falls on the
    // same calendar day as a date-only filter value (one whose time component is midnight). Used so an
    // equality filter coming from the date editor matches the whole day instead of an exact timestamp.
    // Returns false when the operands aren't a date/time pair carrying a midnight filter value, leaving
    // the caller to fall back to the normal exact comparison.
    private static bool TryDateOnlyEquals(object? value, object? filterValue, out bool equal)
    {
        equal = false;
        if (value is DateTime vdt && filterValue is DateTime fdt && fdt.TimeOfDay == TimeSpan.Zero)
        {
            equal = vdt.Date == fdt.Date;
            return true;
        }
        if (value is DateTimeOffset vdto && filterValue is DateTimeOffset fdto && fdto.TimeOfDay == TimeSpan.Zero)
        {
            equal = vdto.Date == fdto.Date;
            return true;
        }
        return false;
    }

    // Coerces a filter operand to the row value's runtime type before comparison. This mirrors the
    // type-specific parsing in BitDataGridPropertyAccessor.TryConvertValue (Guid/DateOnly/TimeOnly/
    // DateTimeOffset and enums are not handled by Convert.ChangeType), so a filter value entered as a
    // string is converted to the property's real type the same way edits are - keeping filtering,
    // sorting and editing consistent. Parsing uses the invariant culture to match the ISO/invariant
    // strings the editors emit. Returns false when the operand can't be turned into the target type, so
    // callers fail the comparison closed instead of comparing mixed types (which the value comparer
    // would otherwise order by a meaningless type-name discriminator).
    internal static bool TryCoerceToValueType(object? sample, object filterValue, out object? coerced)
    {
        coerced = filterValue;
        if (sample is null) return true;
        var target = Nullable.GetUnderlyingType(sample.GetType()) ?? sample.GetType();
        if (target.IsInstanceOfType(filterValue)) return true;
        try
        {
            if (target.IsEnum)
                coerced = filterValue is string es ? Enum.Parse(target, es, true) : Enum.ToObject(target, filterValue);
            else if (target == typeof(Guid))
                coerced = filterValue is Guid g ? g : Guid.Parse(filterValue.ToString()!);
            else if (target == typeof(DateOnly))
                coerced = filterValue is DateOnly d ? d : DateOnly.Parse(filterValue.ToString()!, CultureInfo.InvariantCulture);
            else if (target == typeof(TimeOnly))
                coerced = filterValue is TimeOnly t ? t : TimeOnly.Parse(filterValue.ToString()!, CultureInfo.InvariantCulture);
            else if (target == typeof(DateTimeOffset))
                // DateTimeOffset is not IConvertible, so Convert.ChangeType would throw for it; parse it
                // explicitly like the property accessor does.
                coerced = filterValue is DateTimeOffset dto ? dto : DateTimeOffset.Parse(filterValue.ToString()!, CultureInfo.InvariantCulture);
            else
                coerced = Convert.ChangeType(filterValue, target, CultureInfo.InvariantCulture);
            return true;
        }
        catch
        {
            coerced = null;
            return false;
        }
    }
}
