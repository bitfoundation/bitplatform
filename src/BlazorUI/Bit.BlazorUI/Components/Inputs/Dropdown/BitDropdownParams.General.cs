using System.Diagnostics.CodeAnalysis;

namespace Bit.BlazorUI;

/// <summary>
/// The parameters for every <see cref="BitDropdown{TItem, TValue}"/> component, whatever its type arguments.
/// </summary>
/// <remarks>
/// It carries the parameters of <c>BitDropdownParams&lt;TItem, TValue&gt;</c> that say nothing about the item and the
/// value types - the classes, the styles, the texts, the icons, the search settings and the like - so one object gives
/// every dropdown under a <see cref="BitParams"/> the same look. The ones that do (Items, ItemsProvider, NameSelectors,
/// ValueComparer and the functions reading an item) are only on <c>BitDropdownParams&lt;TItem, TValue&gt;</c>.
/// <br />
/// The two are used together: of one <see cref="BitParams"/>, a parameter the object of the dropdown's own type arguments
/// sets wins over the one set here, wherever each is listed, and the rest are taken from here. A nested
/// <see cref="BitParams"/> refines the one around it as always, so what either object of it sets wins over both of the
/// outer one. Where a dropdown can read more than one object of a kind - one of a type derived from it listed beside it -
/// each is merged over the ones listed before it.
/// <br />
/// It is also taken from a CascadingValue of the app's own of this type and <see cref="ParamName"/>, by every dropdown no
/// nearer <see cref="BitParams"/> or CascadingValue of that name hands an object it can read.
/// </remarks>
public partial class BitDropdownParams : BitComponentBaseParams, IBitGeneralParams
{
    /// <summary>
    /// Represents the parameter name used to identify the <see cref="BitDropdown{TItem, TValue}"/> cascading parameters within <see cref="BitParams"/>.
    /// </summary>
    /// <remarks>
    /// It is the name <see cref="BitDropdownParams{TItem, TValue}"/> cascades under too, so a dropdown reads both by it.
    /// </remarks>
    public const string ParamName = BitDropdownParams<object, object>.ParamName;



    // What BitParams reads of a params object by reflection is kept by its constructor rather than by the component
    // reading it, so the trimmer keeps it only for the params types an app creates.
    [DynamicDependency(DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicParameterlessConstructor, typeof(BitDropdownParams))]
    public BitDropdownParams() { }



    public string Name => ParamName;



    /// <summary>
    /// Detailed description of the dropdown for the benefit of screen readers. It is rendered into a
    /// visually hidden element that the dropdown references through its aria-describedby attribute,
    /// which is what lets a field carry an instruction too long to show next to it. It is read after
    /// <see cref="Description"/>, so the two can be used together.
    /// </summary>
    public string? AriaDescription { get; set; }

    /// <summary>
    /// Clears the typed search text after each selection in the multi select ComboBox mode, so the next
    /// item is picked from the full list instead of from the previous filter.
    /// </summary>
    public bool? AutoClearSearch { get; set; }

    /// <summary>
    /// Gives the focus to the dropdown as soon as it is rendered.
    /// </summary>
    public bool? AutoFocus { get; set; }

    /// <summary>
    /// Enables auto-focusing of the SearchBox input when the callout is open.
    /// </summary>
    public bool? AutoFocusSearchBox { get; set; }

    /// <summary>
    /// Makes Enter in the ComboBox mode pick the first item the typed text matches when no item matches
    /// it exactly, which is what an autocomplete does: typing "app" and pressing Enter then selects
    /// "Apple" instead of doing nothing. It takes precedence over <see cref="Dynamic"/>, so a term that
    /// matches an existing item selects that item rather than creating a new one out of it.
    /// </summary>
    public bool? AutoSelectFirstMatch { get; set; }

