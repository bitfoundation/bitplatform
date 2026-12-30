namespace Bit.BlazorUI.Demo.Client.Core.Pages.Components.Inputs.ListBox;

public partial class BitListBoxDemo
{
    [CascadingParameter(Name = nameof(RenderForMcpClient))] public bool RenderForMcpClient { get; set; }

    private readonly List<ComponentParameter> componentParameters =
    [
        new()
        {
            Name = "ChildContent",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "The content of the BitListBox, that are BitListBoxOption components.",
            LinkType = LinkType.Link,
            Href = "#listbox-option",
        },
        new()
        {
            Name = "Classes",
            Type = "BitListBoxClassStyles?",
            DefaultValue = "null",
            Description = "Custom CSS classes for the different parts of the list box.",
            LinkType = LinkType.Link,
            Href = "#class-styles",
        },
        new()
        {
            Name = "DefaultValues",
            Type = "IEnumerable<TValue?>?",
            DefaultValue = "null",
            Description = "The values selected at first in multi select mode, when Values is not bound.",
        },
        new()
        {
            Name = "EmptyTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "The content shown when the list box has no item, instead of EmptyText. A screen reader reads it as the description of the list, so no control in it can be reached: keep it to text, icons and images.",
        },
        new()
        {
            Name = "EmptyText",
            Type = "string?",
            DefaultValue = "null",
            Description = "The text shown when the list box has no item. With neither this nor an EmptyTemplate it is the NoItemsFound of BitStrings.Current.",
        },
        new()
        {
            Name = "ErrorMessage",
            Type = "string?",
            DefaultValue = "null",
            Description = "A message saying what is wrong with the selection, shown under the list. Setting it marks the list box invalid.",
        },
        new()
        {
            Name = "Invalid",
            Type = "bool",
            DefaultValue = "false",
            Description = "Marks the list box invalid, with the same look and the same aria-invalid an ErrorMessage gives it.",
        },
        new()
        {
            Name = "Items",
            Type = "IEnumerable<TItem>",
            DefaultValue = "[]",
            Description = "The items of the list box.",
            LinkType = LinkType.Link,
            Href = "#listbox-item",
        },
        new()
        {
            Name = "ItemSize",
            Type = "float",
            DefaultValue = "33",
            Description = "The height of an item in pixels, which Virtualize reserves for the ones it leaves out. The items it draws are measured, so it only has to be about right. The default is that of a line of text.",
        },
        new()
        {
            Name = "ItemTemplate",
            Type = "RenderFragment<TItem>?",
            DefaultValue = "null",
            Description = "The content of an item, instead of its icon, text and description. The check box of a multi select list stays the list box's, and typing still finds an item by its text. An item is an option, which a screen reader reads as plain text, so no control in it can be reached: keep it to text, icons and images.",
        },
        new()
        {
            Name = "Label",
            Type = "string?",
            DefaultValue = "null",
            Description = "The visible label of the list box, which is also what names it to a screen reader.",
        },
        new()
        {
            Name = "MaxHeight",
            Type = "string?",
            DefaultValue = "null",
            Description = "The height (any CSS length) past which the list scrolls.",
        },
        new()
        {
            Name = "MultiSelect",
            Type = "bool",
            DefaultValue = "false",
            Description = "Lets the user select several items, which are Values instead of Value.",
        },
        new()
        {
            Name = "NameSelectors",
            Type = "BitListBoxNameSelectors<TItem, TValue>?",
            DefaultValue = "null",
            Description = "The names (or selectors) of the members the items are read from, for items of a custom class.",
            LinkType = LinkType.Link,
            Href = "#name-selectors",
        },
        new()
        {
            Name = "OnActivateItem",
            Type = "EventCallback<TItem>",
            DefaultValue = "",
            Description = "The callback for when the user acts on an item, with a double click or with Enter - which then no longer selects the item, as Space still does. It runs in a read-only list box too, whose items can be acted on but not chosen.",
        },
        new()
        {
            Name = "OnDeselectItem",
            Type = "EventCallback<TItem>",
            DefaultValue = "",
            Description = "The callback for when an item is taken out of the selection in multi select mode.",
        },
        new()
        {
            Name = "OnSelectItem",
            Type = "EventCallback<TItem>",
            DefaultValue = "",
            Description = "The callback for when an item is selected (in multi select mode, added to the selection).",
        },
        new()
        {
            Name = "Options",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "Alias of ChildContent: the items declared as BitListBoxOption components.",
            LinkType = LinkType.Link,
            Href = "#listbox-option",
        },
        new()
        {
            Name = "OverscanCount",
            Type = "int",
            DefaultValue = "3",
            Description = "How many items Virtualize draws beyond each end of the ones in view.",
        },
        new()
        {
            Name = "ShowValidationMessage",
            Type = "bool",
            DefaultValue = "false",
            Description = "Shows the validation messages of the cascading EditContext for the list box under it, where ErrorMessage goes, while there is no ErrorMessage of the app's own.",
        },
        new()
        {
            Name = "Styles",
            Type = "BitListBoxClassStyles?",
            DefaultValue = "null",
            Description = "Custom CSS styles for the different parts of the list box.",
            LinkType = LinkType.Link,
            Href = "#class-styles",
        },
        new()
        {
            Name = "Values",
            Type = "IEnumerable<TValue?>?",
            DefaultValue = "null",
            Description = "The values of the selected items in multi select mode. Two-way bindable.",
        },
        new()
        {
            Name = "ValuesExpression",
            Type = "Expression<Func<IEnumerable<TValue?>?>>?",
            DefaultValue = "null",
            Description = "The expression that identifies the bound Values, which ties the multi select mode to an EditContext. It is supplied by the compiler for a @bind-Values binding.",
        },
        new()
        {
            Name = "Virtualize",
            Type = "bool",
            DefaultValue = "false",
            Description = "Draws only the items in view, for a list of thousands. The list needs a height to scroll in: a MaxHeight, or one of the app's own. The focus is then on the list itself, which tells a screen reader the item the keyboard is on.",
        },
    ];

