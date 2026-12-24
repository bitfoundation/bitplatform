namespace Bit.BlazorUI;

public partial class BitMenuButtonOption : IDisposable
{
    private bool _disposed;

    [CascadingParameter] protected BitMenuButton<BitMenuButtonOption> Parent { get; set; } = default!;

    // The option this one is nested in, which is what tells a child option to register with its parent
    // instead of with the menu button - the top-level list is the menu, and a child belongs to a submenu.
    [CascadingParameter] protected BitMenuButtonOption? ParentOption { get; set; }


    /// <summary>
    /// The accessible name of the option, for the benefit of screen readers.
    /// Set it on an option whose visible label is an icon alone, or is too terse to stand on its own.
    /// </summary>
    [Parameter] public string? AriaLabel { get; set; }

    /// <summary>
    /// Turns the option into a check item: it is announced as a checkbox inside the menu, carries its
    /// <see cref="IsChecked"/> state as a check mark, and flips that state when it is clicked.
    /// </summary>
    /// <remarks>
    /// A menu of check items is usually one the user works inside of, so pair it with
    /// <c>CloseOnItemClick="false"</c> on the menu button to keep the callout open between the toggles.
    /// </remarks>
    [Parameter] public bool Checkable { get; set; }

    /// <summary>
    /// The nested <see cref="BitMenuButtonOption"/> components of the submenu that opens from this option.
    /// An option that has children opens its submenu instead of raising a click: it is announced with
    /// <c>aria-haspopup</c>, it carries a trailing chevron, and the arrow keys walk into and out of it.
    /// </summary>
    /// <remarks>
    /// A parent option is never a command of its own, so <see cref="Checkable"/>, <see cref="Href"/> and
    /// <see cref="OnClick"/> are ignored on it, and a sticky menu button never promotes it to its header.
    /// </remarks>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>
    /// The custom CSS classes of the option.
    /// </summary>
    [Parameter] public string? Class { get; set; }

    /// <summary>
    /// The description of the option: a second line under its text, in a smaller and quieter type - what an entry
    /// of a navigation (mega) menu says about where it leads.
    /// </summary>
    /// <remarks>
    /// It is announced as the description it is (<c>aria-describedby</c>) rather than as part of the name of the
    /// option. A <see cref="Template"/>, or the ItemTemplate of the menu button, renders the option in its place and
    /// leaves it out.
    /// </remarks>
    [Parameter] public string? Description { get; set; }

    /// <summary>
    /// The value of the href attribute of the option. If provided, the option renders as an anchor tag instead of button.
    /// </summary>
    [Parameter] public string? Href { get; set; }

    /// <summary>
    /// Gets or sets the icon to display using custom CSS classes for external icon libraries.
    /// Takes precedence over <see cref="IconName"/> when both are set.
    /// </summary>
    /// <remarks>
    /// Use this property to render icons from external libraries like FontAwesome, Material Icons, or Bootstrap Icons.
    /// For built-in Fluent UI icons, use <see cref="IconName"/> instead.
    /// </remarks>
    /// <example>
    /// Bootstrap: Icon="BitIconInfo.Bi("gear-fill")"
    /// FontAwesome: Icon="BitIconInfo.Fa("solid house")"
    /// Custom CSS: Icon="BitIconInfo.Css("my-icon-class")"
    /// </example>
    [Parameter] public BitIconInfo? Icon { get; set; }

    /// <summary>
    /// Name of an icon to render next to the option text.
    /// </summary>
    [Parameter] public string? IconName { get; set; }

    /// <summary>
    /// The checked state of a <see cref="Checkable"/> option, which supports two-way binding
    /// (<c>@bind-IsChecked</c>). The menu button flips it as the option is clicked.
    /// </summary>
    [Parameter] public bool IsChecked { get; set; }

    /// <summary>
    /// The callback that is called when the <see cref="IsChecked"/> value changes, which is what makes
    /// <c>@bind-IsChecked</c> work.
    /// </summary>
    [Parameter] public EventCallback<bool> IsCheckedChanged { get; set; }