    /// <summary>
    /// The icon of the chevron down element of the dropdown.
    /// Takes precedence over <see cref="CaretDownIconName"/> when both are set.
    /// Use this property to render icons from external libraries like FontAwesome, Material Icons, or Bootstrap Icons.
    /// For built-in Fluent UI icons, use <see cref="CaretDownIconName"/> instead.
    /// </summary>
    /// <example>
    /// Bootstrap: CaretDownIcon="BitIconInfo.Bi("chevron-down")"
    /// FontAwesome: CaretDownIcon="BitIconInfo.Fa("solid chevron-down")"
    /// Custom CSS: CaretDownIcon="BitIconInfo.Css("my-chevron-class")"
    /// </example>
    public BitIconInfo? CaretDownIcon { get; set; }

    /// <summary>
    /// The icon name of the chevron down element of the dropdown from the Fluent UI icon set.
    /// For external icon libraries, use <see cref="CaretDownIcon"/> instead.
    /// </summary>
    public string? CaretDownIconName { get; set; }

    /// <summary>
    /// Shows the selected items like chips in the BitDropdown.
    /// </summary>
    public bool? Chips { get; set; }

    /// <summary>
    /// The composite format of the accessible name of the remove button of a chip, which receives the
    /// text of the item the chip stands for, for example "Remove {0}". Default: <see cref="BitStrings.RemoveFormat"/>.
    /// </summary>
    public string? ChipsRemoveButtonAriaLabel { get; set; }

    /// <summary>
    /// The icon of the remove button in the chips display.
    /// Takes precedence over <see cref="ChipsRemoveIconName"/> when both are set.
    /// Use this property to render icons from external libraries like FontAwesome, Material Icons, or Bootstrap Icons.
    /// For built-in Fluent UI icons, use <see cref="ChipsRemoveIconName"/> instead.
    /// </summary>
    public BitIconInfo? ChipsRemoveIcon { get; set; }

    /// <summary>
    /// The icon name of the remove button in the chips display from the Fluent UI icon set.
    /// For external icon libraries, use <see cref="ChipsRemoveIcon"/> instead.
    /// </summary>
    public string? ChipsRemoveIconName { get; set; }

    /// <summary>
    /// Custom CSS classes for different parts of the BitDropdown.
    /// </summary>
    public BitDropdownClassStyles? Classes { get; set; }

    /// <summary>
    /// The accessible name (and the tooltip) of the clear button of the dropdown.
    /// Default: <see cref="BitStrings.ClearSelection"/>.
    /// </summary>
    public string? ClearButtonAriaLabel { get; set; }

    /// <summary>
    /// The icon of the clear button of the dropdown.
    /// Takes precedence over <see cref="ClearButtonIconName"/> when both are set.
    /// Use this property to render icons from external libraries like FontAwesome, Material Icons, or Bootstrap Icons.
    /// For built-in Fluent UI icons, use <see cref="ClearButtonIconName"/> instead.
    /// </summary>
    public BitIconInfo? ClearButtonIcon { get; set; }

    /// <summary>
    /// The icon name of the clear button of the dropdown from the Fluent UI icon set.
    /// For external icon libraries, use <see cref="ClearButtonIcon"/> instead.
    /// </summary>
    public string? ClearButtonIconName { get; set; }

    /// <summary>
    /// Makes the Escape key take back the whole selection once there is nothing left for it to dismiss:
    /// the first press closes the callout (and, in the ComboBox mode, drops the text that was typed into
    /// it), and only a press with the callout already closed and nothing typed clears what is selected.
    /// It reports itself through <c>OnClear</c> exactly as the clear button does, and it is
    /// refused in the same places that button is - a read-only dropdown, a one-way binding.
    /// </summary>
    public bool? ClearOnEscape { get; set; }

    /// <summary>
    /// Determines whether picking an item in the callout closes it. It defaults to the behavior each
    /// mode expects: a single select dropdown closes, because the pick is the whole interaction, while
    /// a multi select one stays open so the next item can be picked right away. Set it explicitly to
    /// keep a single select callout open (a long list the user keeps trying options from) or to close a
    /// multi select one after every pick.
    /// </summary>
    public bool? CloseOnSelect { get; set; }

    /// <summary>
    /// The general color of the dropdown.
    /// </summary>
    public BitColor? Color { get; set; }

    /// <summary>
    /// Activates the ComboBox feature in BitDropDown component.
    /// </summary>
    public bool? Combo { get; set; }

