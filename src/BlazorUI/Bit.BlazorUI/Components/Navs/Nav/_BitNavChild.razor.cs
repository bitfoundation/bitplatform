using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;

namespace Bit.BlazorUI;

public partial class _BitNavChild<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TItem> : IDisposable where TItem : class
{
    private bool _disposed;
    private bool _rendersHeader;
    private bool _rendersContainer;
    // Set by an event that changed nothing this child renders, and taken by the render Blazor asks for right after the
    // handler's synchronous part, which is the one it skips.
    private bool _skipRender;
    // What the item was last drawn from (see ShouldRender), and the children it drew below it.
    private Drawn _drawn;
    private TItem[]? _drawnChildItems;
    // The children rendered below this one out of the Items API, which a render this one skips asks in its place.
    private List<_BitNavChild<TItem>>? _childComponents;
    private TItem? _registeredItem;
    private ElementReference _headerElement;
    private ElementReference _registeredElement;
    private _BitNavItemContainer? _container;
    // Made the first time it is read: only a child that renders a description reads it.
    private string _DescriptionId => field ??= $"bit-nav-des-{BitShortId.NewId()}";



    [CascadingParameter] protected BitNav<TItem> Nav { get; set; } = default!;

    [CascadingParameter] protected _BitNavChild<TItem>? Parent { get; set; }



    [Parameter] public RenderFragment? ChildrenFragment { get; set; }

    [Parameter] public int Depth { get; set; }

    [Parameter] public TItem Item { get; set; } = default!;



    protected override bool ShouldRender()
    {
        if (_skipRender)
        {
            _skipRender = false;

            return false;
        }

        if (HasChanged()) return true;

        // A skipped render hands nothing to the children, and one of them may have changed all the same: the item that
        // was or is selected, one toggled, one edited in place. Each answers for itself.
        if (_childComponents is not null)
        {
            foreach (var child in _childComponents)
            {
                child.StateHasChanged();
            }
        }

        return false;
    }

    protected override void OnInitialized()
    {
        if (Nav is not null && Item is not BitNavOption)
        {
            Parent?.AddChildComponent(this);
        }

        base.OnInitialized();
    }

    private void AddChildComponent(_BitNavChild<TItem> child) => (_childComponents ??= []).Add(child);

    // Whether the item is drawn from anything but what it was drawn from last. The nav and the item are
    // references, so every render of the nav hands each item a parameter pass, which would render the whole tree for a
    // selection that moved between two of its items. The item is read rather than only compared by reference, so one edited
    // in place shows with the nav's next render, as it always has.
    private bool HasChanged()
        => IsAlwaysDrawn || CurrentDrawn() != _drawn || CurrentChildItems().SequenceEqual(_drawnChildItems, ReferenceEqualityComparer.Instance) is false;

    // Noted as the markup is drawn rather than when ShouldRender is asked, which is when a render is queued: a selection the
    // page holds back is taken back between the two, and a note of the selection that was never drawn would leave the item
    // as it is once the page accepts it.
    private void NoteRendered()
    {
        // What was drawn before is forgotten, so the item draws again once it is handed back or its template is taken away.
        if (IsAlwaysDrawn)
        {
            _drawn = default;
            _drawnChildItems = null;

            return;
        }

        var childItems = CurrentChildItems();

        _drawn = CurrentDrawn();
        _drawnChildItems = childItems.IsEmpty ? null : childItems.ToArray();
    }

    // Without a nav or an item there is nothing to compare, and a template may read anything of the page, as may the options
    // nested in this one.
    private bool IsAlwaysDrawn => Nav is null || Item is null || ChildrenFragment is not null || Nav.HasItemTemplates ||
                                  Nav.GetTemplate(Item) is not null || Nav.GetSuffixTemplate(Item) is not null;

    private Drawn CurrentDrawn()
    {
        var childCount = Nav.GetChildItems(Item).Count;
        var isExpanded = Nav.IsItemOpen(Item);
        var isSelected = Nav.IsSelected(Item);

        return new(Nav.ItemsRenderVersion, Item, Depth, childCount, isExpanded, isSelected,
                   isSelected is false && isExpanded is false && childCount > 0 && Nav.HasSelectedDescendant(Item),
                   Nav.GetIsDisabled(Item), Nav.GetIsSeparator(Item), Nav.GetForceAnchor(Item), Nav.GetDot(Item), Nav.GetText(Item),
                   Nav.GetTitle(Item), Nav.GetDescription(Item), Nav.ResolveHref(Nav.GetUrl(Item)), Nav.GetTarget(Item), Nav.GetRel(Item),
                   Nav.GetIconCss(Item), Nav.GetBadge(Item), Nav.GetBadgeAriaLabel(Item), Nav.GetAriaLabel(Item), Nav.GetAriaCurrent(Item),
                   Nav.GetExpandAriaLabel(Item), Nav.GetCollapseAriaLabel(Item), Nav.GetClass(Item), Nav.GetStyle(Item),
                   Nav.IsFilteredOut(Item), Nav.IsPassedThrough(Item));
    }

