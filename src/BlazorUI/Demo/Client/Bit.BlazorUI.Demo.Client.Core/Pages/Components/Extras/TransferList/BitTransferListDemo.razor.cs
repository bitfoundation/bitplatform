using System.ComponentModel.DataAnnotations;

namespace Bit.BlazorUI.Demo.Client.Core.Pages.Components.Extras.TransferList;

public partial class BitTransferListDemo
{
    private readonly List<ComponentParameter> componentParameters =
    [
        new()
        {
            Name = "Classes",
            Type = "BitTransferListClassStyles?",
            DefaultValue = "null",
            Description = "Custom CSS classes for the different parts of the transfer list.",
            LinkType = LinkType.Link,
            Href = "#class-styles",
        },
        new()
        {
            Name = "EmptyTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "The content a list shows when it has no item, instead of EmptyText. A screen reader reads it as the description of the list, so no control in it can be reached: keep it to text, icons and images.",
        },
        new()
        {
            Name = "EmptyText",
            Type = "string?",
            DefaultValue = "null",
            Description = "The text a list shows when it has no item. With neither this nor an EmptyTemplate it is the NoItemsFound of BitStrings.Current.",
        },
        new()
        {
            Name = "ErrorMessage",
            Type = "string?",
            DefaultValue = "null",
            Description = "A message saying what is wrong with the chosen items, shown under the lists. Setting it marks the transfer list invalid.",
        },
        new()
        {
            Name = "Height",
            Type = "string?",
            DefaultValue = "null",
            Description = "The height (any CSS length) of the two lists, past which they scroll. Both always have the same.",
        },
        new()
        {
            Name = "Invalid",
            Type = "bool",
            DefaultValue = "false",
            Description = "Marks the transfer list invalid, with the same look and the same aria-invalid an ErrorMessage gives it.",
        },
        new()
        {
            Name = "Items",
            Type = "IEnumerable<TItem>?",
            DefaultValue = "null",
            Description = "Every item there is to choose from, the chosen ones included: BitListBoxItem objects, or objects of a custom class read through NameSelectors. An item is told from the others by its value: of two with the same one, only the first is shown.",
            LinkType = LinkType.Link,
            Href = "/components/listbox/#listbox-item",
        },
        new()
        {
            Name = "ItemTemplate",
            Type = "RenderFragment<TItem>?",
            DefaultValue = "null",
            Description = "The content of an item, instead of its icon, text and description. An item is an option, which a screen reader reads as plain text, so no control in it can be reached: keep it to text, icons and images.",
        },
        new()
        {
            Name = "Label",
            Type = "string?",
            DefaultValue = "null",
            Description = "The visible label of the transfer list, which is also what names it to a screen reader.",
        },
        new()
        {
            Name = "NameSelectors",
            Type = "BitListBoxNameSelectors<TItem, TValue>?",
            DefaultValue = "null",
            Description = "The names (or selectors) of the members the items are read from, for items of a custom class.",
            LinkType = LinkType.Link,
            Href = "/components/listbox/#name-selectors",
        },
        new()
        {
            Name = "NoSelectAll",
            Type = "bool",
            DefaultValue = "false",
            Description = "Leaves out the check box in the header of each list that selects all of its items. Ctrl+A (Command+A) in a list still does.",
        },
        new()
        {
            Name = "OnBeforeMove",
            Type = "EventCallback<BitTransferListBeforeMoveArgs<TItem>>",
            DefaultValue = "",
            Description = "The callback for when items are about to move, by any of the ways the user has. Setting its Cancel leaves them where they are. No other move starts until it has answered. The answer applies to the items and the value as they are by then, so a handler that waits, for a dialog say, checks them again before it returns.",
            LinkType = LinkType.Link,
            Href = "#before-move-args",
        },
        new()
        {
            Name = "OnMove",
            Type = "EventCallback<BitTransferListMoveArgs<TItem>>",
            DefaultValue = "",
            Description = "The callback for when items moved, once the value holds the change.",
            LinkType = LinkType.Link,
            Href = "#move-args",
        },
        new()
        {
            Name = "ShowMoveAll",
            Type = "bool",
            DefaultValue = "true",
            Description = "Shows the buttons that move every item of a list at once.",
        },
        new()
        {
            Name = "ShowValidationMessage",
            Type = "bool",
            DefaultValue = "false",
            Description = "Shows the validation messages of the cascading EditContext for the transfer list under it, where ErrorMessage goes, while there is no ErrorMessage of the app's own.",
        },
        new()
        {
            Name = "SourceFooterTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "What stands under the list of what can still be chosen.",
        },
        new()
        {
            Name = "SourceTitle",
            Type = "string?",
            DefaultValue = "null",
            Description = "The title of the list of what can still be chosen, which also names it to a screen reader. Without it, the SourceTitle of Strings: Available.",
        },
        new()
        {
            Name = "Strings",
            Type = "BitTransferListStrings?",
            DefaultValue = "null",
            Description = "The words of the transfer list, to translate or reword them.",
            LinkType = LinkType.Link,
            Href = "#strings",
        },
        new()
        {
            Name = "Styles",
            Type = "BitTransferListClassStyles?",
            DefaultValue = "null",
            Description = "Custom CSS styles for the different parts of the transfer list.",
            LinkType = LinkType.Link,
            Href = "#class-styles",
        },
        new()
        {
            Name = "TargetFooterTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "What stands under the list of the chosen items.",
        },
        new()
        {
            Name = "TargetTitle",
            Type = "string?",
            DefaultValue = "null",
            Description = "The title of the list of the chosen items, which also names it to a screen reader. Without it, the TargetTitle of Strings: Chosen.",
        },
    ];