    /// <summary>
    /// The accessible name (and the tooltip) of the add button in the responsive ComboBox mode.
    /// Default: <see cref="BitStrings.Add"/>.
    /// </summary>
    public string? ComboBoxAddButtonAriaLabel { get; set; }

    /// <summary>
    /// The icon of the add button in the responsive ComboBox mode.
    /// Takes precedence over <see cref="ComboBoxAddButtonIconName"/> when both are set.
    /// Use this property to render icons from external libraries like FontAwesome, Material Icons, or Bootstrap Icons.
    /// For built-in Fluent UI icons, use <see cref="ComboBoxAddButtonIconName"/> instead.
    /// </summary>
    public BitIconInfo? ComboBoxAddButtonIcon { get; set; }

    /// <summary>
    /// The icon name of the add button in the responsive ComboBox mode from the Fluent UI icon set.
    /// For external icon libraries, use <see cref="ComboBoxAddButtonIcon"/> instead.
    /// </summary>
    public string? ComboBoxAddButtonIconName { get; set; }

    /// <summary>
    /// The debounce time in milliseconds for the search and combo box inputs (applied when Immediate is enabled).
    /// </summary>
    public int? DebounceTime { get; set; }

    /// <summary>
    /// The description rendered below the dropdown, which is also tied to it as its accessible
    /// description, so a screen reader reads it along with the dropdown instead of leaving it as text
    /// that only happens to sit nearby.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// Determines the allowed drop directions of the callout.
    /// </summary>
    public BitDropDirection? DropDirection { get; set; }

    /// <summary>
    /// It is allowed to add a new item in the ComboBox mode. While the typed text names no item the list
    /// offers to create one out of it, so that adding an item is something the user can see and click
    /// rather than a shortcut they have to know about (see <see cref="DynamicItemTextFormat"/>). Leaving the
    /// input with Tab or with a click outside keeps the typed text the way Enter does; anything else that closes
    /// the list (Escape, a scroll of the page, the close button or the swipe of the responsive panel) drops it.
    /// </summary>
    public bool? Dynamic { get; set; }

    /// <summary>
    /// The composite format of the row the callout offers to create a new item with in the
    /// <see cref="Dynamic"/> ComboBox mode, which receives the text the item would be created from,
    /// for example "Add \"{0}\"". Default: <see cref="BitStrings.AddItemFormat"/>.
    /// </summary>
    public string? DynamicItemTextFormat { get; set; }

    /// <summary>
    /// The text to render in the callout when there is no item to show.
    /// </summary>
    public string? EmptyText { get; set; }

    /// <summary>
    /// What a screen reader is given for a rejection with no text of its own - an error message template, or the
    /// forced invalid state - in place of the default "Invalid input".
    /// </summary>
    /// <remarks>
    /// It reaches every dropdown the params do, whatever its template says, so set here it is only a generic
    /// replacement for "Invalid input" in the language of the page, and it makes the forced invalid state of those
    /// dropdowns announce it too. A reason that fits one dropdown alone belongs on that dropdown.
    /// </remarks>
    public string? ErrorMessageAriaLabel { get; set; }

    /// <summary>
    /// Enables fit-content value for the width of the root element.
    /// </summary>
    public bool? FitWidth { get; set; }

    /// <summary>
    /// Removes the already selected items from the callout, which suits a multi select dropdown whose
    /// selection is visible as chips and whose list is therefore only about what is left to pick.
    /// A group header left naming nothing, and a divider left without items on one of its sides, are
    /// removed along with them.
    /// It has no effect when the items come from an <c>ItemsProvider</c>, which hands over the
    /// window it was asked for and is the only place that can leave the selected items out of it.
    /// </summary>
    public bool? HideSelectedItems { get; set; }

    /// <summary>
    /// Highlights the part of the item text that matched the current search text in the callout.
    /// Only applies to the default item rendering, not to a custom <c>ItemTemplate</c>.
    /// The highlighted part is found by the built-in algorithm (<see cref="SearchMode"/> and
    /// <see cref="SearchIgnoreDiacritics"/>), so a custom <c>SearchFunction</c> that matches by
    /// some other rule can produce items with nothing to highlight.
    /// </summary>
    public bool? HighlightSearch { get; set; }