    // The children drawn below the item, which are those of an open one, or of one a search passes through.
    private Span<TItem> CurrentChildItems() => Nav.IsItemOpen(Item) || Nav.IsPassedThrough(Item) ? CollectionsMarshal.AsSpan(Nav.GetChildItems(Item)) : default;

    // Everything of an item (and of its place in the nav) that it draws. Its icon is its classes, since an icon can be
    // changed in place.
    private readonly record struct Drawn(int Version, TItem Item, int Depth, int ChildCount, bool IsExpanded, bool IsSelected,
                                         bool IsSelectedAncestor, bool IsDisabled, bool IsSeparator, bool ForceAnchor, bool Dot, string? Text,
                                         string? Title, string? Description, string? Url, string? Target, BitLinkRels? Rel,
                                         string? IconCss, string? Badge, string? BadgeAriaLabel, string? AriaLabel, BitNavAriaCurrent AriaCurrent,
                                         string? ExpandAriaLabel, string? CollapseAriaLabel, string? Class, string? Style,
                                         bool IsFilteredOut, bool IsPassedThrough);

    protected override void OnAfterRender(bool firstRender)
    {
        // The nav moves the focus between its items from the keyboard, so every item hands over the
        // element it rendered: the item's own anchor/button, or the group header button in Grouped mode.
        // What was rendered this time is what counts, since a reference is kept after its element is gone: a
        // group whose last child is removed turns its header button into a plain label, for instance.
        if (_rendersContainer && _container is not null)
        {
            RegisterItemElement(_container.Element);
        }
        else if (_rendersHeader && _headerElement.Id is not null)
        {
            RegisterItemElement(_headerElement);
        }
        else if (_registeredItem is not null)
        {
            Nav?.UnregisterItemElement(_registeredItem, _registeredElement);
            _registeredItem = null;
        }

        base.OnAfterRender(firstRender);
    }

    // The default key of an item carries its index, so a reordered collection re-keys the very same
    // component instance onto another item: the registration of the item this instance used to render is
    // dropped first, otherwise the nav would keep focusing an element that now belongs to another item.
    // The drop only goes through while the registration still points at this instance's own element, so
    // two items swapping places do not unregister each other's freshly registered element.
    private void RegisterItemElement(ElementReference element)
    {
        // No item, nothing to register: the nav keys its elements by item.
        if (Nav is null || Item is null) return;

        if (_registeredItem is not null && ReferenceEquals(_registeredItem, Item) is false)
        {
            Nav.UnregisterItemElement(_registeredItem, _registeredElement);
        }

        _registeredItem = Item;
        _registeredElement = element;

        Nav.RegisterItemElement(Item, element);
    }



    // The item takes a callback without arguments, which hands the event over all the same to a handler that reads it. The
    // delegate of a method group equals the one before, so the handler id survives re-renders (see HandleOnClick).
    private EventCallback ClickCallback => new(this, (Func<MouseEventArgs, Task>)HandleOnClick);

    // Method group (not a closure) so the EventCallback stays delegate-equal across renders and the DOM
    // click handler id survives re-renders; a per-render lambda gets disposed/recreated on each render,
    // making clicks that race a re-render (e.g. the swipe-trap pointerup re-render in BitNavPanel)
    // dispatch a stale handler id and silently fail on WebAssembly.
    private async Task HandleOnClick(MouseEventArgs e)
    {
        if (Nav is null) return;
        if (Nav.Disabled) return;
        if (Nav.GetIsDisabled(Item)) return;

        // The selection is read before the click is handled: the manual mode selects the clicked item right
        // here, and asking afterwards would report every freshly clicked item as the already-selected one
        // and swallow the click callback.
        var wasSelected = Nav.IsSelected(Item);

        if (Nav.GetChildItems(Item).Any() && Nav.GetUrl(Item).HasNoValue())
        {
            await ToggleItem();
        }
        else if (Nav.Mode == BitNavMode.Manual)
        {
            await Nav.SetSelectedItem(Item);
        }
        else
        {
            Nav.FollowInPageItem(Item, e);
        }

        if (wasSelected is false || Nav.Reselectable)
        {
            if (Nav.GetUrl(Item).HasValue() || Nav.GetForceAnchor(Item))
            {
                await Task.Yield(); // wait for the link to navigate first
            }
            await Nav.OnItemClick.InvokeAsync(Item);
        }
        else if (Nav.OnSelectedItemClick.HasDelegate)
        {
            await Task.Yield();
            await Nav.OnSelectedItemClick.InvokeAsync(Item);
        }
    }

