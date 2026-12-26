using System.Diagnostics.CodeAnalysis;
using System.Text;

namespace Bit.BlazorUI;

/// <summary>
/// The Timeline component organizes and displays events or data chronologically in a linear fashion, often featuring points or segments representing individual items with associated details or actions.
/// </summary>
public partial class BitTimeline<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TItem> : BitComponentBase where TItem : class
{
    private List<TItem> _items = [];
    // What the items draw of the timeline itself, as of the last parameter pass that changed it, and the version each change
    // takes (see _BitTimelineItem.ShouldRender).
    private BitSparseValue<(BitTimelineItemParts Classes, BitTimelineItemParts Styles)> _itemsRenderInputs;
    private int _itemsRenderVersion = 1; // 0 is the version of an item not drawn yet.
    private IEnumerable<TItem> _oldItems = default!;

    [Inject] private IJSRuntime _js { get; set; } = default!;



    /// <summary>
    /// Gets or sets the cascading parameters for the timeline component.
    /// </summary>
    /// <remarks>
    /// The intended use is to allow shared configuration or settings to be applied to multiple timeline components through the <see cref="BitParams"/> component.
    /// </remarks>
    [CascadingParameter(Name = BitTimelineParams.ParamName)]
    public BitTimelineParams? CascadingParameters { get; set; }



    /// <summary>
    /// Alternates the side of the items, so each item sits on the opposite side of the line of the item before it.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool Alternate { get; set; }

    /// <summary>
    /// The content of the BitTimeline, that are BitTimelineOption components.
    /// </summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>
    /// Custom CSS classes for different parts of the BitTimeline.
    /// </summary>
    [Parameter, ResetClassBuilder] public BitTimelineClassStyles? Classes { get; set; }

    /// <summary>
    /// The general color of the timeline.
    /// </summary>
    /// <remarks>
    /// An explicit value (or the Color of an item) wins over the <c>--bit-Timeline-*</c> dot color variables (dot
    /// background, dot border color, icon color); left unset, the timeline is primary unless those variables say
    /// otherwise.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitColor? Color { get; set; }

    /// <summary>
    /// Where the dot of each item sits along its item, with the contents of the item aligned to it: at its middle
    /// (Center, the default), at its Start (the top in a vertical timeline) or at its End (the bottom in a vertical timeline).
    /// Start pins the dot to the first line of an item whose contents run over several lines.
    /// </summary>
    /// <remarks>
    /// Only Center, Start and End are honoured; every other value renders the default Center.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitPlacement? DotAlignment { get; set; }

    /// <summary>
    /// The default custom template for the dot of the items, used by the items that provide no dot template of their own.
    /// </summary>
    [Parameter] public RenderFragment<TItem>? DotTemplate { get; set; }

    /// <summary>
    /// Renders the timeline horizontally.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool Horizontal { get; set; }

    /// <summary>
    ///  List of Item, each can be with different contents in the timeline.
    /// </summary>
    [Parameter] public IEnumerable<TItem> Items { get; set; } = [];

    /// <summary>
    /// The default custom template that replaces the whole content of the items,
    /// used by the items that provide no template of their own.
    /// </summary>
    [Parameter] public RenderFragment<TItem>? ItemTemplate { get; set; }

    /// <summary>
    /// Where the connecting line runs: through the middle of the timeline (Center, the default), with the primary
    /// contents of the items on one side of it and the secondary contents on the other, or along its Start edge
    /// (the top in a horizontal timeline) or its End edge (the bottom in a horizontal timeline), with the contents
    /// of each item stacked on one side of it, as in an activity feed.
    /// Reversed and Alternate only apply to the centered line.
    /// </summary>
    /// <remarks>
    /// Only Center, Start and End are honoured; every other value renders the default Center.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitPlacement? LinePlacement { get; set; }

