using System.Globalization;

namespace Bit.BlazorUI;

/// <summary>
/// A single tab of a <see cref="BitPivot"/>: its header, which is rendered into the tablist, and the
/// content of the tabpanel that the header selects.
/// </summary>
public partial class BitPivotItem : BitComponentBase
{
    private (bool, BitVisibility, string?, string?, string?, string?, string?, string?, int?, bool?, bool?) _lastHeaderState;
    private (RenderFragment?, string?, string?) _lastPanelState;
    private int _lastRenderPass;
    private int _lastParametersPass;
    // The IsSelected the last pass of the parameters or the pivot itself left behind, which tells the page turning it on.
    private bool _lastIsSelected;



    [CascadingParameter] private BitPivot? Parent { get; set; }



    /// <summary>
    /// The content of the pivot item, It can be Any custom tag or a text (alias of ChildContent).
    /// </summary>
    [Parameter] public RenderFragment? Body { get; set; }

    /// <summary>
    /// The custom css class of the content of the pivot item.
    /// </summary>
    [Parameter] public string? BodyClass { get; set; }

    /// <summary>
    /// The custom css style of the content of the pivot item.
    /// </summary>
    [Parameter] public string? BodyStyle { get; set; }

    /// <summary>
    /// The content of the pivot item, It can be Any custom tag or a text.
    /// </summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>
    /// Overrides the Dismissible of the parent pivot for this item alone, so a single tab can gain or
    /// lose its dismiss button independently of the rest.
    /// </summary>
    [Parameter] public bool? Dismissible { get; set; }

    /// <summary>
    /// The content of the pivot item header, It can be Any custom tag or a text.
    /// </summary>
    [Parameter] public RenderFragment? Header { get; set; }

    /// <summary>
    /// The text of the pivot item header, The text displayed of each pivot link.
    /// </summary>
    [Parameter] public string? HeaderText { get; set; }

    /// <summary>
    /// Gets or sets the icon to display next to the pivot link using custom CSS classes for external icon libraries.
    /// Takes precedence over <see cref="IconName"/> when both are set.
    /// </summary>
    [Parameter] public BitIconInfo? Icon { get; set; }

    /// <summary>
    /// Gets or sets the name of the icon to display next to the pivot link from the built-in Fluent UI icons.
    /// For external icon libraries, use <see cref="Icon"/> instead.
    /// </summary>
    [Parameter] public string? IconName { get; set; }

    /// <summary>
    /// Whether or not the item is selected. Turning it on selects the item.
    /// </summary>
    [Parameter, ResetClassBuilder, ResetStyleBuilder, TwoWayBound]
    public bool IsSelected { get; set; }

    /// <summary>
    /// Defines an optional item count displayed in parentheses just after the link text.
    /// </summary>
    [Parameter] public int? ItemCount { get; set; }

    /// <summary>
    /// A required key to uniquely identify a pivot item.
    /// </summary>
    [Parameter] public string? Key { get; set; }

    /// <summary>
    /// Callback for when this pivot item header is clicked or activated from the keyboard.
    /// </summary>
    [Parameter] public EventCallback OnClick { get; set; }

    /// <summary>
    /// Callback for when the dismiss button of this pivot item is clicked, or the Delete key is
    /// pressed while it holds the focus.
    /// </summary>
    [Parameter] public EventCallback OnDismiss { get; set; }

    /// <summary>
    /// Overrides the Reorderable of the parent pivot for this item alone, so a single tab can be
    /// pinned in place while the rest of the header is reordered, or the other way around.
    /// </summary>
    [Parameter] public bool? Reorderable { get; set; }

    /// <summary>
    /// The title (tooltip) of the pivot item header, which is the usual place for the full text of a
    /// header that is too long to be shown in one.
    /// </summary>
    [Parameter] public string? Title { get; set; }



    internal void SetIsSelected(bool value)
    {
        _lastIsSelected = value;

        _ = AssignIsSelected(value);

        // An IsSelected set one way keeps the value the page gave it.
        _lastIsSelected = IsSelected;

        // The assignment resets these only once the page's IsSelectedChanged has returned, which is after the render
        // below when that handler awaits, and nothing renders the tab again afterwards.
        ClassBuilder.Reset();
        StyleBuilder.Reset();

        StateHasChanged();
    }

    // Part of what this item renders - its tabindex, its aria-controls - is state the pivot owns
    // rather than a parameter of its own, and Blazor skips re-rendering a child whose parameters
    // have not changed, so the pivot asks the item to render itself when that state moves.
    internal void Refresh()
    {
        if (IsDisposed) return;

        StateHasChanged();
    }

    // The header item and selected item parts of the pivot's Classes and Styles are part of this tab's own strings.
    internal void RefreshClassStyles()
    {
        if (IsDisposed) return;

        ClassBuilder.Reset();
        StyleBuilder.Reset();

        StateHasChanged();
    }



    protected override string RootElementClass => "bit-pvti";

    // The pivot decides which of its tabs is selected: an IsSelected the page sets one way stays on after another tab
    // has been picked, and the tab would go on looking selected next to that one.
    internal bool _IsSelected => Parent is null ? IsSelected : Parent.SelectedItem == this;

    private bool _IsReorderable => Parent?.GetItemReorderable(this) is true;

    // A tab of a disabled pivot cannot be activated either, so it says so like one disabled on its own.
    private bool _IsDisabled => Disabled || Parent?.Disabled is true;

