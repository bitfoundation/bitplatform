using System.Globalization;
using System.Runtime.CompilerServices;

namespace Bit.BlazorUI;

// The grid's filter tree (AdvancedFilter): taking it from the parent, applying it in the modes the grid works the view
// out itself in, handing it to the remote ones, and the filter builder of the toolbar.
public partial class BitDataGrid<TItem>
{
    // The filter applied, which the parent may still hold: it is read, never changed.
    private BitDataGridFilterGroup? _advancedFilter;

    // The AdvancedFilter parameter last seen and what it held, so a change of the parent's is told from the same filter
    // written inline again, and a parent that does not bind it never takes back what was applied from the builder.
    private BitDataGridFilterGroup? _lastAdvancedFilterParameter;
    private string? _lastAdvancedFilterKey;

    // What the filter held as the view was last worked out (or read) with it: the app may change the one the grid holds in
    // place, which says nothing of it.
    private string? _appliedAdvancedFilterKey;

    private IEnumerable<BitDataGridFilterField>? _lastFilterFieldsParameter;
    private List<BitDataGridFilterField> _filterFields = [];

    // The filter as the last refresh prepared it, and its test of one row: null for none, and in the remote modes, whose
    // data source applies it.
    private BitDataGridFilterTree<TItem>? _advancedTree;
    private Func<TItem, bool>? _advancedMatch;

    // The filter builder declared beside the columns.
    private IBitDataGridFilterBuilder? _filterBuilder;

    /// <summary>The filter tree applied (a copy), or <c>null</c> when there is none.</summary>
    public BitDataGridFilterGroup? ActiveAdvancedFilter => AdvancedFilterForRequest();

    /// <summary>
    /// Applies a filter tree in place of the one there is, going to the first page; <c>null</c>, or a filter with no
    /// condition in it, removes it. Raises <see cref="AdvancedFilterChanged"/>.
    /// </summary>
    public async Task ApplyAdvancedFilterAsync(BitDataGridFilterGroup? filter)
    {
        var key = FilterKey(filter);
        if (key is null) filter = null;

        // The very filter applied may have been changed in place, so it is always applied again.
        if (IsAdvancedFilterApplied(key) && (filter is null || ReferenceEquals(filter, _advancedFilter) is false)) return;

        _advancedFilter = filter;
        _appliedAdvancedFilterKey = key;
        _currentPage = 1;
        await NotifyAdvancedFilterChangeAsync();
        await RefreshAndAnnounceResultsAsync(filter is null ? Strings.AnnouncementAdvancedFilterCleared : Strings.AnnouncementAdvancedFiltered);
    }

    /// <summary>Removes the filter tree, leaving the column filters and the quick search as they are.
    /// <see cref="ClearFiltersAsync"/> removes the column filters too.</summary>
    public Task ClearAdvancedFilterAsync() => ApplyAdvancedFilterAsync(null);

    /// <summary>Whether there is a filter with a condition in it, whether or not the condition can be applied.</summary>
    private bool HasAdvancedFilter => BitDataGridFilter.Conditions(_advancedFilter).Count > 0;

    /// <summary>Whether the toolbar has the Filter builder button: a lazy tree, which is not filtered, has none.</summary>
    internal bool FilterBuilderActive => _filterBuilder is not null && (!IsTreeMode || TreeFilteringSupported);

    // Reads the two parameters, and tells whether the view has to be worked out (or read) again for them.
    private bool TakeAdvancedFilterParameters()
    {
        var fieldsChanged = false;
        if (ReferenceEquals(FilterFields, _lastFilterFieldsParameter) is false)
        {
            _lastFilterFieldsParameter = FilterFields;
            var fields = FilterFields?.Where(f => f?.Id is { Length: > 0 }).ToList() ?? [];
            fieldsChanged = fields.Count != _filterFields.Count || fields.Zip(_filterFields).Any(p => ReadsTheSame(p.First, p.Second) is false);
            _filterFields = fields;
        }

        if (ReferenceEquals(AdvancedFilter, _lastAdvancedFilterParameter) is false)
        {
            var isParameters = ReferenceEquals(_advancedFilter, _lastAdvancedFilterParameter);
            _lastAdvancedFilterParameter = AdvancedFilter;

            var key = FilterKey(AdvancedFilter);
            if (key != _lastAdvancedFilterKey || isParameters)
            {
                _lastAdvancedFilterKey = key;
                var changed = IsAdvancedFilterApplied(key) is false;
                _advancedFilter = AdvancedFilter;
                if (changed)
                {
                    _currentPage = 1;
                    return true;
                }
            }
        }

        // A remote data source has a field list of its own.
        return fieldsChanged && IsServerMode is false && IsInfiniteMode is false && HasAdvancedFilter;

        // What a field is shown by changes no row, so only what it reads is compared.
        static bool ReadsTheSame(BitDataGridFilterField a, BitDataGridFilterField b)
            => a.Id == b.Id && a.Path == b.Path
            && (ReferenceEquals(a.Operators, b.Operators) || (a.Operators is not null && b.Operators is not null && a.Operators.SequenceEqual(b.Operators)));
    }