    /// <summary>
    /// The way the connecting line of the timeline is painted, which the items can override one by one.
    /// </summary>
    /// <remarks>
    /// Only <see cref="BitLineStyle.Solid"/>, <see cref="BitLineStyle.Dashed"/> and
    /// <see cref="BitLineStyle.Dotted"/> mean anything here; the connector is a hairline, which leaves
    /// <see cref="BitLineStyle.Double"/> no room for the gap between its two strokes, so it is drawn solid.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitLineStyle? LineStyle { get; set; }

    /// <summary>
    /// Names and selectors of the custom input type properties.
    /// </summary>
    [Parameter] public BitTimelineNameSelectors<TItem>? NameSelectors { get; set; }

    /// <summary>
    /// The callback that is called when an item is clicked. A clickable item is rendered as a button, whose contents
    /// are read as its name, so its templates should hold no links or controls of their own.
    /// </summary>
    [Parameter] public EventCallback<TItem> OnItemClick { get; set; }

    /// <summary>
    /// Alias of ChildContent.
    /// </summary>
    [Parameter] public RenderFragment? Options { get; set; }

    /// <summary>
    /// Reverses all of the timeline items direction, so their contents swap sides of the line.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool Reversed { get; set; }

    /// <summary>
    /// Renders the items in the reverse order, so the last item of the list is painted first.
    /// The reading and the focus order keep the order of the list.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool ReverseOrder { get; set; }

    /// <summary>
    /// The size of the timeline, which sets the size of the dots and of the text.
    /// </summary>
    /// <remarks>
    /// An explicit value (or the Size of an item) wins over <c>--bit-Timeline-font-size</c> and
    /// <c>--bit-Timeline-dot-size</c>; left unset, the timeline is medium unless those variables say otherwise.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitSize? Size { get; set; }

    /// <summary>
    /// Custom CSS styles for different parts of the BitTimeline.
    /// </summary>
    [Parameter, ResetStyleBuilder] public BitTimelineClassStyles? Styles { get; set; }

    /// <summary>
    /// Truncates the connecting line of the timeline at the first dot, the last dot, or both of them.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public BitTimelineTruncateLine? TruncateLine { get; set; }

    /// <summary>
    /// The visual variant of the timeline.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public BitVariant? Variant { get; set; }



    internal void RegisterOption(BitTimelineOption option)
    {
        var item = (option as TItem)!;

        _items.Add(item);

        StateHasChanged();
    }

    internal void UnregisterOption(BitTimelineOption option)
    {
        // The options unregister while they are being disposed, which also happens when the timeline
        // itself goes away, so a re-render is only requested while the timeline is still alive.
        if (IsDisposing) return;

        _items.Remove((option as TItem)!);

        StateHasChanged();
    }



    protected override string RootElementClass => "bit-tln";

    protected override void RegisterCssClasses() => ClassBuilder.Register(BuildCssClasses);

