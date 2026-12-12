using System.Text.Json.Serialization.Metadata;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Bit.Bsync;

/// <summary>
/// Shows the results of a query and keeps them current (D5, D6): <c>&lt;BsyncLiveQueryView TDocument="Note" Query="…"&gt;</c>
/// with a <see cref="ChildContent"/> template for the results. Works in every render mode, because it reads through the
/// injected <see cref="IBsyncCollection{TDocument}"/>. With <see cref="PersistKey"/> and <see cref="PersistAs"/>, results
/// rendered during prerendering are handed to the interactive render, which shows them at once instead of fetching
/// twice or flashing an empty list while the local replica fills.
/// </summary>
/// <typeparam name="TDocument">The synchronized entity type.</typeparam>
public sealed class BsyncLiveQueryView<TDocument> : ComponentBase, IAsyncDisposable
    where TDocument : class, IBsyncEntity
{
    private BsyncLiveQuery<TDocument>? _live;
    private IReadOnlyList<TDocument>? _results;
    private bool _handedOver;
    private PersistingComponentStateSubscription? _persisting;

    [Inject]
    private IBsyncCollection<TDocument> Collection { get; set; } = default!;

    [Inject]
    private PersistentComponentState State { get; set; } = default!;

    /// <summary>The query (filter, order or index range, paging). Default: the first 100 documents by id.</summary>
    [Parameter]
    public BsyncQuery<TDocument>? Query { get; set; }

    /// <summary>Renders the results.</summary>
    [Parameter]
    [EditorRequired]
    public RenderFragment<IReadOnlyList<TDocument>> ChildContent { get; set; } = default!;

    /// <summary>Rendered until the first results arrive.</summary>
    [Parameter]
    public RenderFragment? Loading { get; set; }

    /// <summary>Rendered when the query fails; the last results stay available to <see cref="ChildContent"/> otherwise.</summary>
    [Parameter]
    public RenderFragment<Exception>? Error { get; set; }

    /// <summary>A key, unique on the page, under which prerendered results are handed to the interactive render.</summary>
    [Parameter]
    public string? PersistKey { get; set; }

    /// <summary>The JSON metadata for the handed-over results (from the app's source-generated context).</summary>
    [Parameter]
    public JsonTypeInfo<List<TDocument>>? PersistAs { get; set; }

    /// <summary>The query's latest failure, if any.</summary>
    public Exception? Failure { get; private set; }

    /// <inheritdoc />
    protected override async Task OnInitializedAsync()
    {
        if (PersistKey is { } key && PersistAs is { } type)
        {
            // The results go through the app's source-generated metadata as a JSON string: trim and AOT safe.
            if (TakeText(State, key) is { } text && System.Text.Json.JsonSerializer.Deserialize(text, type) is { } restored)
            {
                _results = restored;
                _handedOver = true;
            }

            _persisting = State.RegisterOnPersisting(() =>
            {
                if (_results is { } results)
                {
                    PersistText(State, key, System.Text.Json.JsonSerializer.Serialize(results.ToList(), type));
                }

                return Task.CompletedTask;
            });
        }

        _live = new BsyncLiveQuery<TDocument>(Collection, Query);
        _live.Changed += OnChanged;
        try
        {
            await _live.StartAsync().ConfigureAwait(false);
            Accept(_live.Results);
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            Failure = error;
        }
    }

    [System.Diagnostics.CodeAnalysis.UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "A string needs no reflection metadata.")]
    [System.Diagnostics.CodeAnalysis.UnconditionalSuppressMessage("AOT", "IL3050", Justification = "A string needs no generated code.")]
    private static string? TakeText(PersistentComponentState state, string key) =>
        state.TryTakeFromJson<string>(key, out var text) ? text : null;

    [System.Diagnostics.CodeAnalysis.UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "A string needs no reflection metadata.")]
    [System.Diagnostics.CodeAnalysis.UnconditionalSuppressMessage("AOT", "IL3050", Justification = "A string needs no generated code.")]
    private static void PersistText(PersistentComponentState state, string key, string text) => state.PersistAsJson(key, text);

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        if (Failure is { } failure && Error is { } error)
        {
            builder.AddContent(0, error(failure));
        }
        else if (_results is { } results)
        {
            builder.AddContent(1, ChildContent(results));
        }
        else
        {
            builder.AddContent(2, Loading);
        }
    }

    // Handed-over results stay until the local replica has some of its own, so Auto mode never flashes empty.
    private void Accept(IReadOnlyList<TDocument> results)
    {
        if (_handedOver && results.Count == 0)
        {
            return;
        }

        _handedOver = false;
        _results = results;
    }

    private void OnChanged()
    {
        if (_live is { } live)
        {
            Failure = live.Error;
            Accept(live.Results);
        }

        _ = InvokeAsync(StateHasChanged);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        _persisting?.Dispose();
        if (_live is { } live)
        {
            live.Changed -= OnChanged;
            await live.DisposeAsync().ConfigureAwait(false);
        }
    }
}