    /// <summary>
    /// Searches the items as the user types in the search box (based on the 'oninput' HTML event)
    /// instead of waiting for the search box to be committed.
    /// The ComboBox input always searches as it is typed - that is what a combo box is - so there it
    /// only decides whether <see cref="DebounceTime"/> and <see cref="ThrottleTime"/> apply.
    /// </summary>
    public bool? Immediate { get; set; }

    /// <summary>
    /// The icon of the check mark in the multi-select items.
    /// Takes precedence over <see cref="ItemCheckIconName"/> when both are set.
    /// Use this property to render icons from external libraries like FontAwesome, Material Icons, or Bootstrap Icons.
    /// For built-in Fluent UI icons, use <see cref="ItemCheckIconName"/> instead.
    /// </summary>
    public BitIconInfo? ItemCheckIcon { get; set; }

    /// <summary>
    /// The icon name of the check mark in the multi-select items from the Fluent UI icon set.
    /// For external icon libraries, use <see cref="ItemCheckIcon"/> instead.
    /// </summary>
    public string? ItemCheckIconName { get; set; }

    /// <summary>
    /// The height of each item in pixels for virtualization.
    /// </summary>
    public int? ItemSize { get; set; }

    /// <summary>
    /// The delay in milliseconds before an <c>ItemsProvider</c> request is issued, which collapses
    /// the bursts of requests produced by fast scrolling and typing into a single one.
    /// </summary>
    public int? ItemsProviderDebounceTime { get; set; }

    /// <summary>
    /// The text of the label element of the dropdown.
    /// </summary>
    public string? Label { get; set; }

    /// <summary>
    /// Shows a loading indicator in the callout (and in place of the caret down element) while the items are being fetched.
    /// The dropdown stays interactive, so the user can still open the callout and see the loading state.
    /// </summary>
    public bool? Loading { get; set; }

    /// <summary>
    /// The text to render in the callout in place of the items while <see cref="Loading"/> is enabled.
    /// </summary>
    public string? LoadingText { get; set; }

    /// <summary>
    /// The maximum number of selected items rendered in the dropdown itself. Beyond it, the chips display
    /// collapses the extra ones into an overflow indicator and the text display switches to a summary.
    /// Zero or null renders every selected item.
    /// </summary>
    public int? MaxDisplayedItems { get; set; }

    /// <summary>
    /// The maximum height of the scrollable item list of the callout in pixels, which is what keeps a
    /// long list from taking over the screen. It is applied on top of the space the viewport leaves, so
    /// it can only ever make the list shorter: a callout near the bottom of the window is still capped
    /// by the room it has. A value that is not greater than zero (and null) leaves the viewport alone
    /// to decide.
    /// </summary>
    public int? MaxHeight { get; set; }

    /// <summary>
    /// The maximum number of items that can be selected in multi select mode.
    /// A value that is not greater than zero (and null) means no limit.
    /// </summary>
    public int? MaxSelectedItems { get; set; }

    /// <summary>
    /// The composite format of the message announced to screen readers once <see cref="MaxSelectedItems"/>
    /// is reached, which receives that limit, for example "Maximum of {0} items selected". Reaching the
    /// limit disables the items that are not selected yet, which is a change only a sighted user can
    /// notice on their own. Default: <see cref="BitStrings.MaxSelectedItemsFormat"/>.
    /// </summary>
    public string? MaxSelectedItemsText { get; set; }

    /// <summary>
    /// The number of characters the search text must reach before the items get filtered.
    /// While the search text is shorter, the full list is shown and no search is performed.
    /// </summary>
    public int? MinSearchLength { get; set; }

    /// <summary>
    /// The composite format of the hint the callout shows while the typed text is still shorter than
    /// <see cref="MinSearchLength"/>, which receives the number of characters that are still missing,
    /// for example "Type {0} more characters to search". It is what tells the user that the list they
    /// are looking at is the full one rather than the result of what they typed, and it is announced
    /// to screen readers as well. The hint is not shown at all while nothing has been typed, where the
    /// full list needs no explaining. Default: <see cref="BitStrings.MinSearchLengthFormat"/>, or
    /// <see cref="BitStrings.OneMoreCharacterToSearch"/> when a single character is missing.
    /// </summary>
    public string? MinSearchLengthText { get; set; }