    private void BuildCssClasses(BitCssParts parts)
    {
        parts.Add(Classes?.Root);

        // Color and Size publish nothing while they are unset, which is what lets the stylesheet tell a default from a
        // choice: the public --bit-Timeline-* variables restyle the default and never an explicit value.
        parts.Add(BitCssClasses.Color(Color, "bit-tln"));

        parts.Add(Horizontal, "bit-tln-hrz");

        parts.Add(Reversed, "bit-tln-rvs");

        parts.Add(Alternate, "bit-tln-alt");

        // The centered dot is what the stylesheet paints on its own, so only the other two carry a class,
        // and every value the dot does not honour carries none, which falls back to the centered dot.
        parts.Add(DotAlignment switch
        {
            BitPlacement.Start => "bit-tln-das",
            BitPlacement.End => "bit-tln-dae",
            _ => string.Empty
        });

        parts.Add(ReverseOrder, "bit-tln-rvo");

        // Start and End always refer to the first and the last item of the list, and the truncation
        // classes key off the same items in the DOM. A reversed order only flips where those items are
        // painted, which the stylesheet handles on its own (see the bit-tln-rvo truncation rules).
        parts.Add(TruncateLine switch
        {
            BitTimelineTruncateLine.Start => "bit-tln-tls",
            BitTimelineTruncateLine.End => "bit-tln-tle",
            BitTimelineTruncateLine.Both => "bit-tln-tlb",
            _ => string.Empty
        });

        // The centered line is what the stylesheet paints on its own, so only the other two carry a class,
        // and every value the line does not honour carries none, which falls back to the centered line.
        parts.Add(LinePlacement switch
        {
            BitPlacement.Start => "bit-tln-lps",
            BitPlacement.End => "bit-tln-lpe",
            _ => string.Empty
        });

        // A solid line is what the stylesheet paints on its own, so only the broken ones carry a class.
        parts.Add(LineStyle switch
        {
            BitLineStyle.Dashed => "bit-tln-ldd",
            BitLineStyle.Dotted => "bit-tln-ldt",
            _ => string.Empty
        });

        parts.Add(BitCssClasses.Size(Size, "bit-tln"));

        parts.Add(Variant switch
        {
            BitVariant.Fill => "bit-tln-fil",
            BitVariant.Outline => "bit-tln-otl",
            BitVariant.Text => "bit-tln-txt",
            _ => "bit-tln-fil"
        });
    }

    protected override void RegisterCssStyles() => StyleBuilder.Register(BuildCssStyle);

    private void BuildCssStyle(BitCssParts parts)
    {
        parts.Add(Styles?.Root);
    }

    // The script that keeps Space on a clickable item from scrolling the page is called by nothing: with the lazy scripts on
    // (BitBlazorUIScripts), the timeline is what loads it - once an item of it is clickable, which is when the item renders
    // the bit-tln-btn the script acts on (see _BitTimelineItem); a read-only timeline downloads nothing.
    internal ValueTask EnsureItemKeysScriptAsync() => _js.EnsureScriptAsync("Bit.BlazorUI", "Timelines");

    protected override Task OnParametersSetAsync()
    {
        CascadingParameters?.UpdateParameters(this);

        // Note: no Items.Any() guard here, so a transition from a populated collection to an empty one
        // still runs the comparison and clears _items instead of leaving the previous items rendered.
        if (ChildContent is null && Options is null)
        {
            // Materialized once, so a lazily evaluated Items (a LINQ query, an iterator, ...) is walked a
            // single time per parameter set instead of once for the comparison and once for the copy.
            var items = (Items ?? []).ToList();

            if (_oldItems is null || items.SequenceEqual(_oldItems) is false)
            {
                _items = items;
                // Store an independent snapshot so a later in-place mutation of the same Items instance is
                // still detected (a reference copy would compare the collection against itself).
                _oldItems = items.ToList();
            }
        }

        UpdateItemsRenderVersion();

        // Options render their items themselves and Blazor skips re-rendering them when only the
        // timeline's own parameters (Styles, Disabled, ...) change, so push a re-render to each one.
        RefreshOptions();

        return base.OnParametersSetAsync();
    }

    internal int ItemsRenderVersion => _itemsRenderVersion;

    // Takes a new version when something the items draw of the timeline itself has changed: the class and style parts, by
    // value, since they can be changed in place. What an item draws of its own it compares itself
    // (_BitTimelineItem.ShouldRender), its disabled and clickable states, which the timeline has a part in, included.
    private void UpdateItemsRenderVersion()
    {
        if (_itemsRenderInputs.Change((BitTimelineItemParts.From(Classes), BitTimelineItemParts.From(Styles)))) _itemsRenderVersion++;
    }

    private void RefreshOptions()
    {
        // In the Items API there are no registered options, so there is nothing to refresh.
        if ((Options ?? ChildContent) is null) return;

        foreach (var item in _items)
        {
            (item as BitTimelineOption)?.InternalStateHasChanged();
        }
    }