    // What a filter holds, to compare two by: null for one with no condition, however many empty groups it has.
    private static string? FilterKey(BitDataGridFilterGroup? filter)
        => BitDataGridFilter.Conditions(filter).Count == 0 ? null : BitDataGridFilterJson.Write(filter);

    // Whether the view is of a filter that holds this, and the grid still holds it: one changed in place is neither.
    private bool IsAdvancedFilterApplied(string? key) => key == _appliedAdvancedFilterKey && key == FilterKey(_advancedFilter);

    /// <summary>What a condition may name: the columns with a field that are not kept from filtering, each replaced by the
    /// one of <see cref="FilterFields"/> with its id, then the rest of those.</summary>
    internal List<BitDataGridFilterField> BuildFilterFields()
    {
        var fields = _columns.Where(c => c.HasField && c.Filterable is not false).Select(c => c.ToFilterField(Strings)).ToList();
        var given = new HashSet<string>(StringComparer.Ordinal);
        foreach (var field in _filterFields)
        {
            if (given.Add(field.Id) is false) continue;

            var index = fields.FindIndex(f => f.Id == field.Id);
            if (index < 0) fields.Add(field);
            else fields[index] = field;
        }

        return fields;
    }

    private void PrepareAdvancedFilter()
    {
        _advancedTree = _advancedFilter is null || (IsTreeMode && TreeFilteringSupported is false)
            ? null
            : BitDataGridFilterTree<TItem>.Prepare(_advancedFilter, BuildFilterFields());
        _advancedMatch = _advancedTree?.Compile();
    }

    private IQueryable<TItem> ApplyAdvancedFilter(IQueryable<TItem> source)
    {
        if (!RuntimeFeature.IsDynamicCodeSupported) return source;

        return BitDataGridFilterExpressions.Build(_advancedTree, inMemory: source.Provider is EnumerableQuery) is { } predicate ? source.Where(predicate) : source;
    }

    // A copy, so nothing done to a request or a snapshot reaches the filter applied.
    private BitDataGridFilterGroup? AdvancedFilterForRequest() => HasAdvancedFilter ? BitDataGridFilter.Clone(_advancedFilter) : null;

    private Task NotifyAdvancedFilterChangeAsync()
    {
        MarkStateChanged();
        return AdvancedFilterChanged.HasDelegate ? AdvancedFilterChanged.InvokeAsync(_advancedFilter) : Task.CompletedTask;
    }

    // --------------------------------------------------------- Filter builder
    private (BitDataGridFilterGroup? Filter, int DataVersion, int ColumnsVersion, int Count) _remoteConditionCount = (null, -1, -1, 0);

    /// <summary>How many conditions are applied. A remote data source applies what it lists itself, so there a condition
    /// counts when it is complete, whether or not the grid knows its field.</summary>
    private int AppliedConditionCount
    {
        get
        {
            if (_advancedFilter is null) return 0;
            if (IsServerMode is false && IsInfiniteMode is false) return _advancedTree?.ConditionCount ?? 0;

            var cached = _remoteConditionCount;
            if (ReferenceEquals(cached.Filter, _advancedFilter) && cached.DataVersion == _rowsDataVersion && cached.ColumnsVersion == _aggregateColumnsVersion) return cached.Count;

            var fields = BitDataGridFilterField.ById(BuildFilterFields());
            var count = BitDataGridFilter.Conditions(_advancedFilter).Count(c => BitDataGridFilter.CheckCondition(c, fields) switch
            {
                null => true,
                // Of a field the grid does not know, only the operator and the shape of the value can be checked.
                BitDataGridFilterIssueKind.UnknownField => BitDataGridFilterCondition.TryRead(c, propertyType: null, canBeNull: true, out _) is null,
                _ => false,
            });
            _remoteConditionCount = (_advancedFilter, _rowsDataVersion, _aggregateColumnsVersion, count);
            return count;
        }
    }

    // The panel gives the focus back to what had it as it opened, and Safari does not focus a button that is clicked. The
    // focus is asked for before the panel renders, and so moves before the panel looks for it, with no wait in between.
    private async Task OpenFilterBuilderAsync()
    {
        if (_filterBuilder is null) return;

        var focus = _filterBuilderButton!.Element.FocusSafelyAsync();
        _filterBuilder.Open();
        await focus;
    }

    // The toolbar shows its button from the next render, as the columns that register show their headers. A second one has
    // nowhere to be opened from.
    internal void AddFilterBuilder(IBitDataGridFilterBuilder builder)
    {
        if (_filterBuilder is not null)
        {
            BitDiagnostics.ReportMisuse(_serviceProvider, GetType(), "The grid has more than one BitDataGridFilterBuilder; it uses the first one alone.");
            return;
        }

        _filterBuilder = builder;
        InvokeAsync(StateHasChanged);
    }

    internal void RemoveFilterBuilder(IBitDataGridFilterBuilder builder)
    {
        if (ReferenceEquals(_filterBuilder, builder) is false) return;

        _filterBuilder = null;
        if (IsDisposing is false) InvokeAsync(StateHasChanged);
    }
}
