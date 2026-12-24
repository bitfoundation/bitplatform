using System.Diagnostics.CodeAnalysis;

namespace Bit.BlazorUI;

public class _BitBasicListVirtualize<TItem> : ComponentBase
{
    private Virtualize<TItem>? _virtualizeRef;



    [Parameter] public RenderFragment<TItem>? ChildContent { get; set; }

    [Parameter] public RenderFragment? EmptyTemplate { get; set; }

    [Parameter] public RenderFragment<TItem>? ItemContent { get; set; }

    [Parameter] public Func<TItem, object>? ItemKey { get; set; }

    [Parameter] public ICollection<TItem>? Items { get; set; }

    [Parameter] public float ItemSize { get; set; } = 50;

    [Parameter] public ItemsProviderDelegate<TItem>? ItemsProvider { get; set; }

    [Parameter] public int OverscanCount { get; set; } = 3;

    [Parameter] public RenderFragment<PlaceholderContext>? Placeholder { get; set; }



    public async Task RefreshDataAsync()
    {
        // The reference is only captured once the component has rendered, so a refresh asked for
        // before that (or after the list stopped rendering the virtualized branch) has nothing to
        // refresh rather than being an error.
        if (_virtualizeRef is null) return;

        await _virtualizeRef.RefreshDataAsync();
    }



    [UnconditionalSuppressMessage("AOT", "IL3050", Justification = BitVirtualizeTrimming.Justification)]
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        // The sequence numbers are literal constants on purpose: they identify a position in the render
        // tree across renders, so a counter that keeps running (and the closures below would keep it
        // running on every invocation of the fragment) would defeat the diffing rather than help it.
        builder.OpenComponent<Virtualize<TItem>>(0);
        builder.AddAttribute(1, nameof(Virtualize<>.Items), Items);
        builder.AddAttribute(2, nameof(Virtualize<>.ItemSize), ItemSize);
        builder.AddAttribute(3, nameof(Virtualize<>.Placeholder), Placeholder);
        builder.AddAttribute(4, nameof(Virtualize<>.ItemsProvider), ItemsProvider);
        builder.AddAttribute(5, nameof(Virtualize<>.OverscanCount), OverscanCount);
        builder.AddAttribute(6, nameof(Virtualize<>.EmptyContent), EmptyTemplate);

        // A key is matched among siblings only, and content added as a fragment is a region of its own: the row of a
        // keyed list is a component opened right here, where Virtualize renders its items one after the other.
        builder.AddAttribute(7, nameof(Virtualize<>.ItemContent),
                                   (RenderFragment<TItem>)(item => b =>
                                   {
                                       var row = (ItemContent ?? ChildContent)?.Invoke(item);

                                       if (ItemKey is null)
                                       {
                                           b.AddContent(0, row);
                                           return;
                                       }

                                       b.OpenComponent<_BitBasicListRow>(1);
                                       b.SetKey(ItemKey(item));
                                       b.AddComponentParameter(2, nameof(_BitBasicListRow.ChildContent), row);
                                       b.CloseComponent();
                                   }));

        builder.AddComponentReferenceCapture(8, v => _virtualizeRef = (Virtualize<TItem>)v);

        builder.CloseComponent();

        base.BuildRenderTree(builder);
    }
}