    // Honors the item's own Key when provided (stable identity across reordering) and otherwise falls
    // back to its position, so that duplicate/equal items cannot collide - a number, which is never the Key of another.
    private object GetItemKey(TItem item, int index) => GetKey(item) ?? (object)index;

    private string? GetKey(TItem? item)
    {
        if (item is null) return null;

        if (item is BitTimelineItem timelineItem)
        {
            return timelineItem.Key;
        }

        if (item is BitTimelineOption timelineOption)
        {
            return timelineOption.Key;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.Key.Selector is not null)
        {
            return NameSelectors.Key.Selector!(item);
        }

        return NameSelectors.Key.GetValue(item);
    }



    internal string? GetItemClasses(TItem item, bool isInteractive)
    {
        StringBuilder className = new StringBuilder();

        var color = GetColor(item);
        if (color is not null)
        {
            className.Append(color switch
            {
                BitColor.Primary => " bit-tln-ipr",
                BitColor.Secondary => " bit-tln-ise",
                BitColor.Tertiary => " bit-tln-ite",
                BitColor.Info => " bit-tln-iin",
                BitColor.Success => " bit-tln-isu",
                BitColor.Warning => " bit-tln-iwr",
                BitColor.SevereWarning => " bit-tln-isw",
                BitColor.Error => " bit-tln-ier",
                BitColor.PrimaryBackground => " bit-tln-ipbg",
                BitColor.SecondaryBackground => " bit-tln-isbg",
                BitColor.TertiaryBackground => " bit-tln-itbg",
                BitColor.PrimaryForeground => " bit-tln-ipfg",
                BitColor.SecondaryForeground => " bit-tln-isfg",
                BitColor.TertiaryForeground => " bit-tln-itfg",
                BitColor.PrimaryBorder => " bit-tln-ipbr",
                BitColor.SecondaryBorder => " bit-tln-isbr",
                BitColor.TertiaryBorder => " bit-tln-itbr",
                _ => " bit-tln-ipr"
            });
        }

        var size = GetSize(item);
        if (size is not null)
        {
            className.Append(size switch
            {
                BitSize.Small => " bit-tln-ism",
                BitSize.Medium => " bit-tln-imd",
                BitSize.Large => " bit-tln-ilg",
                _ => " bit-tln-imd"
            });
        }

        var variant = GetVariant(item);
        if (variant is not null)
        {
            className.Append(variant switch
            {
                BitVariant.Fill => " bit-tln-ivf",
                BitVariant.Outline => " bit-tln-ivo",
                BitVariant.Text => " bit-tln-ivt",
                _ => " bit-tln-ivf"
            });
        }

        var lineStyle = GetLineStyle(item);
        if (lineStyle is not null)
        {
            className.Append(lineStyle switch
            {
                BitLineStyle.Dashed => " bit-tln-ild",
                BitLineStyle.Dotted => " bit-tln-ilt",
                // Unlike the timeline-level solid line, an explicitly solid item needs a class of its own
                // to win over a dashed or a dotted timeline.
                _ => " bit-tln-ils"
            });
        }

        var @class = GetClass(item);
        if (@class is not null)
        {
            className.Append(' ').Append(@class);
        }

        if (GetIsDisabled(item))
        {
            className.Append(" bit-tln-ids");
        }

        if (GetReversed(item))
        {
            className.Append(" bit-tln-irv");
        }

        if (isInteractive)
        {
            className.Append(" bit-tln-int");
        }

        return className.ToString();
    }

    // An item only takes part in the keyboard and pointer interactions when something actually listens
    // to its click, so that a purely presentational timeline is not exposed as a list of buttons.
    internal bool IsItemInteractive(TItem? item)
    {
        if (item is null) return false;

        if (OnItemClick.HasDelegate) return true;

        if (item is BitTimelineItem timelineItem)
        {
            return timelineItem.OnClick is not null;
        }

        if (item is BitTimelineOption timelineOption)
        {
            return timelineOption.OnClick.HasDelegate;
        }

        if (NameSelectors is null) return false;

        if (NameSelectors.OnClick.Selector is not null)
        {
            return NameSelectors.OnClick.Selector!(item) is not null;
        }

        return NameSelectors.OnClick.GetValue(item) is not null;
    }

