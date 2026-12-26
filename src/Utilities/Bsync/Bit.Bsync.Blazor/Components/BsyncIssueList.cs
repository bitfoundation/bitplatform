using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Bit.Bsync;

/// <summary>
/// Lists the collection's kept conflicts and rejected changes (D6), conflicts first, and refreshes when they change. The
/// <see cref="ItemTemplate"/> shows each one with its <see cref="BsyncIssueItem{TDocument}"/> actions; a collection that
/// cannot list issues renders <see cref="Unsupported"/>, and one whose replica does not open (its key is locked, say)
/// <see cref="Empty"/> until it does.
/// </summary>
/// <typeparam name="TDocument">The synchronized entity type.</typeparam>
public sealed class BsyncIssueList<TDocument> : ComponentBase, IDisposable
    where TDocument : class, IBsyncEntity
{
    private IDisposable? _subscription;
    private BsyncIssuePage? _page;
    private bool _unsupported;

    [Inject]
    private IBsyncCollection<TDocument> Collection { get; set; } = default!;

    /// <summary>Renders one issue.</summary>
    [Parameter]
    [EditorRequired]
    public RenderFragment<BsyncIssueItem<TDocument>> ItemTemplate { get; set; } = default!;

    /// <summary>Rendered when there is nothing to settle.</summary>
    [Parameter]
    public RenderFragment? Empty { get; set; }

    /// <summary>Rendered when the collection cannot list issues (a server-connected collection has none).</summary>
    [Parameter]
    public RenderFragment? Unsupported { get; set; }

    /// <summary>The most issues shown. Default 100.</summary>
    [Parameter]
    public int Limit { get; set; } = 100;

    /// <summary>All issues, including those beyond <see cref="Limit"/>.</summary>
    public int Total => _page?.Total ?? 0;

    /// <inheritdoc />
    protected override async Task OnInitializedAsync()
    {
        _subscription = Collection.Subscribe(() => _ = InvokeAsync(async () =>
        {
            await LoadAsync().ConfigureAwait(false);
            StateHasChanged();
        }));
        await LoadAsync().ConfigureAwait(false);
    }

    private async Task LoadAsync()
    {
        try
        {
            _page = await Collection.GetIssuesAsync(0, Limit).ConfigureAwait(false);
        }
        catch (NotSupportedException)
        {
            _unsupported = true;
        }
        catch (Exception error) when (error is BsyncReplicaKeyUnavailableException or BsyncLocalStoreUnavailableException)
        {
            // The replica does not open (its key is locked, say), so nothing is known to settle. Read again when that changes.
            _page = null;
        }
    }

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        if (_unsupported)
        {
            builder.AddContent(0, Unsupported);
            return;
        }

        if (_page is not { Items.Count: > 0 } page)
        {
            builder.AddContent(1, Empty);
            return;
        }

        foreach (var issue in page.Items)
        {
            builder.OpenRegion(2);
            builder.AddContent(3, ItemTemplate(new BsyncIssueItem<TDocument>(issue, Collection)));
            builder.CloseRegion();
        }
    }

    /// <inheritdoc />
    public void Dispose() => _subscription?.Dispose();
}
