using System.Diagnostics.CodeAnalysis;

namespace Bit.BlazorUI;

public partial class _BitChoiceGroupItem<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TItem, TValue> : ComponentBase where TItem : class, new ()
{
    private ElementReference _inputElement;

    [Parameter] public BitChoiceGroup<TItem, TValue> ChoiceGroup { get; set; } = default!;

    // The position of the item among its siblings; feeds the generated input id (see GetInputId).
    [Parameter] public int Index { get; set; }

    [Parameter] public TItem Item { get; set; } = default!;

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        if (ChoiceGroup is null || Item is null) return;

        await ChoiceGroup.SetInputElement(Item, _inputElement);
    }
}