    private readonly List<ComponentParameter> componentPublicMembers =
    [
        new()
        {
            Name = "FocusAsync",
            Type = "() => ValueTask",
            DefaultValue = "",
            Description = "Moves the focus to the list box: to the item the keyboard is on, which is the selected one when it comes in.",
        },
    ];

    private readonly List<ComponentSubClass> componentSubClasses =
    [
        new()
        {
            Id = "listbox-item",
            Title = "BitListBoxItem<TValue>",
            Parameters =
            [
                new() { Name = "AriaLabel", Type = "string?", DefaultValue = "null", Description = "The aria-label of the item, which replaces its text and description as what a screen reader names it by." },
                new() { Name = "Class", Type = "string?", DefaultValue = "null", Description = "The custom CSS classes of the item." },
                new() { Name = "Description", Type = "string?", DefaultValue = "null", Description = "A second line of text under the text of the item." },
                new() { Name = "Icon", Type = "BitIconInfo?", DefaultValue = "null", Description = "The icon shown before the text of the item, using custom CSS classes for external icon libraries. Takes precedence over IconName." },
                new() { Name = "IconName", Type = "string?", DefaultValue = "null", Description = "The name of the icon shown before the text of the item, from the built-in Fluent UI icons." },
                new() { Name = "IsDisabled", Type = "bool", DefaultValue = "false", Description = "Whether the item is disabled: it cannot be selected, and the keyboard passes it by." },
                new() { Name = "Key", Type = "string?", DefaultValue = "null", Description = "A unique value to use as the key of the item." },
                new() { Name = "Style", Type = "string?", DefaultValue = "null", Description = "The custom CSS styles of the item." },
                new() { Name = "Text", Type = "string?", DefaultValue = "null", Description = "The text of the item, which typeahead matches too." },
                new() { Name = "Title", Type = "string?", DefaultValue = "null", Description = "The title (tooltip) of the item." },
                new() { Name = "Value", Type = "TValue?", DefaultValue = "null", Description = "The value of the item: what selecting it writes to the Value (or adds to the Values) of the list box." },
            ]
        },
        new()
        {
            Id = "listbox-option",
            Title = "BitListBoxOption<TValue>",
            Parameters =
            [
                new() { Name = "AriaLabel", Type = "string?", DefaultValue = "null", Description = "The aria-label of the item, which replaces its text and description as what a screen reader names it by." },
                new() { Name = "Class", Type = "string?", DefaultValue = "null", Description = "The custom CSS classes of the item." },
                new() { Name = "Description", Type = "string?", DefaultValue = "null", Description = "A second line of text under the text of the item." },
                new() { Name = "Icon", Type = "BitIconInfo?", DefaultValue = "null", Description = "The icon shown before the text of the item, using custom CSS classes for external icon libraries. Takes precedence over IconName." },
                new() { Name = "IconName", Type = "string?", DefaultValue = "null", Description = "The name of the icon shown before the text of the item, from the built-in Fluent UI icons." },
                new() { Name = "IsDisabled", Type = "bool", DefaultValue = "false", Description = "Whether the item is disabled: it cannot be selected, and the keyboard passes it by." },
                new() { Name = "Key", Type = "string?", DefaultValue = "null", Description = "A unique value to use as the key of the item." },
                new() { Name = "Style", Type = "string?", DefaultValue = "null", Description = "The custom CSS styles of the item." },
                new() { Name = "Text", Type = "string?", DefaultValue = "null", Description = "The text of the item, which typeahead matches too." },
                new() { Name = "Title", Type = "string?", DefaultValue = "null", Description = "The title (tooltip) of the item." },
                new() { Name = "Value", Type = "TValue?", DefaultValue = "null", Description = "The value of the item: what selecting it writes to the Value (or adds to the Values) of the list box." },
            ]
        },
        new()
        {
            Id = "name-selectors",
            Title = "BitListBoxNameSelectors<TItem, TValue>",
            Parameters =
            [
                new() { Name = "AriaLabel", Type = "BitNameSelectorPair<TItem, string?>", DefaultValue = "new(nameof(BitListBoxItem<TValue>.AriaLabel))", Description = "The AriaLabel field name and selector of the custom input class.", LinkType = LinkType.Link, Href = "#name-selector-pair" },
                new() { Name = "Class", Type = "BitNameSelectorPair<TItem, string?>", DefaultValue = "new(nameof(BitListBoxItem<TValue>.Class))", Description = "The CSS Class field name and selector of the custom input class.", LinkType = LinkType.Link, Href = "#name-selector-pair" },
                new() { Name = "Description", Type = "BitNameSelectorPair<TItem, string?>", DefaultValue = "new(nameof(BitListBoxItem<TValue>.Description))", Description = "The Description field name and selector of the custom input class.", LinkType = LinkType.Link, Href = "#name-selector-pair" },
                new() { Name = "Icon", Type = "BitNameSelectorPair<TItem, BitIconInfo?>", DefaultValue = "new(nameof(BitListBoxItem<TValue>.Icon))", Description = "The Icon field name and selector of the custom input class.", LinkType = LinkType.Link, Href = "#name-selector-pair" },
                new() { Name = "IconName", Type = "BitNameSelectorPair<TItem, string?>", DefaultValue = "new(nameof(BitListBoxItem<TValue>.IconName))", Description = "The IconName field name and selector of the custom input class.", LinkType = LinkType.Link, Href = "#name-selector-pair" },
                new() { Name = "IsDisabled", Type = "BitNameSelectorPair<TItem, bool>", DefaultValue = "new(nameof(BitListBoxItem<TValue>.IsDisabled))", Description = "The IsDisabled field name and selector of the custom input class.", LinkType = LinkType.Link, Href = "#name-selector-pair" },
                new() { Name = "Key", Type = "BitNameSelectorPair<TItem, string?>", DefaultValue = "new(nameof(BitListBoxItem<TValue>.Key))", Description = "The Key field name and selector of the custom input class.", LinkType = LinkType.Link, Href = "#name-selector-pair" },
                new() { Name = "Style", Type = "BitNameSelectorPair<TItem, string?>", DefaultValue = "new(nameof(BitListBoxItem<TValue>.Style))", Description = "The CSS Style field name and selector of the custom input class.", LinkType = LinkType.Link, Href = "#name-selector-pair" },
                new() { Name = "Text", Type = "BitNameSelectorPair<TItem, string?>", DefaultValue = "new(nameof(BitListBoxItem<TValue>.Text))", Description = "The Text field name and selector of the custom input class.", LinkType = LinkType.Link, Href = "#name-selector-pair" },
                new() { Name = "Title", Type = "BitNameSelectorPair<TItem, string?>", DefaultValue = "new(nameof(BitListBoxItem<TValue>.Title))", Description = "The Title field name and selector of the custom input class.", LinkType = LinkType.Link, Href = "#name-selector-pair" },
                new() { Name = "Value", Type = "BitNameSelectorPair<TItem, TValue?>", DefaultValue = "new(nameof(BitListBoxItem<TValue>.Value))", Description = "The Value field name and selector of the custom input class.", LinkType = LinkType.Link, Href = "#name-selector-pair" },
            ]
        },
        new()
        {
            Id = "name-selector-pair",
            Title = "BitNameSelectorPair",
            Parameters =
            [
                new() { Name = "Name", Type = "string", Description = "Custom class property name." },
                new() { Name = "Selector", Type = "Func<TItem, TProp?>?", Description = "Custom class property selector." },
            ]
        },
        new()
        {
            Id = "class-styles",
            Title = "BitListBoxClassStyles",
            Parameters =
            [
                new() { Name = "Root", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the root element of the BitListBox." },
                new() { Name = "Label", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the label of the BitListBox." },
                new() { Name = "List", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the list (the listbox element) of the BitListBox." },
                new() { Name = "Item", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for each item of the BitListBox." },
                new() { Name = "SelectedItem", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for each selected item of the BitListBox." },
                new() { Name = "Check", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the check box of each item of a multi select BitListBox." },
                new() { Name = "Icon", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the icon of each item of the BitListBox." },
                new() { Name = "Text", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the text of each item of the BitListBox." },
                new() { Name = "Description", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the description of each item of the BitListBox." },
                new() { Name = "Empty", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for what the BitListBox shows when it has no item." },
                new() { Name = "ErrorMessage", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the error message of the BitListBox." },
            ]
        },
    ];

    private readonly List<ComponentCssVariable> componentCssVariables =
    [
        new() { Name = "--bit-ListBox-selected-background", DefaultValue = "var(--bit-clr-bg-pri-active)", Description = "Background of a selected item." },
        new() { Name = "--bit-ListBox-selected-color", DefaultValue = "var(--bit-clr-pri)", Description = "Color of the mark of a selected item: the bar of a single select one, the filled box of a multi select one." },
        new() { Name = "--bit-ListBox-label-color", DefaultValue = "var(--bit-clr-fg-pri)", Description = "Color of the label." },
        new() { Name = "--bit-ListBox-label-font-size", DefaultValue = "var(--bit-tpg-fs-md)", Description = "Text size of the label." },
        new() { Name = "--bit-ListBox-empty-color", DefaultValue = "var(--bit-clr-fg-sec)", Description = "Color of the text an empty list shows." },
        new() { Name = "--bit-ListBox-error-color", DefaultValue = "var(--bit-clr-err-fg)", Description = "Color of the error message under the list. The border of an invalid list keeps the error color of the theme." },
    ];
}