    /// <summary>
    /// Enables the multi select mode.
    /// </summary>
    public bool? MultiSelect { get; set; }

    /// <summary>
    /// The delimiter for joining the values to create the text of the dropdown in multi select mode.
    /// </summary>
    public string? MultiSelectDelimiter { get; set; }

    /// <summary>
    /// Removes the border from the root element.
    /// </summary>
    public bool? NoBorder { get; set; }

    /// <summary>
    /// The text to render in the callout when the current search matched none of the items. Default:
    /// <see cref="BitStrings.NoResultsFound"/>.
    /// </summary>
    public string? NoResultsText { get; set; }

    /// <summary>
    /// Stops the arrow keys at the ends of the item list instead of letting them wrap around from the
    /// last item to the first one and back, which suits a long list where the wrap is more likely to
    /// read as the focus having been lost than as a deliberate jump. The type-ahead still wraps, since
    /// it looks for the item that matches rather than for the one that comes next.
    /// It has no effect in virtualize mode, where the ends of the rendered window are not the ends of
    /// the list and the focus stops at them either way.
    /// </summary>
    public bool? NoWrapNavigation { get; set; }

    /// <summary>
    /// Opens the callout as soon as the dropdown receives the focus, so tabbing into it (or clicking
    /// any part of it) already shows the items without a further click or key press.
    /// </summary>
    public bool? OpenOnFocus { get; set; }

    /// <summary>
    /// The composite format of the overflow indicator that stands for the selected items beyond
    /// <see cref="MaxDisplayedItems"/> in the chips display, for example "+{0}".
    /// </summary>
    public string? OverflowTextFormat { get; set; }

    /// <summary>
    /// Determines how many additional items are rendered before and after the visible region.
    /// </summary>
    public int? OverscanCount { get; set; }

    /// <summary>
    /// The placeholder text of the dropdown.
    /// </summary>
    public string? Placeholder { get; set; }

    /// <summary>
    /// Prefix displayed before the BitDropdown contents. This is not included in the value.
    /// Ensure a descriptive label is present to assist screen readers, as the value does not include the prefix.
    /// </summary>
    public string? Prefix { get; set; }

    /// <summary>
    /// Disables automatic setting of the callout width and preserves its original width.
    /// </summary>
    public bool? PreserveCalloutWidth { get; set; }

    /// <summary>
    /// Makes the dropdown read-only.
    /// </summary>
    public bool? ReadOnly { get; set; }

    /// <summary>
    /// Makes the dropdown required.
    /// </summary>
    public bool? Required { get; set; }

    /// <summary>
    /// Enables calling the select events when the same item is selected in single select mode.
    /// </summary>
    public bool? Reselectable { get; set; }

    /// <summary>
    /// Enables the responsive mode of the component for small screens.
    /// </summary>
    public bool? Responsive { get; set; }

    /// <summary>
    /// The accessible name (and the tooltip) of the close button in the responsive mode callout.
    /// Default: <see cref="BitStrings.Close"/>.
    /// </summary>
    public string? ResponsiveCloseButtonAriaLabel { get; set; }

    /// <summary>
    /// The icon of the close button in the responsive mode callout.
    /// Takes precedence over <see cref="ResponsiveCloseIconName"/> when both are set.
    /// Use this property to render icons from external libraries like FontAwesome, Material Icons, or Bootstrap Icons.
    /// For built-in Fluent UI icons, use <see cref="ResponsiveCloseIconName"/> instead.
    /// </summary>
    public BitIconInfo? ResponsiveCloseIcon { get; set; }

    /// <summary>
    /// The icon name of the close button in the responsive mode callout from the Fluent UI icon set.
    /// For external icon libraries, use <see cref="ResponsiveCloseIcon"/> instead.
    /// </summary>
    public string? ResponsiveCloseIconName { get; set; }

