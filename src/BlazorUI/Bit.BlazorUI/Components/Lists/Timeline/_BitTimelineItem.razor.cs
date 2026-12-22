using System.Diagnostics.CodeAnalysis;

namespace Bit.BlazorUI;

public partial class _BitTimelineItem<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TItem> where TItem : class
{
    // What the item was last drawn from (see ShouldRender).
    private Drawn _drawn;
    private ElementReference _buttonElement = default!;
    private string? _buttonKeysElementId;



    [Inject] private IJSRuntime _js { get; set; } = default!;



    [Parameter] public TItem Item { get; set; } = default!;

    [Parameter] public BitTimeline<TItem> Timeline { get; set; } = default!;



    // The timeline and the item are references, so every render of the timeline hands each item a parameter pass, which
    // would render all of them. The item is read rather than only compared by reference, so one edited in place shows
    // with the timeline's next render, as it always has.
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
        if (Timeline is null || Item is null)
        {
            _drawn = default;

            return true;
        }

        // A template may read anything of the page. What was drawn before it is forgotten, so the item draws again once the
        // template is taken away.
        if ((Timeline.GetTemplate(Item) ?? Timeline.ItemTemplate) is not null ||
            (Timeline.GetDotTemplate(Item) ?? Timeline.DotTemplate) is not null ||
            Timeline.GetPrimaryContent(Item) is not null || Timeline.GetSecondaryContent(Item) is not null)
        {
            _drawn = default;

            return true;
        }

        var drawn = new Drawn(Timeline.ItemsRenderVersion, Item, Timeline.Disabled || Timeline.GetIsDisabled(Item), Timeline.IsItemInteractive(Item),
                              Timeline.GetHideDot(Item), Timeline.GetReversed(Item), BitIconInfo.From(Timeline.GetIcon(Item), Timeline.GetIconName(Item)),
                              Timeline.GetPrimaryText(Item), Timeline.GetSecondaryText(Item), Timeline.GetAriaLabel(Item), Timeline.GetTitle(Item),
                              Timeline.GetClass(Item), Timeline.GetStyle(Item), Timeline.GetColor(Item), Timeline.GetSize(Item),
                              Timeline.GetVariant(Item), Timeline.GetLineStyle(Item));

        if (drawn == _drawn) return false;

        _drawn = drawn;

        return true;
    }

    // Everything of an item that it draws.
    private readonly record struct Drawn(int Version, TItem Item, bool IsDisabled, bool IsInteractive, bool HideDot, bool Reversed, BitIconInfo? Icon,
                                         string? PrimaryText, string? SecondaryText, string? AriaLabel, string? Title, string? Class, string? Style,
                                         BitColor? Color, BitSize? Size, BitVariant? Variant, BitLineStyle? LineStyle);

    private Task HandleOnClick() => Timeline.HandleOnItemClick(Item);

    // The clickable item is not a real button, so the keys a button is activated by (Enter as it goes down,
    // Space as it comes back up, neither one scrolling the page) are wired up in the browser: there a key
    // pressed on the item itself can be told apart from one typed into a control of a custom template,
    // which a Blazor keydown handler cannot see. The button is a new element each time the item becomes
    // clickable again, so it is registered again whenever the element it holds changes.
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        if (Timeline is null || Item is null || Timeline.IsItemInteractive(Item) is false)
        {
            _buttonKeysElementId = null;
            return;
        }

        if (_buttonElement.Id is { } id && id != _buttonKeysElementId)
        {
            _buttonKeysElementId = id;

            await Timeline.EnsureItemKeysScriptAsync();
            await _js.BitUtilsRegisterButtonKeys(_buttonElement);
        }
    }
}
