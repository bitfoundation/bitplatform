using System.Diagnostics.CodeAnalysis;

namespace Bit.BlazorUI;

public partial class _BitChoiceGroupItem<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TItem, TValue> : ComponentBase where TItem : class, new ()
{
    // What the item was last drawn from (see ShouldRender).
    private Drawn _drawn;
    private ElementReference _inputElement;

    [Parameter] public BitChoiceGroup<TItem, TValue> ChoiceGroup { get; set; } = default!;

    // The position of the item among its siblings; feeds the generated input id (see GetInputId).
    [Parameter] public int Index { get; set; }

    [Parameter] public TItem Item { get; set; } = default!;

    // The group and the item are references, so every render of the group hands each item a parameter pass, which would
    // render all of them for a selection that moved between two. The item is read rather than only compared by reference,
    // so one edited in place shows with the group's next render, as it always has.
    protected override bool ShouldRender() => NoteDrawn();

    // The first render takes place without ShouldRender being asked, so what it draws is noted here.
    protected override void OnInitialized()
    {
        NoteDrawn();

        base.OnInitialized();
    }

    // Notes what the item is drawn from now, and tells whether that is anything but what it was drawn from last.
    private bool NoteDrawn()
    {
        // Without either nothing is drawn, which is noted too: the same item handed back after it draws again.
        if (ChoiceGroup is null || Item is null)
        {
            _drawn = default;

            return true;
        }

        // A template may read anything of the page. What was drawn before it is forgotten, so the item draws again once the
        // template is taken away.
        if (ChoiceGroup.HasItemTemplates || ChoiceGroup.GetTemplate(Item) is not null)
        {
            _drawn = default;

            return true;
        }

        var drawn = new Drawn(ChoiceGroup.ItemsRenderVersion, Item, Index, ChoiceGroup.GetIsCheckedItem(Item), ChoiceGroup.GetIsItemDisabled(Item),
                              ChoiceGroup.IsInputTarget(Item), ChoiceGroup.GetId(Item), ChoiceGroup.GetValue(Item), ChoiceGroup.GetText(Item),
                              ChoiceGroup.GetTitle(Item), ChoiceGroup.GetDescription(Item), ChoiceGroup.GetPrefix(Item), ChoiceGroup.GetSuffix(Item),
                              ChoiceGroup.GetAriaLabel(Item), ChoiceGroup.GetIcon(Item), ChoiceGroup.GetImageSrc(Item),
                              ChoiceGroup.GetSelectedImageSrc(Item), ChoiceGroup.GetImageAlt(Item), ChoiceGroup.GetImageSize(Item),
                              ChoiceGroup.GetClass(Item), ChoiceGroup.GetStyle(Item));

        if (drawn == _drawn) return false;

        _drawn = drawn;

        return true;
    }

    // Everything of an item (and of its place in the group) that it draws.
    private readonly record struct Drawn(int Version, TItem Item, int Index, bool IsChecked, bool IsDisabled, bool IsInputTarget, string? Id,
                                         TValue? Value, string? Text, string? Title, string? Description, string? Prefix, string? Suffix,
                                         string? AriaLabel, BitIconInfo? Icon, string? ImageSrc, string? SelectedImageSrc, string? ImageAlt,
                                         BitImageSize? ImageSize, string? Class, string? Style);

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        if (ChoiceGroup is null || Item is null) return;

        await ChoiceGroup.SetInputElement(Item, _inputElement);
    }

    private Task HandleOnClick() => ChoiceGroup.HandleClick(Item);

    private void HandleOnChange() => ChoiceGroup.HandleChange(Item);

    private Task HandleOnFocus() => ChoiceGroup.HandleFocus(Item);

    private Task HandleOnBlur() => ChoiceGroup.HandleBlur(Item);
}