    /// <summary>
    /// The accessible name of the SearchBox input. Default: <see cref="BitStrings.SearchText"/>.
    /// </summary>
    public string? SearchBoxAriaLabel { get; set; }

    /// <summary>
    /// The accessible name (and the tooltip) of the clear button of the SearchBox.
    /// Default: <see cref="BitStrings.ClearText"/>.
    /// </summary>
    public string? SearchBoxClearButtonAriaLabel { get; set; }

    /// <summary>
    /// The icon of the clear icon in the SearchBox.
    /// Takes precedence over <see cref="SearchBoxClearIconName"/> when both are set.
    /// Use this property to render icons from external libraries like FontAwesome, Material Icons, or Bootstrap Icons.
    /// For built-in Fluent UI icons, use <see cref="SearchBoxClearIconName"/> instead.
    /// </summary>
    public BitIconInfo? SearchBoxClearIcon { get; set; }

    /// <summary>
    /// The icon name of the clear icon in the SearchBox from the Fluent UI icon set.
    /// For external icon libraries, use <see cref="SearchBoxClearIcon"/> instead.
    /// </summary>
    public string? SearchBoxClearIconName { get; set; }

    /// <summary>
    /// The icon of the search icon in the SearchBox.
    /// Takes precedence over <see cref="SearchBoxIconName"/> when both are set.
    /// Use this property to render icons from external libraries like FontAwesome, Material Icons, or Bootstrap Icons.
    /// For built-in Fluent UI icons, use <see cref="SearchBoxIconName"/> instead.
    /// </summary>
    public BitIconInfo? SearchBoxIcon { get; set; }

    /// <summary>
    /// The icon name of the search icon in the SearchBox from the Fluent UI icon set.
    /// For external icon libraries, use <see cref="SearchBoxIcon"/> instead.
    /// </summary>
    public string? SearchBoxIconName { get; set; }

    /// <summary>
    /// The placeholder text of the SearchBox input.
    /// </summary>
    public string? SearchBoxPlaceholder { get; set; }

    /// <summary>
    /// Matches the search text against the item texts with the diacritics of both removed, so that
    /// "Jose" finds "José" and "Muller" finds "Müller". The item text itself is left untouched, and so
    /// is the part of it that <see cref="HighlightSearch"/> emphasizes. Ignored when a
    /// <c>SearchFunction</c> is provided, which does its own matching.
    /// </summary>
    public bool? SearchIgnoreDiacritics { get; set; }

    /// <summary>
    /// Determines how the text of an item is matched against the search text by the default
    /// (case-insensitive) search algorithm. Ignored when a <c>SearchFunction</c> is provided.
    /// </summary>
    public BitDropdownSearchMode? SearchMode { get; set; }

    /// <summary>
    /// The composite format of the message announced to screen readers with the number of items the
    /// current search produced, for example "{0} results available". Default:
    /// <see cref="BitStrings.SearchResultsFormat"/>, or <see cref="BitStrings.OneSearchResult"/> for a single one.
    /// </summary>
    public string? SearchResultsText { get; set; }

    /// <summary>
    /// The text of the select all item in multi select mode.
    /// </summary>
    public string? SelectAllText { get; set; }

    /// <summary>
    /// The composite format that replaces the joined item texts in the dropdown once more than
    /// <see cref="MaxDisplayedItems"/> items are selected, for example "{0} items selected".
    /// Default: <see cref="BitStrings.SelectedItemsFormat"/>.
    /// </summary>
    public string? SelectedItemsTextFormat { get; set; }

    /// <summary>
    /// Selects the text already in the ComboBox input whenever it takes the focus, so that typing
    /// replaces the term that is there instead of appending to it - which is what a field the user
    /// comes back to in order to search for something else needs. It has no effect outside of the
    /// ComboBox mode, and none while the input is empty, where there is nothing to select.
    /// </summary>
    public bool? SelectTextOnFocus { get; set; }

    /// <summary>
    /// Shows the clear button when an item is selected.
    /// </summary>
    public bool? ShowClearButton { get; set; }

