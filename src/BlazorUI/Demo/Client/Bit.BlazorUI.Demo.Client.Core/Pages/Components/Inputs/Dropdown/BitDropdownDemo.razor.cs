namespace Bit.BlazorUI.Demo.Client.Core.Pages.Components.Inputs.Dropdown;

public partial class BitDropdownDemo
{
    [CascadingParameter(Name = nameof(RenderForMcpClient))] public bool RenderForMcpClient { get; set; }

    private readonly List<ComponentParameter> componentParameters =
    [
        new()
        {
            Name = "AriaDescription",
            Type = "string?",
            DefaultValue = "null",
            Description = "Detailed description of the dropdown for the benefit of screen readers. It is rendered into a visually hidden element that the dropdown references through its aria-describedby attribute, which is what lets a field carry an instruction too long to show next to it. It is read after Description, so the two can be used together.",
        },
        new()
        {
            Name = "AutoClearSearch",
            Type = "bool",
            DefaultValue = "false",
            Description = "Clears the typed search text after each selection in the multi select ComboBox mode, so the next item is picked from the full list instead of from the previous filter.",
        },
        new()
        {
            Name = "AutoFocus",
            Type = "bool",
            DefaultValue = "false",
            Description = "Gives the focus to the dropdown as soon as it is rendered.",
        },
        new()
        {
            Name = "AutoFocusSearchBox",
            Type = "bool",
            DefaultValue = "false",
            Description = "Enables auto-focusing of the SearchBox input when the callout is open.",
        },
        new()
        {
            Name = "AutoSelectFirstMatch",
            Type = "bool",
            DefaultValue = "false",
            Description = "Makes Enter in the ComboBox mode pick the first item the typed text matches when no item matches it exactly, which is what an autocomplete does: typing \"app\" and pressing Enter then selects \"Apple\" instead of doing nothing. It takes precedence over Dynamic, so a term that matches an existing item selects that item rather than creating a new one out of it.",
        },
        new()
        {
            Name = "CalloutFooterTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "Custom template to render as a footer in the callout.",
        },
        new()
        {
            Name = "CalloutHeaderTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "Custom template to render as a header in the callout.",
        },
        new()
        {
            Name = "CaretDownIcon",
            Type = "BitIconInfo?",
            DefaultValue = "null",
            Description = "The icon of the chevron down element. Takes precedence over CaretDownIconName when both are set. Use for external icon libraries (e.g. BitIconInfo.Fa(\"solid chevron-down\"), BitIconInfo.Bi(\"chevron-down\"), BitIconInfo.Css(\"my-class\")).",
            LinkType = LinkType.Link,
            Href = "#bit-icon-info",
        },
        new()
        {
            Name = "CaretDownIconName",
            Type = "string?",
            DefaultValue = "null",
            Description = "The icon name of the chevron down element of the dropdown from the Fluent UI icon set.",
        },
        new()
        {
            Name = "CaretDownTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "The custom template for the chevron down element of the dropdown.",
        },
        new()
        {
            Name = "ChildContent",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "The content of the Dropdown, a list of BitDropdownOption components.",
        },
        new()
        {
            Name = "Chips",
            Type = "bool",
            DefaultValue = "false",
            Description = "Shows the selected items like chips in the BitDropdown.",
        },
        new()
        {
            Name = "ChipsRemoveButtonAriaLabel",
            Type = "string?",
            DefaultValue = "null",
            Description = "The composite format of the accessible name of the remove button of a chip, which receives the text of the item the chip stands for, for example \"Remove {0}\". Default: BitStrings.RemoveFormat (\"Remove {0}\").",
        },
        new()
        {
            Name = "ChipsRemoveIcon",
            Type = "BitIconInfo?",
            DefaultValue = "null",
            Description = "The icon of the remove button in the chips display. Takes precedence over ChipsRemoveIconName when both are set.",
            LinkType = LinkType.Link,
            Href = "#bit-icon-info",
        },
        new()
        {
            Name = "ChipsRemoveIconName",
            Type = "string?",
            DefaultValue = "null",
            Description = "The icon name of the remove button in the chips display from the Fluent UI icon set.",
        },
        new()
        {
            Name = "ChipTemplate",
            Type = "RenderFragment<TItem>?",
            DefaultValue = "null",
            Description = "The custom template for the content of a chip in the chips display, which receives the item the chip stands for. It replaces the text of the chip only; the remove button is still rendered after it.",
        },
        new()
        {
            Name = "Classes",
            Type = "BitDropdownClassStyles?",
            DefaultValue = "null",
            Description = "Custom CSS classes for different parts of the BitDropdown.",
            LinkType = LinkType.Link,
            Href = "#class-styles"
        },
        new()
        {
            Name = "ClearButtonAriaLabel",
            Type = "string?",
            DefaultValue = "null",
            Description = "The accessible name (and the tooltip) of the clear button of the dropdown. Default: BitStrings.ClearSelection (\"Clear selection\").",
        },
        new()
        {
            Name = "ClearButtonIcon",
            Type = "BitIconInfo?",
            DefaultValue = "null",
            Description = "The icon of the clear button of the dropdown. Takes precedence over ClearButtonIconName when both are set.",
            LinkType = LinkType.Link,
            Href = "#bit-icon-info",
        },
        new()
        {
            Name = "ClearButtonIconName",
            Type = "string?",
            DefaultValue = "null",
            Description = "The icon name of the clear button of the dropdown from the Fluent UI icon set.",
        },
        new()
        {
            Name = "ClearOnEscape",
            Type = "bool",
            DefaultValue = "false",
            Description = "Makes the Escape key take back the whole selection once there is nothing left for it to dismiss: the first press closes the callout (and, in the ComboBox mode, drops the text that was typed into it), and only a press with the callout already closed and nothing typed clears what is selected. It reports itself through OnClear exactly as the clear button does, and it is refused in the same places that button is - a read-only dropdown, a one-way binding. Each of those presses is the dropdown's alone, so a Dialog, a Modal, a Panel or an Overlay around it closes on the next one.",
        },
        new()
        {
            Name = "CloseOnSelect",
            Type = "bool?",
            DefaultValue = "null",
            Description = "Determines whether picking an item in the callout closes it. It defaults to the behavior each mode expects: a single select dropdown closes, because the pick is the whole interaction, while a multi select one stays open so the next item can be picked right away. Set it explicitly to keep a single select callout open (a long list the user keeps trying options from) or to close a multi select one after every pick.",
        },
        new()
        {
            Name = "Color",
            Type = "BitColor?",
            DefaultValue = "null",
            Description = "The general color of the dropdown. An explicit value wins over the --bit-Dropdown-* accent, focus and header color variables, in the field and in the callout alike; left unset, the dropdown is primary unless they say otherwise.",
            LinkType = LinkType.Link,
            Href = "#color-enum",
        },
        new()
        {
            Name = "Combo",
            Type = "bool",
            DefaultValue = "false",
            Description = "Activates the ComboBox feature in BitDropDown component.",
        },
        new()
        {
            Name = "ComboBoxAddButtonAriaLabel",
            Type = "string?",
            DefaultValue = "null",
            Description = "The accessible name (and the tooltip) of the add button in the responsive ComboBox mode. Default: BitStrings.Add (\"Add\").",
        },
        new()
        {
            Name = "ComboBoxAddButtonIcon",
            Type = "BitIconInfo?",
            DefaultValue = "null",
            Description = "The icon of the add button in the responsive ComboBox mode. Takes precedence over ComboBoxAddButtonIconName when both are set.",
            LinkType = LinkType.Link,
            Href = "#bit-icon-info",
        },
        new()
        {
            Name = "ComboBoxAddButtonIconName",
            Type = "string?",
            DefaultValue = "null",
            Description = "The icon name of the add button in the responsive ComboBox mode from the Fluent UI icon set.",
        },
        new()
        {
            Name = "DebounceTime",
            Type = "int",
            DefaultValue = "0",
            Description = "The debounce time in milliseconds for the search and combo box inputs (applied when Immediate is enabled).",
        },
        new()
        {
            Name = "DefaultValues",
            Type = "IEnumerable<TValue?>?",
            DefaultValue = "null",
            Description = "The default values that will be initially used to set selected items in multi select mode if the Values parameter is not set.",
        },
        new()
        {
            Name = "Description",
            Type = "string?",
            DefaultValue = "null",
            Description = "The description rendered below the dropdown, which is also tied to it as its accessible description through aria-describedby.",
        },
        new()
        {
            Name = "DescriptionTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "The custom template for the description of the dropdown, which replaces Description and is tied to the dropdown in the same way.",
        },
        new()
        {
            Name = "DropDirection",
            Type = "BitDropDirection",
            DefaultValue = "BitDropDirection.TopAndBottom",
            Description = "Determines the allowed drop directions of the callout.",
            LinkType = LinkType.Link,
            Href = "#drop-direction-enum",
        },
        new()
        {
            Name = "Dynamic",
            Type = "bool",
            DefaultValue = "false",
            Description = "It is allowed to add a new item in the ComboBox mode. While the typed text names no item the list offers to create one out of it. Leaving the input with Tab or with a click outside keeps the typed text the way Enter does; anything else that closes the list (Escape, a scroll of the page, the close button or the swipe of the responsive panel) drops it.",
        },
        new()
        {
            Name = "DynamicItemTemplate",
            Type = "RenderFragment<string>?",
            DefaultValue = "null",
            Description = "The custom template for the row the callout offers to create a new item with in the Dynamic ComboBox mode, which receives the text the item would be created from.",
        },
        new()
        {
            Name = "DynamicItemTextFormat",
            Type = "string?",
            DefaultValue = "null",
            Description = "The composite format of the row the callout offers to create a new item with in the Dynamic ComboBox mode, which receives the text the item would be created from. Default: BitStrings.AddItemFormat (\"Add \\\"{0}\\\"\").",
        },
        new()
        {
            Name = "DynamicValueGenerator",
            Type = "Func<TItem?, TValue>?",
            DefaultValue = "null",
            Description = "The function for generating value in a custom item when a new item is on added Dynamic ComboBox mode. A built-in item of another T than TValue takes the value as its own T, and one that cannot hold it is not added: a BitDropdownItem<Guid> of a dropdown of Guid? has no null to hold, so without this function no such item is offered, and one it returns null for is not added.",
        },
        new()
        {
            Name = "EmptyTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "The custom template to render in the callout when there is no item at all, which takes the place of EmptyText.",
        },
        new()
        {
            Name = "EmptyText",
            Type = "string?",
            DefaultValue = "null",
            Description = "The text to render in the callout when there is no item at all. Default: BitStrings.NoItemsFound (\"No items found\").",
        },
        new()
        {
            Name = "ErrorMessage",
            Type = "string?",
            DefaultValue = "null",
            Description = "The message shown under the dropdown when the selection was rejected, which is what turns a red frame into something the user can act on. Setting it marks the dropdown invalid on its own - the same look and the same aria-invalid attribute Invalid gives it - and the message is referenced by the dropdown through its aria-describedby attribute and announced by its live region, so it reaches a screen reader the moment it shows up rather than only on the next focus. A dropdown inside an EditForm already gets its messages from the cascading EditContext through the ValidationMessage component.",
        },
        new()
        {
            Name = "ErrorMessageAriaLabel",
            Type = "string?",
            DefaultValue = "null",
            Description = "The text a screen reader is given for a rejection that has no text of its own: an ErrorMessageTemplate, which is free to render anything at all, or the forced Invalid state. It is announced through the live region the moment the rejection shows up - in place of the default \"Invalid input\" for a template, and only when it is set for the forced state - and the dropdown references it through aria-describedby, so the same reason is read out on every later focus too. A plain ErrorMessage is its own text and never uses it. Give it the reason the template shows, in the language of the page: a template switching to another reason is only announced again when this text switches along with it. Cascaded through BitParams it reaches every dropdown under it, so set it there only as a generic replacement for \"Invalid input\".",
        },
        new()
        {
            Name = "ErrorMessageTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "The custom content of the error message, which replaces the plain ErrorMessage text and marks the dropdown invalid in the same way. It replaces the message for a screen reader as well: a template is free to render anything at all, so the live region announces ErrorMessageAriaLabel for it, or a bare \"Invalid input\" when that is not set.",
        },
        new()
        {
            Name = "ExistsSelectedItemFunction",
            Type = "Func<ICollection<TItem>, string, bool>?",
            DefaultValue = "null",
            Description = "Decides whether the text committed in the ComboBox mode already stands for one of the selected items, in place of the default comparison of that text with the item texts, ignoring case. It receives the selected items and the committed text, and returning true stops the commit, so the same item cannot be selected (or created) twice under a name your data considers equivalent.",
        },
        new()
        {
            Name = "FindItemFunction",
            Type = "Func<ICollection<TItem>, string, TItem?>?",
            DefaultValue = "null",
            Description = "Finds the item the text committed in the ComboBox mode stands for, in place of the default comparison of that text with the item texts, ignoring case. It receives the items and the committed text; the item it returns gets selected, and only when it returns none does AutoSelectFirstMatch and then Dynamic get their turn.",
        },
        new()
        {
            Name = "FitWidth",
            Type = "bool",
            DefaultValue = "false",
            Description = "Enables fit-content value for the width of the root element.",
        },
        new()
        {
            Name = "HeaderTemplate",
            Type = "RenderFragment<TItem>?",
            DefaultValue = "null",
            Description = "The custom template for rendering the header items of the dropdown.",
        },
        new()
        {
            Name = "HideSelectedItems",
            Type = "bool",
            DefaultValue = "false",
            Description = "Removes the already selected items from the callout, which suits a multi select dropdown whose selection is visible as chips and whose list is therefore only about what is left to pick. A group header left naming nothing, and a divider left without items on one of its sides, are removed along with them. It has no effect when the items come from an ItemsProvider, which hands over the window it was asked for and is the only place that can leave the selected items out of it.",
        },
        new()
        {
            Name = "HighlightSearch",
            Type = "bool",
            DefaultValue = "false",
            Description = "Highlights the part of the item text that matched the current search text in the callout. Only applies to the default item rendering, not to a custom ItemTemplate. The highlighted part is found by the built-in algorithm (SearchMode and SearchIgnoreDiacritics), so a custom SearchFunction that matches by some other rule can produce items with nothing to highlight.",
        },
        new()
        {
            Name = "Immediate",
            Type = "bool",
            DefaultValue = "false",
            Description = "Searches the items as the user types in the search box (based on the 'oninput' HTML event) instead of waiting for the search box to be committed. The ComboBox input always searches as it is typed, so there it only decides whether DebounceTime and ThrottleTime apply.",
        },
        new()
        {
            Name = "InitialSelectedItems",
            Type = "IEnumerable<TItem>?",
            DefaultValue = "null",
            Description = "The initial items that will be used to set selected items when using an ItemProvider.",
        },
        new()
        {
            Name = "Invalid",
            Type = "bool",
            DefaultValue = "false",
            Description = "Marks the dropdown as invalid without an EditContext having said so, which is what a rejection the app decided on its own (a server response, a rule spanning two fields) needs. It gives the dropdown the same look and the same aria-invalid attribute an invalid bound value does. Setting ErrorMessage implies it. It says nothing more to a screen reader unless ErrorMessageAriaLabel gives it a reason to announce.",
        },
        new()
        {
            Name = "IsOpen",
            Type = "bool",
            DefaultValue = "false",
            Description = "Determines the opening state of the callout. (two-way bound)",
        },
        new()
        {
            Name = "ItemCheckIcon",
            Type = "BitIconInfo?",
            DefaultValue = "null",
            Description = "The icon of the check mark in the multi-select items. Takes precedence over ItemCheckIconName when both are set.",
            LinkType = LinkType.Link,
            Href = "#bit-icon-info",
        },
        new()
        {
            Name = "ItemCheckIconName",
            Type = "string?",
            DefaultValue = "null",
            Description = "The icon name of the check mark in the multi-select items from the Fluent UI icon set.",
        },
        new()
        {
            Name = "Items",
            Type = "ICollection<TItem>?",
            DefaultValue = "null",
            Description = "The list of items to display in the callout. The values of built-in items of another T than TValue are read as TValue when they are one or convert to one, like those of BitDropdownItem<Guid> items in a dropdown of Guid?, unless NameSelectors say how the items are read.",
            LinkType = LinkType.Link,
            Href = "#dropdown-item"
        },
        new()
        {
            Name = "ItemSize",
            Type = "int",
            DefaultValue = "35",
            Description = "The height of each item in pixels for virtualization.",
        },
        new()
        {
            Name = "ItemsProvider",
            Type = "BitDropdownItemsProvider<TItem>?",
            DefaultValue = "null",
            Description = "The function providing items to the list for virtualization. It loads the items on demand, in the windows the user actually scrolls to, and receives the current search text so the filtering happens at the source instead of over an already loaded list. It requires Virtualize to be enabled, which is what requests the windows.",
        },
        new()
        {
            Name = "ItemsProviderDebounceTime",
            Type = "int",
            DefaultValue = "100",
            Description = "The delay in milliseconds before an ItemsProvider request is issued, which collapses the bursts of requests produced by fast scrolling and typing into a single one.",
        },
        new()
        {
            Name = "ItemTemplate",
            Type = "RenderFragment<TItem>?",
            DefaultValue = "null",
            Description = "The custom template for rendering the items of the dropdown.",
        },
        new()
        {
            Name = "Label",
            Type = "string?",
            DefaultValue = "null",
            Description = "The text of the label element of the dropdown.",
        },
        new()
        {
            Name = "LabelTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "The custom template for the label of the dropdown.",
        },
        new()
        {
            Name = "Loading",
            Type = "bool",
            DefaultValue = "false",
            Description = "Shows a loading indicator in the callout (and in place of the caret down element) while the items are being fetched. The dropdown stays interactive, so the user can still open the callout and see the loading state.",
        },
        new()
        {
            Name = "LoadingTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "The custom template to render in the callout in place of the items while Loading is enabled.",
        },
        new()
        {
            Name = "LoadingText",
            Type = "string?",
            DefaultValue = "null",
            Description = "The text to render in the callout in place of the items while Loading is enabled. Default: BitStrings.LoadingText (\"Loading...\").",
        },
        new()
        {
            Name = "MaxDisplayedItems",
            Type = "int?",
            DefaultValue = "null",
            Description = "The maximum number of selected items rendered in the dropdown itself. Beyond it, the chips display collapses the extra ones into an overflow indicator and the text display switches to a summary. Zero or null renders every selected item.",
        },
        new()
        {
            Name = "MaxHeight",
            Type = "int?",
            DefaultValue = "null",
            Description = "The maximum height of the scrollable item list of the callout in pixels. It is applied on top of the space the viewport leaves, so it can only ever make the list shorter. A value that is not greater than zero (and null) leaves the viewport alone to decide.",
        },
        new()
        {
            Name = "MaxSelectedItems",
            Type = "int?",
            DefaultValue = "null",
            Description = "The maximum number of items that can be selected in multi select mode. A value that is not greater than zero (and null) means no limit.",
        },
        new()
        {
            Name = "MaxSelectedItemsText",
            Type = "string?",
            DefaultValue = "null",
            Description = "The composite format of the message announced to screen readers once MaxSelectedItems is reached, which receives that limit, for example \"Maximum of {0} items selected\". Default: BitStrings.MaxSelectedItemsFormat.",
        },
        new()
        {
            Name = "MinSearchLength",
            Type = "int",
            DefaultValue = "0",
            Description = "The number of characters the search text must reach before the items get filtered. While the search text is shorter, the full list is shown and no search is performed.",
        },
        new()
        {
            Name = "MinSearchLengthText",
            Type = "string?",
            DefaultValue = "null",
            Description = "The composite format of the hint the callout shows while the typed text is still shorter than MinSearchLength, which receives the number of characters that are still missing, for example \"Type {0} more characters to search\". It is what tells the user that the list they are looking at is the full one rather than the result of what they typed, and it is announced to screen readers as well. The hint is not shown at all while nothing has been typed, where the full list needs no explaining. Default: BitStrings.MinSearchLengthFormat, or BitStrings.OneMoreCharacterToSearch when a single character is missing.",
        },
        new()
        {
            Name = "MultiSelect",
            Type = "bool",
            DefaultValue = "false",
            Description = "Enables the multi select mode.",
        },
        new()
        {
            Name = "MultiSelectDelimiter",
            Type = "string",
            DefaultValue = ", ",
            Description = "The delimiter for joining the values to create the text of the dropdown in multi select mode.",
        },
        new()
        {
            Name = "Name",
            Type = "string?",
            DefaultValue = "null",
            Description = "The name of the hidden native select element that mirrors the selection, so the value takes part in a plain HTML form post. It is intended for use with forms and is not displayed in the UI.",
        },
        new()
        {
            Name = "NameSelectors",
            Type = "BitDropdownNameSelectors<TItem, TValue>?",
            DefaultValue = "null",
            Description = "Names and selectors of the custom input type properties.",
            LinkType = LinkType.Link,
            Href = "#name-selectors"
        },
        new()
        {
            Name = "NoBorder",
            Type = "bool",
            DefaultValue = "false",
            Description = "Removes the border from the root element.",
        },
        new()
        {
            Name = "NoResultsTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "The custom template to render in the callout when the current search matched none of the items, which takes the place of NoResultsText.",
        },
        new()
        {
            Name = "NoResultsText",
            Type = "string?",
            DefaultValue = "null",
            Description = "The text to render in the callout when the current search matched none of the items. Default: BitStrings.NoResultsFound (\"No results found\").",
        },
        new()
        {
            Name = "NoWrapNavigation",
            Type = "bool",
            DefaultValue = "false",
            Description = "Stops the arrow keys at the ends of the item list instead of letting them wrap around from the last item to the first one and back, which suits a long list where the wrap is more likely to read as the focus having been lost than as a deliberate jump. The type-ahead still wraps, since it looks for the item that matches rather than for the one that comes next. It has no effect in virtualize mode, where the ends of the rendered window are not the ends of the list and the focus stops at them either way.",
        },
        new()
        {
            Name = "OnClear",
            Type = "EventCallback",
            Description = "The callback that is called when the selection gets cleared, either by the clear button or by the Escape key when ClearOnEscape is enabled.",
        },
        new()
        {
            Name = "OnClick",
            Type = "EventCallback<MouseEventArgs>",
            Description = "The click callback for the dropdown.",
        },
        new()
        {
            Name = "OnClose",
            Type = "EventCallback",
            Description = "The callback that is called when the callout gets closed.",
        },
        new()
        {
            Name = "OnDeselectItem",
            Type = "EventCallback<TItem>",
            Description = "The callback that is called when a selected item gets unselected in multi select mode, by picking it again in the callout, by removing its chip, or through the UnselectItem method. Clearing the whole selection reports itself through OnClear instead.",
        },
        new()
        {
            Name = "OnDynamicAdd",
            Type = "EventCallback<TItem>",
            Description = "The callback that is called when a new item is on added Dynamic ComboBox mode.",
        },
        new()
        {
            Name = "OnFocusIn",
            Type = "EventCallback<FocusEventArgs>",
            Description = "The callback that is called when the dropdown (or any element inside it, like the ComboBox input) receives the focus.",
        },
        new()
        {
            Name = "OnFocusOut",
            Type = "EventCallback<FocusEventArgs>",
            Description = "The callback that is called when the dropdown (or any element inside it, like the ComboBox input) loses the focus. The callout is rendered outside the dropdown so that it can escape any clipping ancestor, so moving the focus into it (with the arrow keys, or by clicking the search box) counts as leaving the dropdown here.",
        },
        new()
        {
            Name = "OnOpen",
            Type = "EventCallback",
            Description = "The callback that is called when the callout gets opened.",
        },
        new()
        {
            Name = "OnSearch",
            Type = "EventCallback<string?>",
            Description = "The callback that is called when the search text of the search box or combo box input changes, with the term the items are getting filtered by.",
        },
        new()
        {
            Name = "OnSelectItem",
            Type = "EventCallback<TItem>",
            Description = "The callback that is called when an item gets picked in the callout. In multi select mode it reports every pick, including the one that unselects an already selected item; use OnDeselectItem to be told only about those.",
        },
        new()
        {
            Name = "OnValuesChange",
            Type = "EventCallback<IEnumerable<TValue?>>",
            Description = "The callback that is called when the selected items change.",
        },
        new()
        {
            Name = "OpenOnFocus",
            Type = "bool",
            DefaultValue = "false",
            Description = "Opens the callout as soon as the dropdown receives the focus, so tabbing into it (or clicking any part of it) already shows the items without a further click or key press.",
        },
        new()
        {
            Name = "Options",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "Alias of ChildContent.",
        },
        new()
        {
            Name = "OverflowTextFormat",
            Type = "string?",
            DefaultValue = "null",
            Description = "The composite format of the overflow indicator that stands for the selected items beyond MaxDisplayedItems in the chips display, for example \"+{0}\".",
        },
        new()
        {
            Name = "OverscanCount",
            Type = "int",
            DefaultValue = "3",
            Description = "Determines how many additional items are rendered before and after the visible region.",
        },
        new()
        {
            Name = "Placeholder",
            Type = "string?",
            DefaultValue = "null",
            Description = "The placeholder text of the dropdown.",
        },
        new()
        {
            Name = "PlaceholderTemplate",
            Type = "RenderFragment<BitDropdown<TItem, TValue>>?",
            DefaultValue = "null",
            Description = "The custom template for the placeholder of the dropdown.",
        },
        new()
        {
            Name = "Prefix",
            Type = "string?",
            DefaultValue = "null",
            Description = "Prefix displayed before the dropdown contents. This is not included in the value. \r\n Ensure a descriptive label is present to assist screen readers, as the value does not include the prefix.",
        },
        new()
        {
            Name = "PrefixTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "Shows the custom prefix for dropdown.",
        },
        new()
        {
            Name = "PreserveCalloutWidth",
            Type = "bool",
            DefaultValue = "false",
            Description = "Disables automatic setting of the callout width and preserves its original width.",
        },
        new()
        {
            Name = "Reselectable",
            Type = "bool",
            DefaultValue = "false",
            Description = "Enables calling the select events when the same item is selected in single select mode.",
        },
        new()
        {
            Name = "Responsive",
            Type = "bool",
            DefaultValue = "false",
            Description = "Enables the responsive mode of the component for small screens.",
        },
        new()
        {
            Name = "ResponsiveCloseButtonAriaLabel",
            Type = "string?",
            DefaultValue = "null",
            Description = "The accessible name (and the tooltip) of the close button in the responsive mode callout. Default: BitStrings.Close (\"Close\").",
        },
        new()
        {
            Name = "ResponsiveCloseIcon",
            Type = "BitIconInfo?",
            DefaultValue = "null",
            Description = "The icon of the close button in the responsive mode callout. Takes precedence over ResponsiveCloseIconName when both are set.",
            LinkType = LinkType.Link,
            Href = "#bit-icon-info",
        },
        new()
        {
            Name = "ResponsiveCloseIconName",
            Type = "string?",
            DefaultValue = "null",
            Description = "The icon name of the close button in the responsive mode callout from the Fluent UI icon set.",
        },
        new()
        {
            Name = "SearchBoxAriaLabel",
            Type = "string?",
            DefaultValue = "null",
            Description = "The accessible name of the SearchBox input. Default: BitStrings.SearchText (\"Search text\").",
        },
        new()
        {
            Name = "SearchBoxClearButtonAriaLabel",
            Type = "string?",
            DefaultValue = "null",
            Description = "The accessible name (and the tooltip) of the clear button of the SearchBox. Default: BitStrings.ClearText (\"Clear text\").",
        },
        new()
        {
            Name = "SearchBoxClearIcon",
            Type = "BitIconInfo?",
            DefaultValue = "null",
            Description = "The icon of the clear icon in the SearchBox. Takes precedence over SearchBoxClearIconName when both are set.",
            LinkType = LinkType.Link,
            Href = "#bit-icon-info",
        },
        new()
        {
            Name = "SearchBoxClearIconName",
            Type = "string?",
            DefaultValue = "null",
            Description = "The icon name of the clear icon in the SearchBox from the Fluent UI icon set.",
        },
        new()
        {
            Name = "SearchBoxIcon",
            Type = "BitIconInfo?",
            DefaultValue = "null",
            Description = "The icon of the search icon in the SearchBox. Takes precedence over SearchBoxIconName when both are set.",
            LinkType = LinkType.Link,
            Href = "#bit-icon-info",
        },
        new()
        {
            Name = "SearchBoxIconName",
            Type = "string?",
            DefaultValue = "null",
            Description = "The icon name of the search icon in the SearchBox from the Fluent UI icon set.",
        },
        new()
        {
            Name = "SearchBoxPlaceholder",
            Type = "string?",
            DefaultValue = "null",
            Description = "The placeholder text of the SearchBox input.",
        },
        new()
        {
            Name = "SearchFunction",
            Type = "Func<ICollection<TItem>, string, ICollection<TItem>>?",
            DefaultValue = "null",
            Description = "Custom search function to be used in place of the default search algorithm. Takes precedence over SearchMode, which only configures the default algorithm.",
        },
        new()
        {
            Name = "SearchIgnoreDiacritics",
            Type = "bool",
            DefaultValue = "false",
            Description = "Matches the search text against the item texts with the diacritics of both removed, so that \"Jose\" finds \"José\" and \"Muller\" finds \"Müller\". The item text itself is left untouched, and so is the part of it that HighlightSearch emphasizes. Ignored when a SearchFunction is provided, which does its own matching.",
        },
        new()
        {
            Name = "SearchMode",
            Type = "BitDropdownSearchMode",
            DefaultValue = "BitDropdownSearchMode.Contains",
            Description = "Determines how the text of an item is matched against the search text by the default (case-insensitive) search algorithm. Ignored when a SearchFunction is provided.",
            LinkType = LinkType.Link,
            Href = "#search-mode-enum",
        },
        new()
        {
            Name = "SearchResultsText",
            Type = "string?",
            DefaultValue = "null",
            Description = "The composite format of the message announced to screen readers with the number of items the current search produced, for example \"{0} results available\". Default: BitStrings.SearchResultsFormat, or BitStrings.OneSearchResult for a single one.",
        },
        new()
        {
            Name = "SelectAllText",
            Type = "string?",
            DefaultValue = "null",
            Description = "The text of the select all item in multi select mode.",
        },
        new()
        {
            Name = "SelectedItemsTextFormat",
            Type = "string?",
            DefaultValue = "null",
            Description = "The composite format that replaces the joined item texts in the dropdown once more than MaxDisplayedItems items are selected. Default: BitStrings.SelectedItemsFormat (\"{0} items selected\").",
        },
        new()
        {
            Name = "SelectTextOnFocus",
            Type = "bool",
            DefaultValue = "false",
            Description = "Selects the text already in the ComboBox input whenever it takes the focus, so that typing replaces the term that is there instead of appending to it - which is what a field the user comes back to in order to search for something else needs. It has no effect outside of the ComboBox mode, and none while the input is empty, where there is nothing to select.",
        },
        new()
        {
            Name = "ShowClearButton",
            Type = "bool",
            DefaultValue = "false",
            Description = "Shows the clear button when an item is selected.",
        },
        new()
        {
            Name = "ShowSearchBox",
            Type = "bool",
            DefaultValue = "false",
            Description = "Shows the SearchBox element in the callout.",
        },
        new()
        {
            Name = "ShowSelectAll",
            Type = "bool",
            DefaultValue = "false",
            Description = "Shows the select all item in the callout in multi select mode. It has no effect when the items are provided by an ItemsProvider, since the items that are not loaded yet cannot be selected.",
        },
        new()
        {
            Name = "ShowValidationMessage",
            Type = "bool",
            DefaultValue = "false",
            Description = "Shows the messages the cascading EditContext holds for the bound field (Value, or Values in the multi select mode) under the dropdown, where ErrorMessage goes, so an EditForm needs no ValidationMessage component beside it. The dropdown references them through aria-describedby, so they are read out when it takes the focus; they are not announced as they appear, since a submit validates every field at once. An ErrorMessage or ErrorMessageTemplate of the app's own wins the place while it is set.",
        },
        new()
        {
            Name = "Size",
            Type = "BitSize?",
            DefaultValue = "null",
            Description = "The size of the dropdown. An explicit value wins over the --bit-Dropdown-* size variables, in the field and in the callout alike; left unset, the dropdown is medium unless they say otherwise.",
            LinkType = LinkType.Link,
            Href = "#size-enum",
        },
        new()
        {
            Name = "StickyHeaders",
            Type = "bool",
            DefaultValue = "false",
            Description = "Keeps the header of a group pinned to the top of the item list while its items are scrolled past, so a long grouped list never leaves the user looking at items whose group has scrolled out of view.",
        },
        new()
        {
            Name = "Styles",
            Type = "BitDropdownClassStyles?",
            DefaultValue = "null",
            Description = "Custom CSS styles for different parts of the BitDropdown.",
            LinkType = LinkType.Link,
            Href = "#class-styles"
        },
        new()
        {
            Name = "Suffix",
            Type = "string?",
            DefaultValue = "null",
            Description = "Suffix displayed after the dropdown contents. This is not included in the value. \r\n Ensure a descriptive label is present to assist screen readers, as the value does not include the suffix.",
        },
        new()
        {
            Name = "SuffixTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "Shows the custom suffix for dropdown.",
        },
        new()
        {
            Name = "TextTemplate",
            Type = "RenderFragment<BitDropdown<TItem, TValue>>?",
            DefaultValue = "null",
            Description = "The custom template for the text of the dropdown, which replaces the selection it shows once something is selected. It has no effect with Chips enabled, where the selection is drawn as one chip per item and ChipTemplate is what renders each of them.",
        },
        new()
        {
            Name = "ThrottleTime",
            Type = "int",
            DefaultValue = "0",
            Description = "The throttle time in milliseconds for the search and combo box inputs (applied when Immediate is enabled).",
        },
        new()
        {
            Name = "Title",
            Type = "string?",
            DefaultValue = "null",
            Description = "The title to show when the mouse hovers over the dropdown.",
        },
        new()
        {
            Name = "TokenSeparators",
            Type = "char[]?",
            DefaultValue = "null",
            Description = "The characters that split the text typed (or pasted) into the multi select ComboBox input into separate terms, each committed as its own selection exactly as typing it and pressing Enter would: a term naming an existing item selects it, and with Dynamic enabled a term naming none adds a new item.",
        },
        new()
        {
            Name = "Transparent",
            Type = "bool",
            DefaultValue = "false",
            Description = "Removes the default background color from the root element. When true, it wins over --bit-Dropdown-background.",
        },
        new()
        {
            Name = "Underlined",
            Type = "bool",
            DefaultValue = "false",
            Description = "Renders the dropdown with only a bottom border in place of the box around it.",
        },
        new()
        {
            Name = "ValueComparer",
            Type = "IEqualityComparer<TValue>?",
            DefaultValue = "null",
            Description = "Decides whether two values stand for the same selection, in place of the default equality of TValue. It governs every value comparison the component makes: which item a value selects, which selected item a chip removes, and whether a typed term is already selected.",
        },
        new()
        {
            Name = "Values",
            Type = "IEnumerable<TValue?>?",
            DefaultValue = "null",
            Description = "The values of the selected items in multi select mode. (two-way bound)",
        },
        new()
        {
            Name = "Virtualize",
            Type = "bool",
            DefaultValue = "false",
            Description = "Enables virtualization to render only the visible items.",
        },
        new()
        {
            Name = "VirtualizePlaceholder",
            Type = "RenderFragment<PlaceholderContext>?",
            DefaultValue = "null",
            Description = "The template for items that have not yet been rendered in virtualization mode.",
        }
    ];
    private readonly List<ComponentSubClass> componentSubClasses =
    [
        new()
        {
            Id = "dropdown-item",
            Title = "BitDropdownItem<TValue>",
            Parameters =
            [
               new()
               {
                   Name = "AriaLabel",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "The aria label attribute for the dropdown item."
               },
               new()
               {
                   Name = "Class",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS class for the dropdown item."
               },
               new()
               {
                   Name = "Id",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "The id for the dropdown item."
               },
               new()
               {
                   Name = "Icon",
                   Type = "BitIconInfo?",
                   DefaultValue = "null",
                   Description = "The icon to display using custom CSS classes for external icon libraries. Takes precedence over IconName when both are set.",
                   LinkType = LinkType.Link,
                   Href = "#bit-icon-info",
               },
               new()
               {
                   Name = "IconName",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "The icon name from the Fluent UI icon set. For external icon libraries, use Icon instead."
               },
               new()
               {
                   Name = "Data",
                   Type = "object?",
                   DefaultValue = "null",
                   Description = "The custom data for the dropdown item to provide state for the item template."
               },
               new()
               {
                   Name = "IsDisabled",
                   Type = "bool",
                   DefaultValue = "false",
                   Description = "Determines if the dropdown item is disabled."
               },
               new()
               {
                   Name = "IsHidden",
                   Type = "bool",
                   DefaultValue = "false",
                   Description = "Determines if the dropdown item is hidden."
               },
               new()
               {
                   Name = "ItemType",
                   Type = "BitDropdownItemType",
                   DefaultValue = "BitDropdownItemType.Normal",
                   Description = "The type of the dropdown item.",
                   LinkType = LinkType.Link,
                   Href = "#item-type-enum"
               },
               new()
               {
                   Name = "Style",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS style for the dropdown item."
               },
               new()
               {
                   Name = "Text",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "The text to render for the dropdown item."
               },
               new()
               {
                   Name = "Title",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "The title attribute for the dropdown item."
               },
               new()
               {
                   Name = "Value",
                   Type = "TValue?",
                   DefaultValue = "null",
                   Description = "The value of the dropdown item."
               },
               new()
               {
                   Name = "IsSelected",
                   Type = "bool",
                   DefaultValue = "false",
                   Description = "Determines if the item is selected. This property's value is assigned by the component."
               },
            ],
        },
        new()
        {
            Id = "dropdown-option",
            Title = "BitDropdownOption<TValue>",
            Parameters =
            [
               new()
               {
                   Name = "AriaLabel",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "The aria label attribute for the dropdown option."
               },
               new()
               {
                   Name = "Class",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS class for the dropdown option."
               },
               new()
               {
                   Name = "Id",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "The id for the dropdown option."
               },
               new()
               {
                   Name = "Data",
                   Type = "object?",
                   DefaultValue = "null",
                   Description = "The custom data for the dropdown option to provide extra state for the template."
               },
               new()
               {
                   Name = "IsDisabled",
                   Type = "bool",
                   DefaultValue = "false",
                   Description = "Determines if the dropdown option is disabled."
               },
               new()
               {
                   Name = "IsHidden",
                   Type = "bool",
                   DefaultValue = "false",
                   Description = "Determines if the dropdown option is hidden."
               },
               new()
               {
                   Name = "Icon",
                   Type = "BitIconInfo?",
                   DefaultValue = "null",
                   Description = "The icon to display using custom CSS classes for external icon libraries. Takes precedence over IconName when both are set.",
                   LinkType = LinkType.Link,
                   Href = "#bit-icon-info",
               },
               new()
               {
                   Name = "IconName",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "The icon name from the Fluent UI icon set. For external icon libraries, use Icon instead."
               },
               new()
               {
                   Name = "ItemType",
                   Type = "BitDropdownItemType",
                   DefaultValue = "BitDropdownItemType.Normal",
                   Description = "The type of the dropdown option.",
                   LinkType = LinkType.Link,
                   Href = "#item-type-enum"
               },
               new()
               {
                   Name = "Style",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS style for the dropdown option."
               },
               new()
               {
                   Name = "Text",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "The text to render for the dropdown option."
               },
               new()
               {
                   Name = "Title",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "The title attribute for the dropdown option."
               },
               new()
               {
                   Name = "Value",
                   Type = "TValue?",
                   DefaultValue = "null",
                   Description = "The value of the dropdown option."
               },
               new()
               {
                   Name = "IsSelected",
                   Type = "bool",
                   DefaultValue = "false",
                   Description = "Determines if the option is selected. This property's value is assigned by the component."
               },
            ],
        },
        new()
        {
            Id = "name-selectors",
            Title = "BitDropdownNameSelectors<TItem, TValue>",
            Parameters =
            [
               new()
               {
                   Name = "AriaLabel",
                   Type = "BitNameSelectorPair<TItem, string?>",
                   DefaultValue = "new(nameof(BitDropdownItem<TValue>.AriaLabel))",
                   Description = "The AriaLabel field name and selector of the custom input class.",
                   LinkType = LinkType.Link,
                   Href = "#name-selector-pair"
               },
               new()
               {
                   Name = "Class",
                   Type = "BitNameSelectorPair<TItem, string?>",
                   DefaultValue = "new(nameof(BitDropdownItem<TValue>.Class))",
                   Description = "The CSS Class field name and selector of the custom input class.",
                   LinkType = LinkType.Link,
                   Href = "#name-selector-pair"
               },
               new()
               {
                   Name = "Id",
                   Type = "BitNameSelectorPair<TItem, string?>",
                   DefaultValue = "new(nameof(BitDropdownItem<TValue>.Id))",
                   Description = "The Id field name and selector of the custom input class.",
                   LinkType = LinkType.Link,
                   Href = "#name-selector-pair"
               },
               new()
               {
                   Name = "Data",
                   Type = "BitNameSelectorPair<TItem, object?>",
                   DefaultValue = "new(nameof(BitDropdownItem<TValue>.Data))",
                   Description = "The Data field name and selector of the custom input class.",
                   LinkType = LinkType.Link,
                   Href = "#name-selector-pair"
               },
               new()
               {
                   Name = "IsDisabled",
                   Type = "BitNameSelectorPair<TItem, bool>",
                   DefaultValue = "new(nameof(BitDropdownItem<TValue>.IsDisabled))",
                   Description = "The IsDisabled field name and selector of the custom input class.",
                   LinkType = LinkType.Link,
                   Href = "#name-selector-pair"
               },
               new()
               {
                   Name = "IsHidden",
                   Type = "BitNameSelectorPair<TItem, bool>",
                   DefaultValue = "new(nameof(BitDropdownItem<TValue>.IsHidden))",
                   Description = "The IsHidden field name and selector of the custom input class.",
                   LinkType = LinkType.Link,
                   Href = "#name-selector-pair"
               },
               new()
               {
                   Name = "ItemType",
                   Type = "BitNameSelectorPair<TItem, BitDropdownItemType>",
                   DefaultValue = "new(nameof(BitDropdownItem<TValue>.ItemType))",
                   Description = "The ItemType field name and selector of the custom input class.",
                   LinkType = LinkType.Link,
                   Href = "#item-type-enum"
               },
               new()
               {
                   Name = "Icon",
                   Type = "BitNameSelectorPair<TItem, BitIconInfo?>",
                   DefaultValue = "new(nameof(BitDropdownItem<TValue>.Icon))",
                   Description = "The Icon field name and selector of the custom input class.",
                   LinkType = LinkType.Link,
                   Href = "#bit-icon-info"
               },
               new()
               {
                   Name = "IconName",
                   Type = "BitNameSelectorPair<TItem, string?>",
                   DefaultValue = "new(nameof(BitDropdownItem<TValue>.IconName))",
                   Description = "The IconName field name and selector of the custom input class.",
                   LinkType = LinkType.Link,
                   Href = "#name-selector-pair"
               },
               new()
               {
                   Name = "Style",
                   Type = "BitNameSelectorPair<TItem, string?>",
                   DefaultValue = "new(nameof(BitDropdownItem<TValue>.Style))",
                   Description = "The CSS Style field name and selector of the custom input class.",
                   LinkType = LinkType.Link,
                   Href = "#name-selector-pair"
               },
               new()
               {
                   Name = "Text",
                   Type = "BitNameSelectorPair<TItem, string?>",
                   DefaultValue = "new(nameof(BitDropdownItem<TValue>.Text))",
                   Description = "The Text field name and selector of the custom input class.",
                   LinkType = LinkType.Link,
                   Href = "#name-selector-pair"
               },
               new()
               {
                   Name = "Title",
                   Type = "BitNameSelectorPair<TItem, string?>",
                   DefaultValue = "new(nameof(BitDropdownItem<TValue>.Title))",
                   Description = "The Title field name and selector of the custom input class.",
                   LinkType = LinkType.Link,
                   Href = "#name-selector-pair"
               },
               new()
               {
                   Name = "Value",
                   Type = "BitNameSelectorPair<TItem, TValue?>",
                   DefaultValue = "new(nameof(BitDropdownItem<TValue>.Value))",
                   Description = "The Value field name and selector of the custom input class.",
                   LinkType = LinkType.Link,
                   Href = "#name-selector-pair"
               },
               new()
               {
                   Name = "TextSetter",
                   Type = "Action<string, TItem>?",
                   Description = "The setter function for updating Text property of custom item in Dynamic ComboBox mode upon new item addition.",
               },
               new()
               {
                   Name = "ValueSetter",
                   Type = "Action<TItem, TItem>?",
                   Description = "The setter function for updating Value property of custom item in Dynamic ComboBox mode upon new item addition.",
               },
               new()
               {
                   Name = "IsSelected",
                   Type = "string",
                   Description = "The IsSelected field name of the custom input class. This property's value is assigned by the component.",
               }
            ],
        },
        new()
        {
            Id = "name-selector-pair",
            Title = "BitNameSelectorPair<TItem, TProp>",
            Parameters =
            [
               new()
               {
                   Name = "Name",
                   Type = "string",
                   Description = "Custom class property name."
               },
               new()
               {
                   Name = "Selector",
                   Type = "Func<TItem, TProp?>?",
                   Description = "Custom class property selector."
               }
            ]
        },
        new()
        {
            Id = "bit-icon-info",
            Title = "BitIconInfo",
            Parameters =
            [
               new()
               {
                   Name = "Name",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Gets or sets the name of the icon."
               },
               new()
               {
                   Name = "BaseClass",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Gets or sets the base CSS class for the icon. For built-in Fluent UI icons, this defaults to \"bit-icon\". For external icon libraries like FontAwesome, you might set this to \"fa\" or leave empty."
               },
               new()
               {
                   Name = "Prefix",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Gets or sets the CSS class prefix used before the icon name. For built-in Fluent UI icons, this defaults to \"bit-icon--\". For external icon libraries, you might set this to \"fa-\" or leave empty."
               },
            ]
        },
        new()
        {
            Id = "class-styles",
            Title = "BitDropdownClassStyles",
            Parameters =
            [
               new()
               {
                   Name = "Root",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the root element of the BitDropdown."
               },
               new()
               {
                   Name = "Label",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the label of the BitDropdown."
               },
               new()
               {
                   Name = "ErrorMessageContainer",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the error message container of the BitDropdown."
               },
               new()
               {
                   Name = "ErrorMessage",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the error message of the BitDropdown."
               },
               new()
               {
                   Name = "DescriptionContainer",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the description container of the BitDropdown."
               },
               new()
               {
                   Name = "Description",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the description of the BitDropdown."
               },
               new()
               {
                   Name = "Container",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the main container of the BitDropdown."
               },
               new()
               {
                   Name = "TextContainer",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the text container of the BitDropdown."
               },
               new()
               {
                   Name = "ClearButton",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the clear button of the BitDropdown."
               },
               new()
               {
                   Name = "CaretDownIcon",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the caret down icon of the BitDropdown."
               },
               new()
               {
                   Name = "Overlay",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the overlay of the BitDropdown."
               },
               new()
               {
                   Name = "Callout",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the callout of the BitDropdown."
               },
               new()
               {
                   Name = "CalloutHeader",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the container of the callout header template of the BitDropdown."
               },
               new()
               {
                   Name = "CalloutFooter",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the container of the callout footer template of the BitDropdown."
               },
               new()
               {
                   Name = "ResponsiveLabelContainer",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the responsive panel's label container of the BitDropdown."
               },
               new()
               {
                   Name = "ResponsiveLabel",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the responsive panel label of the BitDropdown."
               },
               new()
               {
                   Name = "ResponsiveCloseButton",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the responsive panel's close button of the BitDropdown."
               },
               new()
               {
                   Name = "ResponsiveCloseIcon",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the responsive panel's close icon of the BitDropdown."
               },
               new()
               {
                   Name = "SearchBoxContainer",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the search box container of the BitDropdown."
               },
               new()
               {
                   Name = "SearchBoxIconContainer",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the search box's icon container of the BitDropdown."
               },
               new()
               {
                   Name = "SearchBoxIcon",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the search box icon of the BitDropdown."
               },
               new()
               {
                   Name = "SearchBoxInput",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the search box input of the BitDropdown."
               },
               new()
               {
                   Name = "ComboBoxInput",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the ComboBox input of the BitDropdown."
               },
               new()
               {
                   Name = "Chips",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the chips container of the BitDropdown."
               },
               new()
               {
                   Name = "OverflowChip",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the overflow chip of the BitDropdown."
               },
               new()
               {
                   Name = "ChipsRemoveButton",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the chips's remove button of the BitDropdown."
               },
               new()
               {
                   Name = "ChipsRemoveIcon",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the chips's remove icon of the BitDropdown."
               },
               new()
               {
                   Name = "SearchBoxClearButtonContainer",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the search box's clear button container of the BitDropdown."
               },
               new()
               {
                   Name = "SearchBoxClearButton",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the search box's clear button of the BitDropdown."
               },
               new()
               {
                   Name = "SearchBoxClearIcon",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the search box's clear icon of the BitDropdown."
               },
               new()
               {
                   Name = "SearchHint",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the hint the callout shows while the typed text is still shorter than the MinSearchLength of the BitDropdown."
               },
               new()
               {
                   Name = "SelectAllContainer",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the select all item container of the multi-select BitDropdown."
               },
               new()
               {
                   Name = "SelectAllButton",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the select all item button of the multi-select BitDropdown."
               },
               new()
               {
                   Name = "SelectAllCheckBox",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the select all item check box of the multi-select BitDropdown."
               },
               new()
               {
                   Name = "SelectAllCheckIcon",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the select all item check icon of the multi-select BitDropdown."
               },
               new()
               {
                   Name = "SelectAllText",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the select all item text of the multi-select BitDropdown."
               },
               new()
               {
                   Name = "ScrollContainer",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the scroll container of the BitDropdown."
               },
               new()
               {
                   Name = "ItemHeader",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the item header of the BitDropdown."
               },
               new()
               {
                   Name = "ItemWrapper",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the item wrapper of the multi-select BitDropdown."
               },
               new()
               {
                   Name = "ItemButton",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the item button of the BitDropdown."
               },
               new()
               {
                   Name = "ItemCheckBox",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the item check box of the multi-select BitDropdown."
               },
               new()
               {
                   Name = "ItemCheckIcon",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the item check icon of the multi-select BitDropdown."
               },
               new()
               {
                   Name = "ItemIcon",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the item icon of the BitDropdown."
               },
               new()
               {
                   Name = "ItemText",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the item text of the BitDropdown."
               },
               new()
               {
                   Name = "ItemHighlight",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the highlighted part of the item text of the BitDropdown."
               },
               new()
               {
                   Name = "ItemDivider",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the item divider of the BitDropdown."
               },
               new()
               {
                   Name = "DynamicItem",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the row that offers to create a new item out of the typed text in the Dynamic ComboBox mode of the BitDropdown."
               },
               new()
               {
                   Name = "Empty",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for what the callout of the BitDropdown shows when it has no item at all."
               },
               new()
               {
                   Name = "NoResults",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for what the callout of the BitDropdown shows when a search matched none of its items."
               },
               new()
               {
                   Name = "LoadingContainer",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the loading state container of the BitDropdown."
               },
               new()
               {
                   Name = "LoadingText",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the loading state text of the BitDropdown."
               },
               new()
               {
                   Name = "Spinner",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the loading spinner of the BitDropdown."
               },
               new()
               {
                   Name = "PrefixContainer",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the dropdown's prefix container."
               },
               new()
               {
                   Name = "Prefix",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the dropdown's prefix."
               },
               new()
               {
                   Name = "SuffixContainer",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the dropdown's suffix container."
               },
               new()
               {
                   Name = "Suffix",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the dropdown's suffix."
               },
               new()
               {
                   Name = "ResponsiveComboInputContainer",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the ComboBox input container in responsive mode of the BitDropdown."
               },
               new()
               {
                   Name = "ResponsiveComboAddButton",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the add new item combo box button in responsive mode of the BitDropdown."
               },
            ],
        }
    ];
    private readonly List<ComponentSubEnum> componentSubEnums =
    [
        new()
        {
            Id = "item-type-enum",
            Name = "BitDropdownItemType",
            Items =
            [
                new()
                {
                    Name = "Normal",
                    Description = "Dropdown items are being rendered as a normal item.",
                    Value = "0",
                },
                new()
                {
                    Name = "Header",
                    Description = "Dropdown items are being rendered as a header, they cannot be selected.",
                    Value = "1",
                },
                new()
                {
                    Name = "Divider",
                    Description = "Dropdown items are being rendered as a divider, just draw a line.",
                    Value = "2",
                }
            ]
        },
        new()
        {
            Id = "search-mode-enum",
            Name = "BitDropdownSearchMode",
            Description = "Determines how the text of an item is matched against the search text.",
            Items =
            [
                new()
                {
                    Name = "Contains",
                    Description = "An item matches when its text contains the search text.",
                    Value = "0",
                },
                new()
                {
                    Name = "StartsWith",
                    Description = "An item matches when its text starts with the search text.",
                    Value = "1",
                },
                new()
                {
                    Name = "EndsWith",
                    Description = "An item matches when its text ends with the search text.",
                    Value = "2",
                },
                new()
                {
                    Name = "ExactMatch",
                    Description = "An item matches when its text is equal to the search text.",
                    Value = "3",
                }
            ]
        },
        DemoSharedEnums.BitSize(),
        DemoSharedEnums.BitColor(),
        DemoSharedEnums.BitDropDirection(),
    ];
    private readonly List<ComponentParameter> componentPublicMembers =
    [
        new()
        {
            Name = "SelectedItems",
            Type = "IReadOnlyList<TItem>",
            Description = "A readonly list of the current selected items in multi-select mode.",
        },
        new()
        {
            Name = "SelectedItem",
            Type = "TItem?",
            Description = "The current selected item in single-select mode.",
        },
        new()
        {
            Name = "SelectItem",
            Type = "Task SelectItem(TItem? item)",
            Description = "Selects the given item exactly as picking it in the callout would, so the same events fire and the same close and focus behavior follows. An item that is already selected is left alone: in multi select mode picking it again would unselect it, which UnselectItem is for.",
        },
        new()
        {
            Name = "UnselectItem",
            Type = "Task UnselectItem(TItem? item)",
            Description = "Unselects the given item exactly as picking an already selected one in the callout would (or, in single select mode, as the clear button would), so the same events fire. An item that is not selected is left alone.",
        },
        new()
        {
            Name = "ClearAsync",
            Type = "Task ClearAsync()",
            Description = "Clears the whole selection exactly as the clear button does, so the same events fire: it reports itself through OnClear and empties the typed text of the ComboBox mode along with the selection. It is refused in the same places that button is - a read-only dropdown, a one-way binding.",
        },
        new()
        {
            Name = "RefreshItemsAsync",
            Type = "Task RefreshItemsAsync()",
            Description = "Re-reads the items. With an ItemsProvider, it discards the items loaded so far and asks the provider for them again, which is what makes a change outside of the dropdown (a filter of the page, a record added elsewhere) reach a list the dropdown only ever loads on demand. With Items, it re-reads the collection and Values and draws the items again: the dropdown notices on its own another collection, or a different number of items or values in one, but not an item or a value changed in place in a collection that kept its count (its text edited, one value swapped for another) - call it after such an edit.",
        },
        new()
        {
            Name = "AssignIsOpen",
            Type = "Task<bool> AssignIsOpen(bool value)",
            Description = "Opens or closes the callout programmatically, without having to bind the IsOpen parameter. It returns false when the change was refused, which is what a one-way bound IsOpen does.",
        },
        new()
        {
            Name = "InputElement",
            Type = "ElementReference",
            Description = "The ElementReference to the combobox element of the dropdown, which is the element the user focuses and operates the component with.",
        },
        new()
        {
            Name = "FocusAsync",
            Type = "ValueTask FocusAsync(bool preventScroll = false)",
            Description = "Gives focus to the combobox element of the dropdown.",
        },
        new()
        {
            Name = "ComboInputElement",
            Type = "ElementReference?",
            Description = "The ElementReference to the combo input element.",
        },
        new()
        {
            Name = "FocusComboInputAsync",
            Type = "ValueTask FocusComboInputAsync()",
            Description = "Gives focus to the combo input element.",
        },
        new()
        {
            Name = "SearchInputElement",
            Type = "ElementReference?",
            Description = "The ElementReference to the search input element.",
        },
        new()
        {
            Name = "FocusSearchInputAsync",
            Type = "ValueTask FocusSearchInputAsync()",
            Description = "Gives focus to the search input element.",
        }
    ];