    // Nor does it run the page's activation handlers: the tab is the pivot's control, not a host of live content.
    private protected override bool IsActivationDisabled => _IsDisabled;

    // The count the way the reader's culture writes it, which the tab and its copy in the overflow menu both show.
    // .NET formats a number in ASCII digits whatever the culture, so the culture's own are put in their place.
    internal string? _ItemCountText
    {
        get
        {
            var culture = CultureInfo.CurrentCulture;
            var digits = culture.NumberFormat.NativeDigits;
            var text = ItemCount?.ToString("N0", culture);

            if (text is null || digits[0] == "0") return text;

            return string.Concat(text.Select(c => char.IsAsciiDigit(c) ? digits[c - '0'] : c.ToString()));
        }
    }

    // The class and the style the tab is drawn with, which the pivot reads to tell whether its header has to be measured.
    internal string? _ClassNames => ClassBuilder.Value;
    internal string? _StyleValue => StyleBuilder.Value;

    protected override void RegisterCssClasses() => ClassBuilder.Register(BuildCssClasses);

    private void BuildCssClasses(BitCssParts parts)
    {
        parts.Add(Parent?.Classes?.HeaderItem);

        if (_IsSelected)
        {
            parts.Add($"bit-pvti-sel {Parent?.Classes?.SelectedItem}");
        }
    }

    protected override void RegisterCssStyles() => StyleBuilder.Register(BuildCssStyle);

    private void BuildCssStyle(BitCssParts parts)
    {
        parts.Add(Parent?.Styles?.HeaderItem);

        if (_IsSelected)
        {
            parts.Add(Parent?.Styles?.SelectedItem);
        }
    }

    protected override async Task OnInitializedAsync()
    {
        _lastIsSelected = IsSelected;

        Parent?.RegisterItem(this);

        await base.OnInitializedAsync();
    }

    protected override async Task OnParametersSetAsync()
    {
        await base.OnParametersSetAsync();

        RefreshPanel();

        var turnedOn = IsSelected && _lastIsSelected is false;

        _lastIsSelected = IsSelected;

        if (turnedOn)
        {
            Parent?.HandleItemSelectedByPage(this);
        }

        // Everything the parent draws on its own behalf out of this item - the overflow menu copy of
        // the header, the roving tabindex, the dismiss button - is stale as soon as any of these
        // change, and the parent has no other way of hearing about it.
        // The Icon is compared by the classes it renders rather than by the instance, so an item given
        // a freshly constructed BitIconInfo on every render of its parent does not report a change
        // that is not one, which would leave the two StateHasChanged calls feeding each other.
        var state = (Disabled, Visibility, HeaderText, Title, Icon?.GetCssClasses(), Icon?.Content, IconName, Key, ItemCount, Dismissible, Reorderable);

        if (state == _lastHeaderState) return;

        // A tab shown or hidden also moves the position every other tab announces in the set.
        var visibilityChanged = state.Item2 != _lastHeaderState.Item2;

        _lastHeaderState = state;

        Parent?.HandleItemStateChanged(this);

        if (visibilityChanged)
        {
            Parent?.RefreshWithItems();
        }
        else
        {
            Parent?.Refresh();
        }
    }



    // The pivot draws the panel, and it does so before its tabs are handed their new parameters, so a panel whose
    // content, class or style has changed is drawn once more. A content reading a variable of the page's markup (the one
    // of a loop) is another delegate on every render, so a change alone cannot ask for that: the render it asked for
    // would report the next one, without an end. It counts once per pass of the pivot's own parameters, and when the
    // pivot has not rendered in between, which is a component around the tab rendering on its own.
    private void RefreshPanel()
    {
        if (Parent is null) return;

        var state = (Body ?? ChildContent, BodyClass, BodyStyle);

        var changed = state != _lastPanelState
                   && (_lastParametersPass != Parent._ParametersPass || _lastRenderPass == Parent._RenderPass);

        _lastPanelState = state;
        _lastRenderPass = Parent._RenderPass;
        _lastParametersPass = Parent._ParametersPass;

        if (changed && Parent.IsItemPanelRendered(this))
        {
            Parent.Refresh();
        }
    }

    private async Task HandleOnClick()
    {
        if (Parent is null) return;

        await Parent.HandleItemClick(this);
    }

    private async Task HandleOnDismiss()
    {
        if (Parent is null) return;

        await Parent.HandleItemDismiss(this);
    }

    private void HandleOnFocusIn()
    {
        Parent?.HandleItemFocusIn(this);
    }

    private void HandleOnDragStart()
    {
        Parent?.HandleItemDragStart(this);
    }

    // The pivot renders the tabs the move changes (see BitPivot.HandleItemDragEnter), this one with them.
    private void HandleOnDragEnter()
    {
        SkipEventRender();

        Parent?.HandleItemDragEnter(this);
    }

    private void HandleOnDragEnd()
    {
        Parent?.HandleItemDragEnd();
    }

    private async Task HandleOnDrop()
    {
        if (Parent is null) return;

        await Parent.HandleItemDrop(this);
    }



    protected override async ValueTask DisposeAsync(bool disposing)
    {
        if (IsDisposed || disposing is false) return;

        Parent?.UnregisterItem(this);

        await base.DisposeAsync(disposing);
    }



    // The pivot's panel is labelled by the item (aria-labelledby), and the order of the items is read off their ids.
    internal override bool _NeedsRootId => true;
}