    private readonly List<ComponentParameter> componentPublicMembers =
    [
        new()
        {
            Name = "FocusAsync",
            Type = "() => ValueTask",
            DefaultValue = "",
            Description = "Moves the focus to the list of what can still be chosen, or to the list of the chosen items when that one is empty.",
        },
    ];

    private readonly List<ComponentSubClass> componentSubClasses =
    [
        new()
        {
            Id = "move-args",
            Title = "BitTransferListMoveArgs<TItem>",
            Description = "The arguments of OnMove: which items moved, and where to.",
            Parameters =
            [
                new() { Name = "Items", Type = "IReadOnlyList<TItem>", DefaultValue = "[]", Description = "The items that move, in the order they had in the list they leave." },
                new() { Name = "To", Type = "BitTransferListSide", DefaultValue = "BitTransferListSide.Source", Description = "The list they move to: Target when they are chosen, and Source when they no longer are.", LinkType = LinkType.Link, Href = "#side-enum" },
            ]
        },
        new()
        {
            Id = "before-move-args",
            Title = "BitTransferListBeforeMoveArgs<TItem>",
            Description = "The arguments of OnBeforeMove, which is asked before items move.",
            Parameters =
            [
                new() { Name = "Cancel", Type = "bool", DefaultValue = "false", Description = "Set to true to leave the items where they are: nothing changes, and OnMove is not raised." },
                new() { Name = "Items", Type = "IReadOnlyList<TItem>", DefaultValue = "[]", Description = "The items that move, in the order they had in the list they leave." },
                new() { Name = "To", Type = "BitTransferListSide", DefaultValue = "BitTransferListSide.Source", Description = "The list they move to: Target when they are chosen, and Source when they no longer are.", LinkType = LinkType.Link, Href = "#side-enum" },
            ]
        },
        new()
        {
            Id = "strings",
            Title = "BitTransferListStrings",
            Description = "The words of the transfer list. An item is selected in a list and chosen once it is in the second one, so a translation needs two words that cannot be taken for each other.",
            Parameters =
            [
                new() { Name = "ItemMovedFormat", Type = "string", DefaultValue = "{0} moved to {1}. {2} chosen.", Description = "Said to screen readers when one item moved: its text ({0}), the list it moved to ({1}) and how many items are chosen now ({2})." },
                new() { Name = "ItemsFormat", Type = "string", DefaultValue = "{0} items", Description = "The count of a list of several items or none ({0}), while none of them is selected." },
                new() { Name = "ItemsMovedFormat", Type = "string", DefaultValue = "{0} items moved to {1}. {2} chosen.", Description = "Said to screen readers when several items moved: how many ({0}), the list they moved to ({1}) and how many items are chosen now ({2})." },
                new() { Name = "ItemText", Type = "string", DefaultValue = "1 item", Description = "The count of a list of a single item, while it is not selected. It also stands for an item with no text of its own in ItemMovedFormat." },
                new() { Name = "MoveAllFormat", Type = "string", DefaultValue = "Move all to {0}", Description = "The button that moves every item to a list ({0}, its title)." },
                new() { Name = "MoveFormat", Type = "string", DefaultValue = "Move to {0}", Description = "The button that moves the selected items to a list ({0}, its title)." },
                new() { Name = "SelectAllFormat", Type = "string", DefaultValue = "Select all in {0}", Description = "The check box that selects every item of a list ({0}, its title)." },
                new() { Name = "SelectedFormat", Type = "string", DefaultValue = "{0} of {1} selected", Description = "The count of a list while some of its items are selected: how many ({0}) of how many ({1})." },
                new() { Name = "SourceTitle", Type = "string", DefaultValue = "Available", Description = "The title of the list of what can still be chosen, unless the transfer list has a SourceTitle." },
                new() { Name = "TargetTitle", Type = "string", DefaultValue = "Chosen", Description = "The title of the list of what has been chosen, unless the transfer list has a TargetTitle." },
            ]
        },
        new()
        {
            Id = "class-styles",
            Title = "BitTransferListClassStyles",
            Parameters =
            [
                new() { Name = "Root", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the root element of the BitTransferList." },
                new() { Name = "Label", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the label of the BitTransferList." },
                new() { Name = "Body", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the element that lays out the two panels and the buttons between them." },
                new() { Name = "Panel", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for each of the two panels: a list with its header and its footer." },
                new() { Name = "Header", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the header of each panel." },
                new() { Name = "SelectAll", Type = "BitCheckboxClassStyles?", DefaultValue = "null", Description = "Custom CSS classes/styles for the check box that selects every item of a list.", LinkType = LinkType.Link, Href = "/components/checkbox/#class-styles" },
                new() { Name = "Title", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the title of each list." },
                new() { Name = "Count", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the count of each list." },
                new() { Name = "ListBox", Type = "BitListBoxClassStyles?", DefaultValue = "null", Description = "Custom CSS classes/styles for the two lists and the parts of their items.", LinkType = LinkType.Link, Href = "/components/listbox/#class-styles" },
                new() { Name = "Footer", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the footer of each panel." },
                new() { Name = "Actions", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the element that holds the move buttons." },
                new() { Name = "MoveButton", Type = "BitButtonClassStyles?", DefaultValue = "null", Description = "Custom CSS classes/styles for each of the move buttons.", LinkType = LinkType.Link, Href = "/components/button/#class-styles" },
                new() { Name = "ErrorMessage", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the error message of the BitTransferList." },
            ]
        },
    ];

    private readonly List<ComponentSubEnum> componentSubEnums =
    [
        new()
        {
            Id = "side-enum",
            Name = "BitTransferListSide",
            Description = "One of the two lists of a transfer list.",
            Items =
            [
                new() { Name = "Source", Value = "0", Description = "The list of the items that can still be chosen." },
                new() { Name = "Target", Value = "1", Description = "The list of the chosen items, which are the value of the transfer list." },
            ]
        },
    ];

    private readonly List<ComponentCssVariable> componentCssVariables =
    [
        new() { Name = "--bit-TransferList-gap", DefaultValue = "spacing(1.5)", Description = "Space between the lists and the buttons." },
        new() { Name = "--bit-TransferList-list-height", DefaultValue = "spacing(36)", Description = "Height of the two lists. The Height parameter wins over it." },
        new() { Name = "--bit-TransferList-label-color", DefaultValue = "var(--bit-clr-fg-pri)", Description = "Color of the label." },
        new() { Name = "--bit-TransferList-label-font-size", DefaultValue = "var(--bit-tpg-fs-md)", Description = "Text size of the label." },
        new() { Name = "--bit-TransferList-title-color", DefaultValue = "var(--bit-clr-fg-pri)", Description = "Color of the title of a list." },
        new() { Name = "--bit-TransferList-count-color", DefaultValue = "var(--bit-clr-fg-sec)", Description = "Color of the count of a list." },
        new() { Name = "--bit-TransferList-error-color", DefaultValue = "var(--bit-clr-err)", Description = "Color of the error message under the lists. The border of the list of the chosen items keeps the error color of the theme." },
    ];



    private ICollection<int>? basicValue = [6, 1];

    private readonly List<BitListBoxItem<int>> people =
    [
        new() { Text = "Ada Lovelace", Value = 1 },
        new() { Text = "Alan Turing", Value = 2 },
        new() { Text = "Barbara Liskov", Value = 3 },
        new() { Text = "Dennis Ritchie", Value = 4 },
        new() { Text = "Edsger Dijkstra", Value = 5 },
        new() { Text = "Grace Hopper", Value = 6 },
        new() { Text = "Ken Thompson", Value = 7 },
        new() { Text = "Margaret Hamilton", Value = 8 }
    ];

    private readonly List<BitListBoxItem<string>> columns =
    [
        new() { Text = "Name", Description = "Text", IconName = BitIconName.TextField, Value = "name" },
        new() { Text = "Price", Description = "Number", IconName = BitIconName.NumberField, Value = "price" },
        new() { Text = "Released", Description = "Date", IconName = BitIconName.Calendar, Value = "released" },
        new() { Text = "Rating", Description = "Number", IconName = BitIconName.FavoriteStar, Value = "rating" },
        new() { Text = "Category", Description = "Text", IconName = BitIconName.Tag, Value = "category" }
    ];

    public class Language
    {
        public string Code { get; set; } = "";
        public string Name { get; set; } = "";
        public int Speakers { get; set; }
    }

    private ICollection<string>? languageCodes = ["fa"];

    private readonly BitListBoxNameSelectors<Language, string> languageSelectors = new()
    {
        Text = { Name = nameof(Language.Name) },
        Value = { Name = nameof(Language.Code) },
        Description = { Selector = l => $"{l.Speakers} million speakers" }
    };

    private readonly List<Language> languages =
    [
        new() { Code = "nl", Name = "Dutch", Speakers = 25 },
        new() { Code = "en", Name = "English", Speakers = 1500 },
        new() { Code = "de", Name = "German", Speakers = 130 },
        new() { Code = "fa", Name = "Persian", Speakers = 110 },
        new() { Code = "es", Name = "Spanish", Speakers = 560 }
    ];

    private readonly List<BitListBoxItem<int>> membersWithOwner =
    [
        new() { Text = "Ada Lovelace", Description = "Owner", Value = 1, IsDisabled = true },
        new() { Text = "Alan Turing", Value = 2 },
        new() { Text = "Barbara Liskov", Value = 3 },
        new() { Text = "Dennis Ritchie", Description = "On leave", Value = 4, IsDisabled = true },
        new() { Text = "Grace Hopper", Value = 6 }
    ];

    private string? eventText;
    private ICollection<int>? limitedValue = [1];

    private void HandleOnBeforeMove(BitTransferListBeforeMoveArgs<BitListBoxItem<int>> args)
    {
        if (args.To is BitTransferListSide.Source) return;

        args.Cancel = (limitedValue?.Count ?? 0) + args.Items.Count > 3;

        if (args.Cancel) eventText = "No more than three can be chosen.";
    }

    private void HandleOnMove(BitTransferListMoveArgs<BitListBoxItem<int>> args)
    {
        eventText = $"{string.Join(", ", args.Items.Select(i => i.Text))} moved to {args.To}.";
    }

    private ICollection<int>? numbersValue = [7, 13];

    private readonly List<BitListBoxItem<int>> numbers =
        [.. Enumerable.Range(1, 60).Select(i => new BitListBoxItem<int> { Text = $"Number {i}", Value = i })];

    public class TeamModel
    {
        [Required(ErrorMessage = "Choose at least one member.")]
        [MaxLength(3, ErrorMessage = "A team has no more than three members.")]
        public ICollection<int>? MemberIds { get; set; }
    }

    private bool submitted;
    private readonly TeamModel validationModel = new();

    private readonly BitTransferListStrings frenchStrings = new()
    {
        SourceTitle = "Disponibles",
        TargetTitle = "Choisis",
        ItemText = "1 élément",
        ItemsFormat = "{0} éléments",
        SelectedFormat = "{0} sur {1} sélectionnés",
        SelectAllFormat = "Tout sélectionner dans {0}",
        MoveFormat = "Déplacer vers {0}",
        MoveAllFormat = "Tout déplacer vers {0}",
        ItemMovedFormat = "{0} déplacé vers {1}. {2} choisis.",
        ItemsMovedFormat = "{0} éléments déplacés vers {1}. {2} choisis."
    };

    private readonly BitTransferListStrings rtlStrings = new()
    {
        SourceTitle = "موجود",
        TargetTitle = "انتخاب‌شده",
        ItemText = "۱ مورد",
        ItemsFormat = "{0} مورد",
        SelectedFormat = "{0} از {1} علامت‌خورده",
        SelectAllFormat = "علامت‌زدن همه در {0}",
        MoveFormat = "انتقال به {0}",
        MoveAllFormat = "انتقال همه به {0}",
        ItemMovedFormat = "{0} به {1} منتقل شد. {2} مورد انتخاب شده است.",
        ItemsMovedFormat = "{0} مورد به {1} منتقل شد. {2} مورد انتخاب شده است."
    };

    private readonly List<BitListBoxItem<int>> rtlPeople =
    [
        new() { Text = "آرش", Value = 1 },
        new() { Text = "بهار", Value = 2 },
        new() { Text = "پویا", Value = 3 },
        new() { Text = "سارا", Value = 4 },
        new() { Text = "نیما", Value = 5 }
    ];
}
