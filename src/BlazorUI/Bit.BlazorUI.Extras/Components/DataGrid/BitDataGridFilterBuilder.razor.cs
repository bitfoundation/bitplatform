using System.Diagnostics.CodeAnalysis;

namespace Bit.BlazorUI;

/// <summary>
/// Adds a filter builder to a <see cref="BitDataGrid{TItem}"/>. Placed inside the grid, beside its columns, it puts a button
/// in the toolbar that opens a panel with a <see cref="BitFilterBuilder"/> of the columns, where a person puts the grid's
/// <c>AdvancedFilter</c> together out of conditions and groups of them. The grid takes the filter once <i>Apply</i> is
/// pressed, not while it is being built, and the button shows how many conditions are applied.
/// </summary>
/// <remarks>
/// <para>What can be filtered by is every column with a <c>Property</c> / <c>Field</c>, hidden or not, unless its
/// <c>Filterable</c> is <c>false</c>, and the grid's <c>FilterFields</c>. The words, the icon of the button and the classes
/// and styles of the panel are the grid's (<c>Strings</c>, <c>FilterBuilderIconName</c>, <c>Classes</c>, <c>Styles</c>).</para>
/// <para>It is an element of its own rather than a switch of the grid because of what it draws: the panel, the pickers and
/// the fields of the builder are published only with an app that uses it. A lazy tree, which a filter cannot see the
/// whole of, shows no button.</para>
/// </remarks>
/// <typeparam name="TItem">The row item type, taken from the grid.</typeparam>
public partial class BitDataGridFilterBuilder<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TItem> : ComponentBase, IBitDataGridFilterBuilder, IDisposable
{
    private bool _open;
    private bool _opened;
    private BitFilterBuilder? _builder;
    private BitDataGridFilterGroup? _draft;
    // What the builder offers, worked out as it opens and as the grid is given parameters while it is open.
    private List<BitDataGridFilterField>? _fields;

    [CascadingParameter] internal BitDataGrid<TItem>? Grid { get; set; }

    [Inject] private IServiceProvider _serviceProvider { get; set; } = default!;

    /// <summary>How deep groups can nest, the outermost one being the first: 3 by default, and 1 for a list of conditions
    /// with no groups in it.</summary>
    [Parameter] public int MaxDepth { get; set; } = 3;

    /// <summary>Ready-made filters, listed in a menu of the builder: picking one replaces the filter being built.</summary>
    [Parameter] public IEnumerable<BitFilterBuilderPreset>? Presets { get; set; }

    /// <summary>Whether every group can be negated: its picker offers <i>None</i> and <i>Not all</i> besides <i>All</i> and
    /// <i>Any</i>.</summary>
    [Parameter] public bool ShowNegate { get; set; }

    /// <summary>Whether the filter being built is written out as a sentence under the builder.</summary>
    [Parameter] public bool ShowSummary { get; set; }

    /// <summary>The app's own value editors by key, for the fields whose <see cref="BitDataGridFilterField.Editor"/> names
    /// one (see <see cref="BitFilterBuilder.ValueEditors"/>).</summary>
    [Parameter] public IReadOnlyDictionary<string, RenderFragment<BitFilterBuilderValueContext>>? ValueEditors { get; set; }

    protected override void OnInitialized()
    {
        // Declared to the grid it sits in, as a column is; outside of one it draws nothing, and says so once.
        if (Grid is null)
        {
            BitDiagnostics.ReportMisuse(_serviceProvider, GetType(),
                $"{nameof(BitDataGridFilterBuilder<TItem>)} must be used inside a {nameof(BitDataGrid<TItem>)}; outside of one it does nothing.");
            return;
        }

        Grid.AddFilterBuilder(this);
    }

    public void Dispose()
    {
        Grid?.RemoveFilterBuilder(this);
        GC.SuppressFinalize(this);
    }

    void IBitDataGridFilterBuilder.Open()
    {
        _open = _opened = true;
        _fields = null;
        _draft = Grid?.ActiveAdvancedFilter;
        StateHasChanged();
    }

    void IBitDataGridFilterBuilder.GridChanged()
    {
        if (_open is false) return;

        _fields = null;
        StateHasChanged();
    }

    // Cancel, the close button and Escape: what was built is dropped.
    private void Close() => _open = false;

    private void OnOpenChanged(bool open) => _open = open;

    private void OnDraftChanged(BitDataGridFilterGroup? filter) => _draft = filter;

    private Task ClearAsync() => _builder?.ClearAsync() ?? Task.CompletedTask;

    private async Task ApplyAsync()
    {
        // What is wrong is shown and the focus is on it, so the panel stays.
        if (Grid is null || _builder is null || await _builder.ValidateAsync() is false) return;

        // Closed first: the grid says the result in a place a screen reader does not read while the dialog is open.
        _open = false;
        StateHasChanged();

        // A copy: the draft is what the panel shows while it closes, and what the grid holds is the grid's.
        await Grid.ApplyAdvancedFilterAsync(BitDataGridFilter.Clone(_draft));
    }
}

/// <summary>What a grid knows of its <see cref="BitDataGridFilterBuilder{TItem}"/>. An interface, so the grid itself refers to
/// nothing the builder draws with and a trimmed app without one is published without any of it.</summary>
internal interface IBitDataGridFilterBuilder
{
    /// <summary>Opens the panel over the filter the grid applies.</summary>
    void Open();

    /// <summary>Has an open panel follow the grid's parameters.</summary>
    void GridChanged();
}