    // The public custom properties BitDropdown.scss reads off its root, in the order the stylesheet groups
    // them: the field, its accent, the label and description, the chips, the callout, the rows.
    // The callout is a sibling of the root and is moved to the end of the body while it is open, yet it keeps
    // inheriting from the root and its ancestors: one Style, class or ancestor restyles the field and the list
    // it opens together.
    private readonly List<ComponentCssVariable> componentCssVariables =
    [
        new()
        {
            Name = "--bit-Dropdown-background",
            DefaultValue = "--bit-clr-bg-pri",
            Description = "Background of the field. The Transparent parameter wins over it.",
        },
        new()
        {
            Name = "--bit-Dropdown-color",
            DefaultValue = "--bit-clr-fg-pri",
            Description = "Text of the field once something is selected, and of the text typed into the ComboBox input or the search box.",
        },
        new()
        {
            Name = "--bit-Dropdown-placeholder-color",
            DefaultValue = "--bit-clr-fg-sec",
            Description = "Text of the field while nothing is selected, which is what the Placeholder is drawn in.",
        },
        new()
        {
            Name = "--bit-Dropdown-border-color",
            DefaultValue = "--bit-clr-brd-pri",
            Description = "Border of the field at rest. Underlined draws it as the bottom rule alone, NoBorder drops it.",
        },
        new()
        {
            Name = "--bit-Dropdown-hover-border-color",
            DefaultValue = "--bit-clr-brd-pri-hover",
            Description = "Border of the field while hovered (pointer devices only).",
        },
        new()
        {
            Name = "--bit-Dropdown-focus-color",
            DefaultValue = "--bit-clr-pri-focus",
            Description = "Color of the focus indicator: the ring around the field, the underline of the Underlined and NoBorder variants, and the outline drawn inside the row the arrow keys have reached. The Color parameter wins over it. While it is unset, the focus ring is the library's own --bit-shd-focus-ring, so replacing that token re-shapes it too.",
        },
        new()
        {
            Name = "--bit-Dropdown-invalid-color",
            DefaultValue = "--bit-clr-err, and --bit-clr-err-focus for the ring",
            Description = "Border and focus indicator while the value is rejected - by the EditContext, by Invalid or by an ErrorMessage - and the text of that message.",
        },
        new()
        {
            Name = "--bit-Dropdown-disabled-color",
            DefaultValue = "--bit-clr-fg-dis",
            Description = "Text, label and glyphs when Disabled is true.",
        },
        new()
        {
            Name = "--bit-Dropdown-disabled-background",
            DefaultValue = "--bit-clr-bg-dis",
            Description = "Background of the field when Disabled is true.",
        },
        new()
        {
            Name = "--bit-Dropdown-disabled-border-color",
            DefaultValue = "--bit-clr-brd-dis",
            Description = "Border of the field when Disabled is true.",
        },
        new()
        {
            Name = "--bit-Dropdown-radius",
            DefaultValue = "--bit-shp-radius-control",
            Description = "Corner radius of the field, which its background and its focus ring follow.",
        },
        new()
        {
            Name = "--bit-Dropdown-min-height",
            DefaultValue = "--bit-siz-ctrl-md",
            Description = "Smallest height of the field, which the search box, the clear button and the ComboBox add button follow. It is a floor, not a height: a Chips field still grows with the rows of chips in it. The Size parameter wins over it.",
        },
        new()
        {
            Name = "--bit-Dropdown-font-size",
            DefaultValue = "--bit-tpg-fs-sm",
            Description = "Text size of the field and of the search box. The Size parameter wins over it.",
        },
        new()
        {
            Name = "--bit-Dropdown-icon-color",
            DefaultValue = "--bit-clr-fg-sec",
            Description = "The caret, the clear button glyph and the add button glyph of the responsive ComboBox panel. The search glyph and the check mark take the accent instead, and the Prefix and Suffix addons their own colors.",
        },
        new()
        {
            Name = "--bit-Dropdown-icon-size",
            DefaultValue = "--bit-siz-icon-md",
            Description = "Size of every glyph of the component, including the ones in the search box and in the responsive panel. The Size parameter wins over it.",
        },
        new()
        {
            Name = "--bit-Dropdown-prefix-color",
            DefaultValue = "--bit-clr-fg-pri",
            Description = "Text of the Prefix addon.",
        },
        new()
        {
            Name = "--bit-Dropdown-prefix-background",
            DefaultValue = "--bit-clr-bg-sec",
            Description = "Background of the Prefix addon.",
        },
        new()
        {
            Name = "--bit-Dropdown-suffix-color",
            DefaultValue = "--bit-clr-fg-pri",
            Description = "Text of the Suffix addon.",
        },
        new()
        {
            Name = "--bit-Dropdown-suffix-background",
            DefaultValue = "--bit-clr-bg-sec",
            Description = "Background of the Suffix addon.",
        },
        new()
        {
            Name = "--bit-Dropdown-accent-color",
            DefaultValue = "--bit-clr-pri",
            Description = "The accent: group headers, the search glyph, the filled checkbox, the highlighted part of a matched item, the overflow chip, the spinner arc and the bar marking the item Enter would commit. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-Dropdown-accent-hover-color",
            DefaultValue = "--bit-Dropdown-accent-color, then --bit-clr-pri-hover",
            Description = "The accent while the part carrying it is hovered. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-Dropdown-accent-text-color",
            DefaultValue = "--bit-clr-pri-text",
            Description = "Text and glyphs drawn ON the accent - the check mark, the highlighted text, the overflow chip. Set it along with the accent, or a custom accent keeps the contrast of the role it replaced. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-Dropdown-label-color",
            DefaultValue = "--bit-clr-fg-pri",
            Description = "Label text.",
        },
        new()
        {
            Name = "--bit-Dropdown-label-font-size",
            DefaultValue = "--bit-Dropdown-font-size",
            Description = "Label text size. The Size parameter wins over it.",
        },
        new()
        {
            Name = "--bit-Dropdown-label-font-weight",
            DefaultValue = "--bit-tpg-field-label-font-weight",
            Description = "Label weight.",
        },
        new()
        {
            Name = "--bit-Dropdown-required-color",
            DefaultValue = "--bit-clr-req",
            Description = "The asterisk a Required dropdown adds after its label.",
        },
        new()
        {
            Name = "--bit-Dropdown-description-color",
            DefaultValue = "--bit-clr-fg-pri",
            Description = "Description text. It reaches the default rendering only, not a DescriptionTemplate. The ErrorMessage above it takes the invalid color instead.",
        },
        new()
        {
            Name = "--bit-Dropdown-description-font-size",
            DefaultValue = "--bit-tpg-fs-2xs",
            Description = "Text size of the description and of the ErrorMessage.",
        },
        new()
        {
            Name = "--bit-Dropdown-chip-background",
            DefaultValue = "--bit-clr-bg-sec",
            Description = "Background of a chip in the Chips display. The overflow chip takes the accent instead.",
        },
        new()
        {
            Name = "--bit-Dropdown-chip-color",
            DefaultValue = "inherit",
            Description = "Text of a chip, which follows the field's own text color unless it is set.",
        },
        new()
        {
            Name = "--bit-Dropdown-chip-border-color",
            DefaultValue = "--bit-clr-brd-sec",
            Description = "Border of a chip.",
        },
        new()
        {
            Name = "--bit-Dropdown-chip-radius",
            DefaultValue = "--bit-shp-radius-chip",
            Description = "Corner radius of a chip and of its remove button.",
        },
        new()
        {
            Name = "--bit-Dropdown-callout-background",
            DefaultValue = "--bit-clr-bg-pri",
            Description = "Background of the list surface, which the sticky group headers and the search box follow.",
        },
        new()
        {
            Name = "--bit-Dropdown-callout-radius",
            DefaultValue = "--bit-shp-radius-popup",
            Description = "Corner radius of the list surface.",
        },
        new()
        {
            Name = "--bit-Dropdown-callout-shadow",
            DefaultValue = "--bit-shd-popup",
            Description = "Elevation of the list surface.",
        },
        new()
        {
            Name = "--bit-Dropdown-responsive-width",
            DefaultValue = "272px",
            Description = "Width of the side panel a Responsive dropdown opens on a small screen. Capped at the width of the viewport.",
        },
        new()
        {
            Name = "--bit-Dropdown-overlay-background",
            DefaultValue = "transparent",
            Description = "The layer between the page and an open callout. Give it a color for a modal-style scrim.",
        },
        new()
        {
            Name = "--bit-Dropdown-item-height",
            DefaultValue = "--bit-siz-item-md",
            Description = "Height of one row, which the group headers, the empty state and the loading row follow. Set ItemSize to the same number when Virtualize is on, since virtualization measures in pixels. The Size parameter wins over it.",
        },
        new()
        {
            Name = "--bit-Dropdown-item-font-size",
            DefaultValue = "--bit-tpg-fs-sm",
            Description = "Text size of one row, of a group header, and of the empty and loading states. The Size parameter wins over it.",
        },
        new()
        {
            Name = "--bit-Dropdown-item-color",
            DefaultValue = "--bit-clr-fg-pri",
            Description = "Text of one row.",
        },
        new()
        {
            Name = "--bit-Dropdown-item-hover-background",
            DefaultValue = "--bit-clr-bg-pri-hover",
            Description = "Background of the hovered row, which is also what marks the item Enter would commit in the ComboBox mode.",
        },
        new()
        {
            Name = "--bit-Dropdown-item-selected-background",
            DefaultValue = "--bit-clr-bg-sec",
            Description = "Background of a selected row.",
        },
        new()
        {
            Name = "--bit-Dropdown-item-selected-color",
            DefaultValue = "--bit-Dropdown-item-color",
            Description = "Text of a selected row. Set it along with the background above whenever that one is repainted with something the row text was not chosen against.",
        },
        new()
        {
            Name = "--bit-Dropdown-item-disabled-color",
            DefaultValue = "--bit-clr-fg-dis",
            Description = "Text of a row that cannot be picked - a disabled item, and every unselected item once MaxSelectedItems is reached.",
        },
        new()
        {
            Name = "--bit-Dropdown-header-color",
            DefaultValue = "--bit-Dropdown-accent-color",
            Description = "Text of a group header, for a list whose headers should read quieter than the accent. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-Dropdown-divider-color",
            DefaultValue = "--bit-clr-bg-sec",
            Description = "The rule a Divider item draws between two groups, and the one under the select all row. The two differ in their defaults only (--bit-clr-bg-sec for the filled rule, --bit-clr-brd-sec for the border).",
        },
    ];
}