    /// <summary>
    /// Whether or not the option is disabled.
    /// </summary>
    [Parameter] public bool IsDisabled { get; set; }

    /// <summary>
    /// If true, the option renders as the label of the group of options that follow it, instead of as a
    /// clickable item. It is presentational: the keyboard navigation steps over it.
    /// </summary>
    [Parameter] public bool IsHeader { get; set; }

    /// <summary>
    /// Determines the selection state of the item.
    /// </summary>
    [Parameter] public bool IsSelected { get; set; }

    /// <summary>
    /// If true, the option renders as a separator line instead of a clickable item.
    /// </summary>
    [Parameter] public bool IsSeparator { get; set; }

    /// <summary>
    /// A unique value to use as a key of the option.
    /// </summary>
    [Parameter] public string? Key { get; set; }

    /// <summary>
    /// Marks the option as the one pointing at the page the app currently sits on, by matching its <see cref="Href"/>
    /// against the current URL in the given mode. The option that matches carries <c>aria-current="page"</c> and the
    /// Current class-style part, and so does the row of the submenu it sits in. Left unset, the option is never marked.
    /// </summary>
    /// <remarks>
    /// A Wildcard (or a Regex) is run as the pattern the <see cref="Href"/> was written as, so unlike an Exact or a
    /// Prefix one it is never normalized: it has to be app-relative and to carry its leading slash itself, as in
    /// "/products/*".
    /// </remarks>
    [Parameter] public BitNavMatch? Match { get; set; }

    /// <summary>
    /// Click event handler of the option.
    /// </summary>
    [Parameter] public EventCallback<BitMenuButtonOption> OnClick { get; set; }

    /// <summary>
    /// Turns the option into a single-choice option: it is announced as a radio button inside the menu,
    /// carries its <see cref="IsChecked"/> state as a bullet, and checking it clears every other option of
    /// the menu button that names the same group.
    /// </summary>
    /// <remarks>
    /// It is the menu's answer to a set of mutually exclusive choices - a sort order, a zoom level - where
    /// <see cref="Checkable"/> is the answer to independent on/off ones. A group is identified by its name
    /// alone, so a group named in a submenu and in the menu around it is one group, and it outranks
    /// <see cref="Checkable"/> where both are set.
    /// </remarks>
    [Parameter] public string? RadioGroup { get; set; }

    /// <summary>
    /// The relationship of the link of the option to the current document, rendered as the rel attribute of its anchor.
    /// </summary>
    /// <remarks>
    /// A link opening a new tab (<see cref="Target"/> of <c>_blank</c>) gets <c>noopener</c> added to whatever this
    /// says, unless it already says what the opener relationship should be (<see cref="BitLinkRels.NoOpener"/>,
    /// <see cref="BitLinkRels.NoReferrer"/> or <see cref="BitLinkRels.Opener"/>). Nothing adds <c>noreferrer</c> on its
    /// own: ask for it here where the page the link leads to must not learn which page it was followed from.
    /// </remarks>
    [Parameter] public BitLinkRels? Rel { get; set; }

    /// <summary>
    /// The trailing text of the option, shown at its far end and read after its label - a keyboard shortcut,
    /// a count, a short hint.
    /// </summary>
    [Parameter] public string? SecondaryText { get; set; }

    /// <summary>
    /// The custom value for the style attribute of the option.
    /// </summary>
    [Parameter] public string? Style { get; set; }

    /// <summary>
    /// The value of the target attribute of the option when the option renders as an anchor tag (by providing the Href value).
    /// </summary>
    [Parameter] public string? Target { get; set; }

    /// <summary>
    /// The custom template for the option.
    /// </summary>
    [Parameter] public RenderFragment<BitMenuButtonOption>? Template { get; set; }

    /// <summary>
    /// Text to render in the option.
    /// </summary>
    [Parameter] public string? Text { get; set; }