    // Only remembered for the keyboard to move on from: rendering it would render the whole branch under this item.
    private void HandleOnFocusIn()
    {
        _skipRender = true;

        Nav?.SetFocusedItem(Item);
    }

    // The keyboard navigation is wired to the item's own element rather than to the root of the nav, so a
    // focusable element rendered by a template (an input, a checkbox, ...) keeps its own key handling
    // instead of being read as a move through the tree.
    private Task HandleOnKeyDown(KeyboardEventArgs e)
    {
        return Nav is null ? Task.CompletedTask : Nav.HandleOnKeyDown(Item, e);
    }

    // The chevron is a div with a button role, so Enter and Space have to be wired up by hand, as the
    // WAI-ARIA button pattern describes. The defaults of both keys (the page scrolling of Space, and the
    // navigation of the anchor the chevron lives in) are cancelled by the capture-phase guard in
    // BitNav.ts, which decides on the key actually pressed instead of the render-time
    // @onkeydown:preventDefault, which lags a keystroke behind and would swallow the Tab that follows an
    // activation.
    private async Task HandleToggleKeyDown(KeyboardEventArgs e)
    {
        if (e.Key is not ("Enter" or " " or "Spacebar")) return;

        await ToggleItem();
    }

    private async Task ToggleItem()
    {
        if (Nav is null) return;
        if (Nav.NoCollapse) return;
        if (Nav.Disabled) return;

        if (Nav.GetIsDisabled(Item) || Nav.GetChildItems(Item).Count is 0) return;

        await Nav.ToggleItem(Item);
    }

    private string GetItemContainerClasses(bool isDisabled, bool isSelected, bool isSelectedAncestor)
    {
        var parts = Nav.Classes;

        return Join(' ',
                    isDisabled ? "bit-nav-dis" : null,
                    isSelectedAncestor ? "bit-nav-sca" : null,
                    isSelected ? "bit-nav-sel" : null,
                    isSelected ? parts?.SelectedItemContainer : null,
                    parts?.ItemContainer);
    }

    // The fragments are declarations, so they are joined with a semicolon: a space would run two of them together into
    // a single malformed declaration.
    private string GetItemContainerStyles(bool isSelected)
    {
        var parts = Nav.Styles;

        return Join(';',
                    Nav.FitWidth && Nav.IconOnly is false ? $"padding-inline-end:{Nav.IndentPadding}px" : null,
                    parts?.ItemContainer,
                    isSelected ? parts?.SelectedItemContainer : null);
    }

    private string GetItemClasses(bool isSelected) => Join(' ', Nav.Classes?.Item, isSelected ? Nav.Classes?.SelectedItem : null);

    private string GetItemStyles(bool isSelected) => Join(';', Nav.Styles?.Item, isSelected ? Nav.Styles?.SelectedItem : null);

    // Most items have none of the parts or one of them, and take no string of their own for it.
    private static string Join(char separator, params ReadOnlySpan<string?> parts)
    {
        string? result = null;

        foreach (var part in parts)
        {
            if (part is null) continue;

            result = result is null ? part : $"{result}{separator}{part}";
        }

        return result ?? string.Empty;
    }

    private static readonly Dictionary<BitNavAriaCurrent, string> _AriaCurrentMap = new()
    {
        [BitNavAriaCurrent.Page] = "page",
        [BitNavAriaCurrent.Step] = "step",
        [BitNavAriaCurrent.Location] = "location",
        [BitNavAriaCurrent.Time] = "time",
        [BitNavAriaCurrent.Date] = "date",
        [BitNavAriaCurrent.True] = "true"
    };



    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (_disposed || disposing is false) return;

        if (_registeredItem is not null)
        {
            Nav?.UnregisterItemElement(_registeredItem, _registeredElement);
        }

        Parent?._childComponents?.Remove(this);

        _disposed = true;
    }
}
