using System.Diagnostics.CodeAnalysis;

namespace Bit.BlazorUI;

public partial class _BitButtonGroupItem<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TItem> where TItem : class
{
    private ElementReference _element;


    [Parameter] public BitButtonGroup<TItem> ButtonGroup { get; set; } = default!;

    [Parameter] public TItem Item { get; set; } = default!;


    // The group needs the element references of its items to move the focus while the arrow keys
    // are navigating the roving tabindex, and to give the focus away on AutoFocus and FocusAsync.
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (ButtonGroup is not null && Item is not null)
        {
            await ButtonGroup.RegisterItemElement(Item, _element);
        }

        await base.OnAfterRenderAsync(firstRender);
    }

    private Task HandleOnClick() => ButtonGroup.HandleOnItemClick(Item);

    private void HandleOnFocus() => ButtonGroup.HandleOnItemFocus(Item);
}