    /// <summary>
    /// The tooltip to show when the mouse is placed on the option.
    /// </summary>
    [Parameter] public string? Title { get; set; }


    // The options nested in this one, kept so that a parent can be re-rendered together with its submenu.
    internal IList<BitMenuButtonOption> ChildItems { get; } = [];

    // How deep the option's menu is: zero for the menu the button opens, one more for each submenu.
    internal int Level => ParentOption is null ? 0 : ParentOption.Level + 1;

    // The check column is reserved per menu, so an option asks the list it is one of - the menu button's
    // own options, or the ones nested in the option it sits in. Both keep the answer for all their options until one
    // of them changes (OnParametersSet, and the registrations), rather than every option walking all the others.
    private bool _showCheckColumn => ParentOption is null
                                        ? Parent?.OptionsCheckColumn ?? false
                                        : ParentOption.ChildCheckColumn;

    private bool? _childCheckColumn;
    private bool? _hasCheckMark;

    private bool ChildCheckColumn => _childCheckColumn ??= ChildItems.Any(o => o.Checkable || o.RadioGroup.HasValue());

    internal void InternalStateHasChanged()
    {
        StateHasChanged();

        foreach (var child in ChildItems)
        {
            child.InternalStateHasChanged();
        }
    }

    // The checked state is written back through here rather than assigned from the outside, so that an option
    // bound with @bind-IsChecked reports the change to the page and one left unbound still keeps it: the
    // parameter holds the value until the page's next render, which only overwrites it if the page has a value
    // of its own to write.
    internal async Task SetIsChecked(bool value)
    {
        if (IsChecked == value) return;

        IsChecked = value;

        await IsCheckedChanged.InvokeAsync(value);

        StateHasChanged();
    }



    protected override async Task OnInitializedAsync()
    {
        // A nested option belongs to the submenu of the option it sits in rather than to the menu itself,
        // so it registers with its parent and stays out of the top-level list the menu is built from.
        if (ParentOption is null)
        {
            Parent?.RegisterOption(this);
        }
        else
        {
            ParentOption.ChildItems.Add(this);
            ParentOption._childCheckColumn = null;
            ParentOption.InternalStateHasChanged();
        }

        await base.OnInitializedAsync();
    }

    protected override void OnParametersSet()
    {
        // The option may point somewhere else now, or match the current URL another way, or have just joined its menu (the
        // first set follows the registration): the menu looks for the way to the current item again the next time a row asks.
        Parent?.ClearCurrentPath();

        // The menu this option is in reserves the check column on Checkable and RadioGroup. Once the option gains or loses
        // its mark, the answer kept for the menu goes, and the menu's options render again: their own parameters did
        // not change, so nothing else would line the others up with this one. The first set is the registration's.
        var hasCheckMark = Checkable || RadioGroup.HasValue();

        if (_hasCheckMark != hasCheckMark)
        {
            var registered = _hasCheckMark.HasValue;
            _hasCheckMark = hasCheckMark;

            if (ParentOption is null)
            {
                Parent?.ClearOptionsCheckColumn();

                // A checkable option joining the menu lines the ones already there up with it as well.
                if (registered || hasCheckMark) Parent?.RenderOptions();
            }
            else
            {
                ParentOption._childCheckColumn = null;

                if (registered) ParentOption.InternalStateHasChanged();
            }
        }

        base.OnParametersSet();
    }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (disposing is false || _disposed) return;

        if (ParentOption is null)
        {
            Parent?.UnregisterOption(this);
        }
        else
        {
            ParentOption.ChildItems.Remove(this);
            ParentOption._childCheckColumn = null;
            Parent?.ClearCurrentPath();

            // The siblings that are left re-render too, so a check column only this option needed goes with it.
            if (ParentOption._disposed is false)
            {
                ParentOption.InternalStateHasChanged();
            }
        }

        _disposed = true;
    }
}