    internal async Task HandleOnItemClick(TItem item)
    {
        // The item renders as a div, where the disabled attribute is ineffective, so gate the handler
        // with the combined enabled state (timeline-level and item-level) to match the rendered state.
        if (Disabled || GetIsDisabled(item)) return;

        await OnItemClick.InvokeAsync(item);

        if (item is BitTimelineItem timelineItem)
        {
            timelineItem.OnClick?.Invoke(timelineItem);
        }
        else if (item is BitTimelineOption timelineOption)
        {
            await timelineOption.OnClick.InvokeAsync(timelineOption);
        }
        else
        {
            if (NameSelectors is null) return;

            if (NameSelectors.OnClick.Selector is not null)
            {
                NameSelectors.OnClick.Selector!(item)?.Invoke(item);
            }
            else
            {
                NameSelectors.OnClick.GetValue(item)?.Invoke(item);
            }
        }
    }

    internal string? GetAriaLabel(TItem? item)
    {
        if (item is null) return null;

        if (item is BitTimelineItem timelineItem)
        {
            return timelineItem.AriaLabel;
        }

        if (item is BitTimelineOption timelineOption)
        {
            return timelineOption.AriaLabel;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.AriaLabel.Selector is not null)
        {
            return NameSelectors.AriaLabel.Selector!(item);
        }

        return NameSelectors.AriaLabel.GetValue(item);
    }

    internal string? GetClass(TItem? item)
    {
        if (item is null) return null;

        if (item is BitTimelineItem timelineItem)
        {
            return timelineItem.Class;
        }

        if (item is BitTimelineOption timelineOption)
        {
            return timelineOption.Class;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.Class.Selector is not null)
        {
            return NameSelectors.Class.Selector!(item);
        }

        return NameSelectors.Class.GetValue(item);
    }

    internal BitIconInfo? GetIcon(TItem? item)
    {
        if (item is null) return null;

        if (item is BitTimelineItem timelineItem)
        {
            return timelineItem.Icon;
        }

        if (item is BitTimelineOption timelineOption)
        {
            return timelineOption.Icon;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.Icon.Selector is not null)
        {
            return NameSelectors.Icon.Selector!(item);
        }

        return NameSelectors.Icon.GetValue(item);
    }

    internal string? GetIconName(TItem? item)
    {
        if (item is null) return null;

        if (item is BitTimelineItem timelineItem)
        {
            return timelineItem.IconName;
        }

        if (item is BitTimelineOption timelineOption)
        {
            return timelineOption.IconName;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.IconName.Selector is not null)
        {
            return NameSelectors.IconName.Selector!(item);
        }

        return NameSelectors.IconName.GetValue(item);
    }

    internal bool GetIsDisabled(TItem? item)
    {
        if (item is null) return true;

        if (item is BitTimelineItem timelineItem)
        {
            return timelineItem.IsDisabled;
        }

        if (item is BitTimelineOption timelineOption)
        {
            return timelineOption.IsDisabled;
        }

        if (NameSelectors is null) return false;

        if (NameSelectors.IsDisabled.Selector is not null)
        {
            return NameSelectors.IsDisabled.Selector!(item);
        }

        return NameSelectors.IsDisabled.GetValue(item, false);
    }

    // Joins the style of the item with the one of the Styles object, so an item that carries neither of
    // them renders no style attribute at all instead of a lone separator.
    internal string? GetItemStyles(TItem? item)
    {
        var itemStyle = GetStyle(item);
        var stylesItem = Styles?.Item;

        if (itemStyle.HasNoValue()) return stylesItem;
        if (stylesItem.HasNoValue()) return itemStyle;

        return $"{itemStyle};{stylesItem}";
    }