    /// <summary>
    /// Shows the SearchBox element in the callout.
    /// It has no effect in the ComboBox mode, where the input of the dropdown itself is what the items
    /// are filtered by, and a second search field would only split the typing between two places.
    /// </summary>
    public bool? ShowSearchBox { get; set; }

    /// <summary>
    /// Shows the select all item in the callout in multi select mode.
    /// It has no effect when the items are provided by an ItemsProvider, since the items that are not
    /// loaded yet cannot be selected.
    /// </summary>
    public bool? ShowSelectAll { get; set; }

    /// <summary>
    /// Shows the messages the cascading EditContext holds for the bound field under the dropdown, where its
    /// ErrorMessage goes, so the fields of an <c>EditForm</c> need no <c>ValidationMessage</c> component beside them.
    /// </summary>
    public bool? ShowValidationMessage { get; set; }

    /// <summary>
    /// The size of the dropdown.
    /// </summary>
    public BitSize? Size { get; set; }

    /// <summary>
    /// Keeps the header of a group pinned to the top of the item list while its items are scrolled
    /// past, so a long grouped list never leaves the user looking at items whose group has scrolled
    /// out of view.
    /// </summary>
    public bool? StickyHeaders { get; set; }

    /// <summary>
    /// Custom CSS styles for different parts of the BitDropdown.
    /// </summary>
    public BitDropdownClassStyles? Styles { get; set; }

    /// <summary>
    /// Suffix displayed after the BitDropdown contents. This is not included in the value. 
    /// Ensure a descriptive label is present to assist screen readers, as the value does not include the suffix.
    /// </summary>
    public string? Suffix { get; set; }

    /// <summary>
    /// The throttle time in milliseconds for the search and combo box inputs (applied when Immediate is enabled).
    /// </summary>
    public int? ThrottleTime { get; set; }

    /// <summary>
    /// The title to show when the mouse hovers over the dropdown.
    /// </summary>
    public string? Title { get; set; }

    /// <summary>
    /// The characters that split the text typed (or pasted) into the multi select ComboBox input into
    /// separate terms, each committed as its own selection exactly as typing it and pressing Enter
    /// would: a term naming an existing item selects it, and with <see cref="Dynamic"/> enabled a term
    /// naming none adds a new item. This is what turns a pasted "a, b, c" into three selections
    /// instead of one literal term.
    /// </summary>
    public char[]? TokenSeparators { get; set; }

    /// <summary>
    /// Removes the default background color from the root element.
    /// </summary>
    public bool? Transparent { get; set; }

    /// <summary>
    /// Renders the dropdown with only a bottom border in place of the box around it, which is the
    /// variant that suits a dense form where a full box per field would be too much furniture.
    /// </summary>
    public bool? Underlined { get; set; }

    /// <summary>
    /// Enables virtualization to render only the visible items.
    /// </summary>
    public bool? Virtualize { get; set; }



