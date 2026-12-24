using System.Diagnostics.CodeAnalysis;

namespace Bit.BlazorUI;

public partial class _BitDropdownItem<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TItem, TValue> : ComponentBase where TItem : class, new()
{
    // What the item was last rendered with (see ShouldRender).
    private int _renderedVersion = -1;
    private TItem? _renderedItem;
    private string? _renderedItemCheckIconCss;



    [Parameter] public BitDropdown<TItem, TValue> Dropdown { get; set; } = default!;

    [Parameter] public TItem Item { get; set; } = default!;

    [Parameter] public string? ItemCheckIconCss { get; set; }



    // The dropdown and the item are references, so every render of the dropdown hands each item a parameter pass,
    // which would render all of them. An item of the Items API renders only when the version of what the items draw
    // has moved (BitDropdown.UpdateItemsRenderVersion) or it is handed another item or check icon. An option of the
    // Options API is an item that renders itself through this one, on its own parameter changes, which the dropdown's
    // version only follows a render later, so it renders as it always did.
    protected override bool ShouldRender()
    {
        if (Item is BitDropdownOption<TValue>) return true;

        // Without its dropdown the item draws nothing, whatever version it was drawn with last.
        var version = Dropdown?.ItemsRenderVersion ?? -1;

        if (version == _renderedVersion &&
            ReferenceEquals(Item, _renderedItem) &&
            string.Equals(ItemCheckIconCss, _renderedItemCheckIconCss, StringComparison.Ordinal)) return false;

        _renderedVersion = version;
        _renderedItem = Item;
        _renderedItemCheckIconCss = ItemCheckIconCss;

        return true;
    }

    // The first render takes place without ShouldRender being asked, so what it rendered with is noted here.
    protected override void OnInitialized()
    {
        _renderedVersion = Dropdown?.ItemsRenderVersion ?? -1;
        _renderedItem = Item;
        _renderedItemCheckIconCss = ItemCheckIconCss;
    }
}