    internal string? GetStyle(TItem? item)
    {
        if (item is null) return null;

        if (item is BitTimelineItem timelineItem)
        {
            return timelineItem.Style;
        }

        if (item is BitTimelineOption timelineOption)
        {
            return timelineOption.Style;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.Style.Selector is not null)
        {
            return NameSelectors.Style.Selector!(item);
        }

        return NameSelectors.Style.GetValue(item);
    }

    internal RenderFragment<TItem>? GetPrimaryContent(TItem? item)
    {
        if (item is null) return null;

        if (item is BitTimelineItem timelineItem)
        {
            return timelineItem.PrimaryContent as RenderFragment<TItem>;
        }

        if (item is BitTimelineOption timelineOption)
        {
            return timelineOption.PrimaryContent as RenderFragment<TItem>;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.PrimaryContent.Selector is not null)
        {
            return NameSelectors.PrimaryContent.Selector!(item);
        }

        return NameSelectors.PrimaryContent.GetValue(item);
    }

    internal RenderFragment<TItem>? GetSecondaryContent(TItem? item)
    {
        if (item is null) return null;

        if (item is BitTimelineItem timelineItem)
        {
            return timelineItem.SecondaryContent as RenderFragment<TItem>;
        }

        if (item is BitTimelineOption timelineOption)
        {
            return timelineOption.SecondaryContent as RenderFragment<TItem>;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.SecondaryContent.Selector is not null)
        {
            return NameSelectors.SecondaryContent.Selector!(item);
        }

        return NameSelectors.SecondaryContent.GetValue(item);
    }

    internal string? GetPrimaryText(TItem? item)
    {
        if (item is null) return null;

        if (item is BitTimelineItem timelineItem)
        {
            return timelineItem.PrimaryText;
        }

        if (item is BitTimelineOption timelineOption)
        {
            return timelineOption.PrimaryText;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.PrimaryText.Selector is not null)
        {
            return NameSelectors.PrimaryText.Selector!(item);
        }

        return NameSelectors.PrimaryText.GetValue(item);
    }

    internal string? GetSecondaryText(TItem? item)
    {
        if (item is null) return null;

        if (item is BitTimelineItem timelineItem)
        {
            return timelineItem.SecondaryText;
        }

        if (item is BitTimelineOption timelineOption)
        {
            return timelineOption.SecondaryText;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.SecondaryText.Selector is not null)
        {
            return NameSelectors.SecondaryText.Selector!(item);
        }

        return NameSelectors.SecondaryText.GetValue(item);
    }

    internal bool GetHideDot(TItem? item)
    {
        if (item is null) return false;

        if (item is BitTimelineItem timelineItem)
        {
            return timelineItem.HideDot;
        }

        if (item is BitTimelineOption timelineOption)
        {
            return timelineOption.HideDot;
        }

        // A custom item type with no name selectors exposes no HideDot value, so the dot is rendered
        // (the same default as the BitTimelineItem and the BitTimelineOption APIs).
        if (NameSelectors is null) return false;

        if (NameSelectors.HideDot.Selector is not null)
        {
            return NameSelectors.HideDot.Selector!(item);
        }

        return NameSelectors.HideDot.GetValue(item, false);
    }

    internal bool GetReversed(TItem? item)
    {
        if (item is null) return false;

        if (item is BitTimelineItem timelineItem)
        {
            return timelineItem.Reversed;
        }

        if (item is BitTimelineOption timelineOption)
        {
            return timelineOption.Reversed;
        }

        // A custom item type with no name selectors exposes no Reversed value, so the item keeps the
        // direction of the timeline itself.
        if (NameSelectors is null) return false;

        if (NameSelectors.Reversed.Selector is not null)
        {
            return NameSelectors.Reversed.Selector!(item);
        }

        return NameSelectors.Reversed.GetValue(item, false);
    }

