using System.Diagnostics.CodeAnalysis;

namespace Bit.BlazorUI;

public partial class _BitChoiceGroupItem<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TItem, TValue> : ComponentBase where TItem : class, new ()
{
    // What the item was last drawn from (see ShouldRender).
    private Drawn _drawn;
    private BitSparseValue<DrawnImage> _drawnImage;
    private BitSparseValue<DrawnExtras> _drawnExtras;
    private ElementReference _inputElement;

    [Parameter] public BitChoiceGroup<TItem, TValue> ChoiceGroup { get; set; } = default!;

    // The position of the item among its siblings; feeds the generated input id (see GetInputId).
    [Parameter] public int Index { get; set; }

    [Parameter] public TItem Item { get; set; } = default!;

    // The group and the item are references, so every render of the group hands each item a parameter pass, which would
    // render all of them for a selection that moved between two. The item is read rather than only compared by reference,
    // so one edited in place shows with the group's next render, as it always has.
    protected override bool ShouldRender()
    {
        return IsAlwaysDrawn || CurrentDrawn() != _drawn || _drawnImage.Holds(CurrentImage()) is false || _drawnExtras.Holds(CurrentExtras()) is false;
    }

    // Noted as the markup is drawn rather than when ShouldRender is asked, which is when a render is queued: a pick the page
    // holds back is taken back between the two, and a note of the pick that was never drawn would leave the item as it is
    // once the page accepts it.
    private void NoteRendered()
    {
        // What was drawn before is forgotten, so the item draws again once it is handed back or its template is taken away.
        if (IsAlwaysDrawn)
        {
            _drawn = default;
            _drawnImage = default;
            _drawnExtras = default;

            return;
        }

        _drawn = CurrentDrawn();
        _drawnImage.Change(CurrentImage());
        _drawnExtras.Change(CurrentExtras());
    }

    // Without a group or an item there is nothing to compare, and a template may read anything of the page.
    private bool IsAlwaysDrawn => ChoiceGroup is null || Item is null || ChoiceGroup.HasItemTemplates || ChoiceGroup.GetTemplate(Item) is not null;

    private Drawn CurrentDrawn()
        => new(ChoiceGroup.ItemsRenderVersion, Index, ChoiceGroup.GetIsCheckedItem(Item), ChoiceGroup.GetIsItemDisabled(Item),
               ChoiceGroup.IsInputTarget(Item), ChoiceGroup.GetValue(Item), ChoiceGroup.GetText(Item), ChoiceGroup.GetDescription(Item),
               ChoiceGroup.GetIconCss(Item));

    private DrawnImage CurrentImage()
        => new(ChoiceGroup.GetImageSrc(Item), ChoiceGroup.GetSelectedImageSrc(Item), ChoiceGroup.GetImageAlt(Item), ChoiceGroup.GetImageSize(Item));

    private DrawnExtras CurrentExtras()
        => new(ChoiceGroup.GetId(Item), ChoiceGroup.GetTitle(Item), ChoiceGroup.GetPrefix(Item), ChoiceGroup.GetSuffix(Item),
               ChoiceGroup.GetAriaLabel(Item), ChoiceGroup.GetClass(Item), ChoiceGroup.GetStyle(Item));

    // Everything of an item (and of its place in the group) that it draws, held by every item of the group and so kept
    // small: the parts few items have are apart, and an icon is its classes, which the items of one icon share. The item
    // itself is not a part: another one of the same looks is drawn the same, and an event is answered for the one there is
    // by then.
    private readonly record struct Drawn(int Version, int Index, bool IsChecked, bool IsDisabled, bool IsInputTarget,
                                         TValue? Value, string? Text, string? Description, string? IconCss);

    private readonly record struct DrawnImage(string? Src, string? SelectedSrc, string? Alt, BitImageSize? Size);

    private readonly record struct DrawnExtras(string? Id, string? Title, string? Prefix, string? Suffix, string? AriaLabel, string? Class, string? Style);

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