    /// <summary>
    /// The same parameters on a params object of the given type arguments, which is what a dropdown of them reads.
    /// </summary>
    /// <remarks>
    /// An instance method, so that a trimmed app that creates no <see cref="BitDropdownParams"/> keeps neither its body nor
    /// the constructor it calls, and so none of the parameters of either class, for the dropdowns it renders.
    /// </remarks>
    internal BitDropdownParams<TItem, TValue> For<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TItem, TValue>() where TItem : class, new()
    {
        return new()
        {
            AriaDescription = AriaDescription,
            AriaLabel = AriaLabel,
            AutoClearSearch = AutoClearSearch,
            AutoFocus = AutoFocus,
            AutoFocusSearchBox = AutoFocusSearchBox,
            AutoId = AutoId,
            AutoSelectFirstMatch = AutoSelectFirstMatch,
            CaretDownIcon = CaretDownIcon,
            CaretDownIconName = CaretDownIconName,
            Chips = Chips,
            ChipsRemoveButtonAriaLabel = ChipsRemoveButtonAriaLabel,
            ChipsRemoveIcon = ChipsRemoveIcon,
            ChipsRemoveIconName = ChipsRemoveIconName,
            Class = Class,
            Classes = Classes,
            ClearButtonAriaLabel = ClearButtonAriaLabel,
            ClearButtonIcon = ClearButtonIcon,
            ClearButtonIconName = ClearButtonIconName,
            ClearOnEscape = ClearOnEscape,
            CloseOnSelect = CloseOnSelect,
            Color = Color,
            Combo = Combo,
            ComboBoxAddButtonAriaLabel = ComboBoxAddButtonAriaLabel,
            ComboBoxAddButtonIcon = ComboBoxAddButtonIcon,
            ComboBoxAddButtonIconName = ComboBoxAddButtonIconName,
            DebounceTime = DebounceTime,
            Description = Description,
            Dir = Dir,
            Disabled = Disabled,
            DropDirection = DropDirection,
            Dynamic = Dynamic,
            DynamicItemTextFormat = DynamicItemTextFormat,
            EmptyText = EmptyText,
            ErrorMessageAriaLabel = ErrorMessageAriaLabel,
            FitWidth = FitWidth,
            ForceAnimation = ForceAnimation,
            HideSelectedItems = HideSelectedItems,
            HighlightSearch = HighlightSearch,
            HtmlAttributes = HtmlAttributes,
            Id = Id,
            Immediate = Immediate,
            ItemCheckIcon = ItemCheckIcon,
            ItemCheckIconName = ItemCheckIconName,
            ItemSize = ItemSize,
            ItemsProviderDebounceTime = ItemsProviderDebounceTime,
            Label = Label,
            Loading = Loading,
            LoadingText = LoadingText,
            MaxDisplayedItems = MaxDisplayedItems,
            MaxHeight = MaxHeight,
            MaxSelectedItems = MaxSelectedItems,
            MaxSelectedItemsText = MaxSelectedItemsText,
            MinSearchLength = MinSearchLength,
            MinSearchLengthText = MinSearchLengthText,
            MultiSelect = MultiSelect,
            MultiSelectDelimiter = MultiSelectDelimiter,
            NoBorder = NoBorder,
            NoResultsText = NoResultsText,
            NoWrapNavigation = NoWrapNavigation,
            OpenOnFocus = OpenOnFocus,
            OverflowTextFormat = OverflowTextFormat,
            OverscanCount = OverscanCount,
            Placeholder = Placeholder,
            Prefix = Prefix,
            PreserveCalloutWidth = PreserveCalloutWidth,
            ReadOnly = ReadOnly,
            Required = Required,
            Reselectable = Reselectable,
            Responsive = Responsive,
            ResponsiveCloseButtonAriaLabel = ResponsiveCloseButtonAriaLabel,
            ResponsiveCloseIcon = ResponsiveCloseIcon,
            ResponsiveCloseIconName = ResponsiveCloseIconName,
            SearchBoxAriaLabel = SearchBoxAriaLabel,
            SearchBoxClearButtonAriaLabel = SearchBoxClearButtonAriaLabel,
            SearchBoxClearIcon = SearchBoxClearIcon,
            SearchBoxClearIconName = SearchBoxClearIconName,
            SearchBoxIcon = SearchBoxIcon,
            SearchBoxIconName = SearchBoxIconName,
            SearchBoxPlaceholder = SearchBoxPlaceholder,
            SearchIgnoreDiacritics = SearchIgnoreDiacritics,
            SearchMode = SearchMode,
            SearchResultsText = SearchResultsText,
            SelectAllText = SelectAllText,
            SelectedItemsTextFormat = SelectedItemsTextFormat,
            SelectTextOnFocus = SelectTextOnFocus,
            ShowClearButton = ShowClearButton,
            ShowSearchBox = ShowSearchBox,
            ShowSelectAll = ShowSelectAll,
            ShowValidationMessage = ShowValidationMessage,
            Size = Size,
            StickyHeaders = StickyHeaders,
            Style = Style,
            Styles = Styles,
            Suffix = Suffix,
            TabIndex = TabIndex,
            ThrottleTime = ThrottleTime,
            Title = Title,
            TokenSeparators = TokenSeparators,
            Transparent = Transparent,
            Underlined = Underlined,
            Virtualize = Virtualize,
            Visibility = Visibility,
        };
    }
}