    internal RenderFragment<TItem>? GetDotTemplate(TItem? item)
    {
        if (item is null) return null;

        if (item is BitTimelineItem timelineItem)
        {
            return timelineItem.DotTemplate as RenderFragment<TItem>;
        }

        if (item is BitTimelineOption timelineOption)
        {
            return timelineOption.DotTemplate as RenderFragment<TItem>;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.DotTemplate.Selector is not null)
        {
            return NameSelectors.DotTemplate.Selector!(item);
        }

        return NameSelectors.DotTemplate.GetValue(item);
    }

    internal RenderFragment<TItem>? GetTemplate(TItem? item)
    {
        if (item is null) return null;

        if (item is BitTimelineItem timelineItem)
        {
            return timelineItem.Template as RenderFragment<TItem>;
        }

        if (item is BitTimelineOption timelineOption)
        {
            return timelineOption.Template as RenderFragment<TItem>;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.Template.Selector is not null)
        {
            return NameSelectors.Template.Selector!(item);
        }

        return NameSelectors.Template.GetValue(item);
    }

    internal string? GetTitle(TItem? item)
    {
        if (item is null) return null;

        if (item is BitTimelineItem timelineItem)
        {
            return timelineItem.Title;
        }

        if (item is BitTimelineOption timelineOption)
        {
            return timelineOption.Title;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.Title.Selector is not null)
        {
            return NameSelectors.Title.Selector!(item);
        }

        return NameSelectors.Title.GetValue(item);
    }

    internal BitSize? GetSize(TItem? item)
    {
        if (item is null) return null;

        if (item is BitTimelineItem timelineItem)
        {
            return timelineItem.Size;
        }

        if (item is BitTimelineOption timelineOption)
        {
            return timelineOption.Size;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.Size.Selector is not null)
        {
            return NameSelectors.Size.Selector!(item);
        }

        return NameSelectors.Size.GetValue(item, null);
    }

    internal BitColor? GetColor(TItem? item)
    {
        if (item is null) return null;

        if (item is BitTimelineItem timelineItem)
        {
            return timelineItem.Color;
        }

        if (item is BitTimelineOption timelineOption)
        {
            return timelineOption.Color;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.Color.Selector is not null)
        {
            return NameSelectors.Color.Selector!(item);
        }

        return NameSelectors.Color.GetValue(item, null);
    }

    internal BitVariant? GetVariant(TItem? item)
    {
        if (item is null) return null;

        if (item is BitTimelineItem timelineItem)
        {
            return timelineItem.Variant;
        }

        if (item is BitTimelineOption timelineOption)
        {
            return timelineOption.Variant;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.Variant.Selector is not null)
        {
            return NameSelectors.Variant.Selector!(item);
        }

        return NameSelectors.Variant.GetValue(item, null);
    }

    internal BitLineStyle? GetLineStyle(TItem? item)
    {
        if (item is null) return null;

        if (item is BitTimelineItem timelineItem)
        {
            return timelineItem.LineStyle;
        }

        if (item is BitTimelineOption timelineOption)
        {
            return timelineOption.LineStyle;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.LineStyle.Selector is not null)
        {
            return NameSelectors.LineStyle.Selector!(item);
        }

        return NameSelectors.LineStyle.GetValue(item, null);
    }
}

// The class or style parts an item renders with, by value.
// Outside the generic component, for its AOT build (BitGenericRecordsAotContractTests).
internal readonly record struct BitTimelineItemParts(string? Item, string? PrimaryContent, string? PrimaryText,
                                                     string? SecondaryContent, string? SecondaryText, string? Divider,
                                                     string? Dot, string? Icon)
{
    public static BitTimelineItemParts From(BitTimelineClassStyles? parts) => parts is null
        ? default
        : new(parts.Item, parts.PrimaryContent, parts.PrimaryText, parts.SecondaryContent, parts.SecondaryText,
              parts.Divider, parts.Dot, parts.Icon);
}
