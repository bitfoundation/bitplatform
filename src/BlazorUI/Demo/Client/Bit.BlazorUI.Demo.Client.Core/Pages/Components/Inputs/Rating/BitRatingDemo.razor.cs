namespace Bit.BlazorUI.Demo.Client.Core.Pages.Components.Inputs.Rating;

public partial class BitRatingDemo
{
    private readonly List<ComponentParameter> componentParameters =
    [
        new()
        {
            Name = "AllowClear",
            Type = "bool",
            DefaultValue = "false",
            Description = "Lets the current value be cleared, by clicking the item that is already selected or by pressing Delete or Backspace. Clearing sets the value to 0, so it also makes 0 a reachable value the same way AllowZeroStars does.",
        },
        new()
        {
            Name = "AllowZeroStars",
            Type = "bool",
            DefaultValue = "false",
            Description = "Puts the unrated 0 in the range of the rating, so a value of 0 is kept instead of being pulled up to the smallest step and the rating can start empty. The keys that reach the ends of the range - Home and the 0 key - reach it, while the pointer always commits at least one step and Delete stays behind AllowClear.",
        },
        new()
        {
            Name = "AriaLabelFormat",
            Type = "string?",
            DefaultValue = "null",
            Description = "Names each individual rating item - not the rating as a whole - for screen readers. Placeholder {0} is the rating that item stands for, which is its one-based position, and placeholder {1} is the max. Without it an item is named by its ItemTitles tooltip, and failing that by its position in the scale.",
        },
        new()
        {
            Name = "AriaLabelledBy",
            Type = "string?",
            DefaultValue = "null",
            Description = "The id of an element that names the rating as a whole, for a name that is already written somewhere on the page. It wins over every other source of the name, including the visible Label.",
        },
        new()
        {
            Name = "AutoFocus",
            Type = "bool",
            DefaultValue = "false",
            Description = "If true, the rating automatically receives focus when the page renders.",
        },
        new()
        {
            Name = "Classes",
            Type = "BitRatingClassStyles?",
            DefaultValue = "null",
            Description = "Custom CSS classes for different parts of the BitRating.",
            LinkType = LinkType.Link,
            Href = "#rating-class-styles",
        },
        new()
        {
            Name = "Color",
            Type = "BitColor?",
            DefaultValue = "null",
            Description = "The general color of the rating, applied to the filled part of the items. The unfilled part stays neutral so it reads as \"not rated yet\" whichever color is picked. An explicit value wins over the --bit-Rating-* color variables (the fill and its hover, active and focus colors); left unset, the rating is primary unless they say otherwise.",
            LinkType = LinkType.Link,
            Href = "#color-enum",
        },
        new()
        {
            Name = "Description",
            Type = "string?",
            DefaultValue = "null",
            Description = "The hint shown under the items and pointed at by aria-describedby, for the instruction a row of stars cannot give by itself. It describes the rating rather than naming it, so it is announced after the label.",
        },
        new()
        {
            Name = "DescriptionTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "Replaces the Description with custom content, which is still what describes the rating for assistive technologies.",
        },
        new()
        {
            Name = "ErrorMessage",
            Type = "string?",
            DefaultValue = "null",
            Description = "A line under the items, ahead of the description, saying why the value was rejected - by a server, a rule spanning two fields - which marks the rating invalid in the same way Invalid does. The rating is described by it, and a live region announces it the moment it shows up. A rating inside an EditForm already gets its messages from the cascading EditContext, which ShowValidationMessage shows in this same place or ValidationMessage wherever the page puts it.",
        },
        new()
        {
            Name = "ErrorMessageAriaLabel",
            Type = "string?",
            DefaultValue = "null",
            Description = "The text a screen reader is given for a rejection with no text of its own: an ErrorMessageTemplate, in place of the default \"Invalid input\", or the forced Invalid state, which is only announced when this is set. The rating references it through its aria-describedby as well. A plain ErrorMessage is its own text and never uses it.",
        },
        new()
        {
            Name = "ErrorMessageTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "Custom content of the error message, replacing the plain ErrorMessage text and marking the rating invalid in the same way. It is announced through ErrorMessageAriaLabel, or as \"Invalid input\" when that is not set.",
        },
        new()
        {
            Name = "GetAriaLabel",
            Type = "Func<double, double, string>?",
            DefaultValue = "null",
            Description = "Names the rating as a whole from its current value and the max, which arrive as the first and the second argument. It is used whenever AriaLabel is not set, and like that label it wins over the visible Label. A read-only rating has to carry its value in its name, since its items are hidden behind that single name; this is how to word it.",
        },
        new()
        {
            Name = "GetSelectedIcon",
            Type = "Func<int, BitIconInfo?>?",
            DefaultValue = "null",
            Description = "Chooses the selected (filled) icon of each rating item separately, from the one-based position of the item. Returning null falls back to SelectedIcon / SelectedIconName.",
            LinkType = LinkType.Link,
            Href = "#bit-icon-info",
        },
        new()
        {
            Name = "GetUnselectedIcon",
            Type = "Func<int, BitIconInfo?>?",
            DefaultValue = "null",
            Description = "Chooses the unselected (empty) icon of each rating item separately, from the one-based position of the item. Returning null falls back to UnselectedIcon / UnselectedIconName.",
            LinkType = LinkType.Link,
            Href = "#bit-icon-info",
        },
        new()
        {
            Name = "HighlightSelectedOnly",
            Type = "bool",
            DefaultValue = "false",
            Description = "Highlights only the item matching the current value instead of every item up to it, turning the rating into a scale of standalone choices rather than a cumulative one. A fractional value still fills its own item by the fraction it covers.",
        },
        new()
        {
            Name = "Invalid",
            Type = "bool",
            DefaultValue = "false",
            Description = "Marks the value as invalid, giving a value rejected by something other than the cascading EditContext the same look and the same aria-invalid that a failing data annotation gives it. Pair it with ErrorMessage to say what is wrong; a message on its own already implies this state. A read-only rating shows the look without the attribute, which its img role does not support.",
        },
        new()
        {
            Name = "ItemTemplate",
            Type = "RenderFragment<BitRatingItemContext>?",
            DefaultValue = "null",
            Description = "Replaces the default pair of icons of every rating item with custom content. The template draws the item and nothing else: the item keeps its hit area, hover preview, keyboard handling and name, and the drawing is hidden from assistive technologies as the built-in glyphs are.",
            LinkType = LinkType.Link,
            Href = "#rating-item-context",
        },
        new()
        {
            Name = "ItemTitles",
            Type = "IList<string>?",
            DefaultValue = "null",
            Description = "The native tooltips of the rating items, in order, shown when hovering over each one, and used as the accessible name of the item unless AriaLabelFormat overrides it. Items beyond the end of the list simply get no tooltip, and the items of a read-only or disabled rating take no pointer events, so their tooltips never appear there.",
        },
        new()
        {
            Name = "Label",
            Type = "string?",
            DefaultValue = "null",
            Description = "The visible label of the rating, which also becomes its accessible name: a row of stars carries no text of its own, so without a label - or an AriaLabel - the group is announced without saying what is being rated. A required rating marks its label with an asterisk.",
        },
        new()
        {
            Name = "LabelPlacement",
            Type = "BitPlacement?",
            DefaultValue = "null",
            Description = "Where the label sits relative to the items: above them by default, and beside them with Start or End for the compact single-line row.",
            LinkType = LinkType.Link,
            Href = "#placement-enum",
        },
        new()
        {
            Name = "LabelTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "Replaces the Label with custom content, which still names the rating for assistive technologies the same way the plain label does.",
        },
        new()
        {
            Name = "Max",
            Type = "int",
            DefaultValue = "5",
            Description = "Maximum rating, which is also the number of rendered items. Values below 1 are treated as 1.",
        },
        new()
        {
            Name = "NoHoverPreview",
            Type = "bool",
            DefaultValue = "false",
            Description = "Turns off the preview that follows the pointer over the items and shows the value that a click would commit. Only the preview the component paints stops: OnHoverChange goes on reporting the hovered value.",
        },
        new()
        {
            Name = "OnChanging",
            Type = "EventCallback<BitRatingChangeArgs>",
            Description = "Callback invoked before the value of the rating changes, letting the change be cancelled by setting Cancel on the provided args.",
            LinkType = LinkType.Link,
            Href = "#rating-change-args",
        },
        new()
        {
            Name = "OnFocusIn",
            Type = "EventCallback<FocusEventArgs>",
            Description = "Callback for when the rating receives the focus. It reports the focus arriving at the rating as a whole, not at each item, so moving along the scale does not raise it again.",
        },
        new()
        {
            Name = "OnFocusOut",
            Type = "EventCallback<FocusEventArgs>",
            Description = "Callback for when the focus leaves the rating.",
        },
        new()
        {
            Name = "OnHoverChange",
            Type = "EventCallback<double?>",
            Description = "Callback for when the hovered value changes, which is the value a click would commit. It receives null when the pointer leaves the rating, and keeps reporting under NoHoverPreview.",
        },
        new()
        {
            Name = "Precision",
            Type = "double",
            DefaultValue = "1",
            Description = "The smallest change of the value the user can make, as a fraction of a single item. The default of 1 only allows whole items, 0.5 adds halves, 0.1 makes every tenth selectable; anything at or above 1, and anything at or below 0, leaves the items whole. It constrains what the user can pick, not what can be displayed, and it is also the floor of the scale unless AllowZeroStars or AllowClear opens up the unrated 0.",
        },
        new()
        {
            Name = "SelectedIcon",
            Type = "BitIconInfo?",
            DefaultValue = "null",
            Description = "Icon for selected rating elements using external icon libraries (e.g. FontAwesome, Bootstrap Icons). Takes precedence over SelectedIconName when both are set.",
            LinkType = LinkType.Link,
            Href = "#bit-icon-info",
        },
        new()
        {
            Name = "SelectedIconName",
            Type = "string?",
            DefaultValue = "FavoriteStarFill",
            Description = "Custom icon name for selected rating elements (Fluent UI). For external icon libraries, use SelectedIcon instead.",
        },
        new()
        {
            Name = "ShowValidationMessage",
            Type = "bool",
            DefaultValue = "false",
            Description = "Shows the messages the cascading EditContext holds for the bound field under the items, where ErrorMessage goes, so an EditForm needs no ValidationMessage component beside the rating. The rating references them through aria-describedby, so they are read out whenever it is entered; they are not announced as they appear, since a submit validates every field at once. An ErrorMessage or ErrorMessageTemplate of the app's own wins the place while it is set.",
        },
        new()
        {
            Name = "Size",
            Type = "BitSize?",
            DefaultValue = "null",
            Description = "Size of the rating, which scales the item glyphs, the label, the description and the error message together. An explicit value wins over --bit-Rating-size, --bit-Rating-label-font-size and --bit-Rating-description-font-size; left unset, the rating is medium unless they say otherwise.",
            LinkType = LinkType.Link,
            Href = "#size-enum",
        },
        new()
        {
            Name = "Styles",
            Type = "BitRatingClassStyles?",
            DefaultValue = "null",
            Description = "Custom CSS styles for different parts of the BitRating.",
            LinkType = LinkType.Link,
            Href = "#rating-class-styles",
        },
        new()
        {
            Name = "UnselectedIcon",
            Type = "BitIconInfo?",
            DefaultValue = "null",
            Description = "Icon for unselected rating elements using external icon libraries (e.g. FontAwesome, Bootstrap Icons). Takes precedence over UnselectedIconName when both are set.",
            LinkType = LinkType.Link,
            Href = "#bit-icon-info",
        },
        new()
        {
            Name = "UnselectedIconName",
            Type = "string?",
            DefaultValue = "FavoriteStar",
            Description = "Custom icon name for unselected rating elements (Fluent UI). For external icon libraries, use UnselectedIcon instead.",
        },
        new()
        {
            Name = "ValueTextFormat",
            Type = "string?",
            DefaultValue = "null",
            Description = "The format of the spoken form of the current value, where placeholder {0} is the value and placeholder {1} is the max. It is what the live region of an interactive rating announces for a value no radio can carry, and what a read-only rating falls back to when it is given no other label. The default is \"{0} of {1}\".",
        },
        new()
        {
            Name = "Vertical",
            Type = "bool",
            DefaultValue = "false",
            Description = "Stacks the rating items in a column instead of a row, filling from the bottom up so that \"more\" is up, the way the ArrowUp key means more.",
        }
    ];

    private readonly List<ComponentSubClass> componentSubClasses =
    [
        new()
        {
            Id = "rating-class-styles",
            Title = "BitRatingClassStyles",
            Description = "The CSS classes and styles of the individual parts of the BitRating.",
            Parameters =
            [
                new()
                {
                    Name = "Root",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the root element of the rating.",
                },
                new()
                {
                    Name = "LabelContainer",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the container of the label of the rating.",
                },
                new()
                {
                    Name = "Label",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the label of the rating.",
                },
                new()
                {
                    Name = "Description",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the description of the rating.",
                },
                new()
                {
                    Name = "ErrorMessageContainer",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the error message container of the rating.",
                },
                new()
                {
                    Name = "ErrorMessage",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the error message text of the rating.",
                },
                new()
                {
                    Name = "Container",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the container of the rating items.",
                },
                new()
                {
                    Name = "Button",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the button of each rating item, which is the pointer target that holds the glyphs and carries the data-is-current attribute marking the item the shown value lands in.",
                },
                new()
                {
                    Name = "IconContainer",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the rating icon container.",
                },
                new()
                {
                    Name = "SelectedIcon",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the rating selected icon.",
                },
                new()
                {
                    Name = "UnselectedIcon",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the rating unselected icon.",
                }
            ]
        },
        new()
        {
            Id = "rating-change-args",
            Title = "BitRatingChangeArgs",
            Description = "The arguments of the OnChanging callback, which runs before the value of the rating changes.",
            Parameters =
            [
                new()
                {
                    Name = "Value",
                    Type = "double",
                    Description = "The rating value the component is about to move to.",
                },
                new()
                {
                    Name = "OldValue",
                    Type = "double",
                    Description = "The rating value the component is moving away from.",
                },
                new()
                {
                    Name = "Cancel",
                    Type = "bool",
                    DefaultValue = "false",
                    Description = "Set to true to cancel the change and keep the current value of the rating.",
                }
            ]
        },
        new()
        {
            Id = "rating-item-context",
            Title = "BitRatingItemContext",
            Description = "The context passed to the ItemTemplate, describing the rating item being rendered.",
            Parameters =
            [
                new()
                {
                    Name = "Index",
                    Type = "int",
                    Description = "The one-based position of the item in the rating.",
                },
                new()
                {
                    Name = "Max",
                    Type = "int",
                    Description = "The number of items the rating renders.",
                },
                new()
                {
                    Name = "Percentage",
                    Type = "double",
                    Description = "How much of the item is filled, from 0 to 100. A partially filled item is the fractional part of the value.",
                },
                new()
                {
                    Name = "DisplayValue",
                    Type = "double",
                    Description = "The value the item is rendered from, which is the hovered value while a hover preview is active, and the committed value otherwise.",
                },
                new()
                {
                    Name = "Value",
                    Type = "double",
                    Description = "The committed value of the rating, regardless of any hover preview.",
                },
                new()
                {
                    Name = "IsSelected",
                    Type = "bool",
                    Description = "Whether the item is filled at all, meaning its Percentage is greater than zero.",
                },
                new()
                {
                    Name = "IsFull",
                    Type = "bool",
                    Description = "Whether the item is completely filled, meaning its Percentage is 100.",
                },
                new()
                {
                    Name = "IsCurrent",
                    Type = "bool",
                    Description = "Whether this is the item the shown value lands in - the fourth of a 3.5, and the one under the pointer while a hover preview is running. It is the item being picked rather than the exact committed value.",
                }
            ]
        },
        new()
        {
            Id = "bit-icon-info",
            Title = "BitIconInfo",
            Description = "Represents icon information for rendering icons. Supports built-in Fluent UI icons and external icon libraries (FontAwesome, Bootstrap Icons, etc.). Use BitIconInfo.Css(\"fa-solid fa-star\"), BitIconInfo.Fa(\"solid star\"), or BitIconInfo.Bi(\"star-fill\") for external icons.",
            Parameters =
            [
                new()
                {
                    Name = "Name",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Gets or sets the name of the icon.",
                },
                new()
                {
                    Name = "BaseClass",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Gets or sets the base CSS class for the icon. For external icon libraries like FontAwesome, you might set this to \"fa\" or leave empty.",
                },
                new()
                {
                    Name = "Prefix",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Gets or sets the CSS class prefix used before the icon name. For external icon libraries, you might set this to \"fa-\" or leave empty.",
                },
            ]
        }
    ];

    private readonly List<ComponentSubEnum> componentSubEnums =
    [
        DemoSharedEnums.BitSize(description: "Determines the size of the rating items."),
        DemoSharedEnums.BitPlacement(),
        DemoSharedEnums.BitColor()
    ];

    private readonly List<ComponentCssVariable> componentCssVariables =
    [
        new()
        {
            Name = "--bit-Rating-color",
            DefaultValue = "--bit-clr-pri",
            Description = "Color of the filled part of the items. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-Rating-unselected-color",
            DefaultValue = "--bit-clr-fg-ter",
            Description = "Color of the unfilled part of the items, which stays neutral whatever the Color is so that it keeps reading as \"not rated yet\".",
        },
        new()
        {
            Name = "--bit-Rating-hover-color",
            DefaultValue = "--bit-clr-pri-hover",
            Description = "Color of the filled part while the pointer is previewing a value over the items (pointer devices only). The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-Rating-active-color",
            DefaultValue = "--bit-clr-pri-active",
            Description = "Color of the filled part while an item is being pressed, which on a touch device - where there is no hover - is the only feedback a tap gets before the new value lands. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-Rating-focus-color",
            DefaultValue = "--bit-clr-pri-focus",
            Description = "Color of the keyboard focus ring of an item. The Color parameter wins over it. While it is unset, the focus ring is the library's own --bit-shd-focus-ring, so replacing that token re-shapes it too.",
        },
        new()
        {
            Name = "--bit-Rating-disabled-color",
            DefaultValue = "--bit-clr-fg-dis",
            Description = "Color of both parts of the items, and of the label, when Disabled is true.",
        },
        new()
        {
            Name = "--bit-Rating-invalid-color",
            DefaultValue = "--bit-clr-err / --bit-clr-err-focus / --bit-clr-err-fg",
            Description = "Color of both parts of the items, of the focus ring and of the error message while the value is invalid.",
        },
        new()
        {
            Name = "--bit-Rating-size",
            DefaultValue = "--bit-siz-icon-md",
            Description = "Size of the item glyphs. It does not move the label or the description, which have text sizes of their own. The Size parameter wins over it.",
        },
        new()
        {
            Name = "--bit-Rating-target-size",
            DefaultValue = "1.5rem",
            Description = "Smallest pointer target of an item on both axes, which the glyph is centred in - the 24px minimum of WCAG 2.2 (SC 2.5.8). Raise it for the roomier targets of a touch platform, or set it to 0 to shrink the items to the glyph and its padding, for a rating that has to sit inside a line of running text.",
        },
        new()
        {
            Name = "--bit-Rating-padding",
            DefaultValue = "spacing(0.25)",
            Description = "Padding of an item around its glyph, which only widens the item once it exceeds the target size.",
        },
        new()
        {
            Name = "--bit-Rating-gap",
            DefaultValue = "0",
            Description = "Extra room between the items, beyond their own padding.",
        },
        new()
        {
            Name = "--bit-Rating-radius",
            DefaultValue = "--bit-shp-radius-control",
            Description = "Corner radius of an item and of its focus ring.",
        },
        new()
        {
            Name = "--bit-Rating-hover-scale",
            DefaultValue = "1.1",
            Description = "How much the item under the pointer grows, which is the affordance that says the items are there to be pressed. A value of 1 turns it off.",
        },
        new()
        {
            Name = "--bit-Rating-active-scale",
            DefaultValue = "0.9",
            Description = "How much the item being pressed dips - it shrinks rather than grows, since a pointer has already grown it by hovering it. A value of 1 turns it off.",
        },
        new()
        {
            Name = "--bit-Rating-label-color",
            DefaultValue = "--bit-clr-fg-pri",
            Description = "Text color of the label.",
        },
        new()
        {
            Name = "--bit-Rating-label-font-size",
            DefaultValue = "--bit-tpg-fs-sm",
            Description = "Text size of the label. The Size parameter wins over it.",
        },
        new()
        {
            Name = "--bit-Rating-label-font-weight",
            DefaultValue = "--bit-tpg-field-label-font-weight",
            Description = "Text weight of the label.",
        },
        new()
        {
            Name = "--bit-Rating-label-gap",
            DefaultValue = "spacing(1)",
            Description = "Room between the label and the items, and between the items and the lines under them (the error message and the description).",
        },
        new()
        {
            Name = "--bit-Rating-description-color",
            DefaultValue = "--bit-clr-fg-sec",
            Description = "Text color of the description.",
        },
        new()
        {
            Name = "--bit-Rating-description-font-size",
            DefaultValue = "--bit-tpg-fs-xs",
            Description = "Text size of the description and of the error message. The Size parameter wins over it.",
        }
    ];



    private double labelValue = 3;
    private double labelTemplateValue = 4;

    private double verticalValue = 3;
    private double verticalPrecisionValue = 3.5;

    private double halfPrecisionValue = 2.5;
    private double quarterPrecisionValue = 3.25;
    private double exactPrecisionValue = 3.7;

    private double noZeroValue;
    private double noZeroHalfValue;
    private double allowZeroValue;
    private double allowClearValue = 3;

    private double highlightValue = 3;

    private double hoverBoundValue = 3;
    private double? hoverPreviewValue;
    private double noPreviewValue = 2;
    private double? noPreviewHoverValue;
    private readonly string[] ratingWords = ["Not rated yet", "Terrible", "Bad", "Normal", "Good", "Wonderful"];

    private double perItemIconValue = 4;
    private double faceValue = 3;
    private readonly string[] faceIcons =
    [
        BitIconName.EmojiDisappointed,
        BitIconName.Sad,
        BitIconName.EmojiNeutral,
        BitIconName.Emoji,
        BitIconName.Emoji2
    ];

    private double templateValue = 7;
    private double moodValue = 4;
    private readonly string[] moodFaces = ["😖", "😐", "🙂", "😀", "🤩"];

    private double oneWayBinding = 0;
    private double twoWayBinding = 3;

    private double onChangeValue;
    private double onChangingValue = 3;
    private bool changeRejected;
    private bool isFocused;

    private double accessibilityValue = 3;

    private double currentItemValue = 3.5;

    private double scoreValue = 2;
    private readonly string[] scoreWords = ["Unrated", "Poor", "Poor", "Okay", "Great", "Great"];

    private double cascadeValue = 3;
    private readonly BitRatingParams[] ratingParams =
    [
        new()
        {
            ReadOnly = true,
            Precision = 0.5,
            Size = BitSize.Small,
            Color = BitColor.Warning,
            SelectedIconName = BitIconName.HeartFill,
            UnselectedIconName = BitIconName.Heart,
            LabelPlacement = BitPlacement.Start
        }
    ];

    public BitRatingDemoFormModel ValidationModel = new();
    public string? SuccessMessage;
    private double reviewRating = 5;



    private void HandleOnChanging(BitRatingChangeArgs args)
    {
        changeRejected = args.Value < args.OldValue;

        args.Cancel = changeRejected;
    }

    private BitIconInfo GetFaceIcon(int index) => BitIconInfo.Bit(faceIcons[index - 1]);

    private BitColor GetScoreColor() => scoreValue switch
    {
        <= 2 => BitColor.Error,
        <= 3 => BitColor.Warning,
        _ => BitColor.Success
    };

    private BitIconInfo GetScoreIcon(int index) => BitIconInfo.Bit(scoreValue switch
    {
        <= 2 => BitIconName.Sad,
        <= 3 => BitIconName.EmojiNeutral,
        _ => BitIconName.Emoji2
    });

    private string GetRatingAriaLabel(double value, double max) => $"Rated {value} out of {max}";

    private async Task HandleValidSubmit()
    {
        SuccessMessage = "Form Submitted Successfully!";
        await Task.Delay(2000);
        SuccessMessage = string.Empty;
        ValidationModel.Value = default;
        StateHasChanged();
    }

    private void HandleInvalidSubmit()
    {
        SuccessMessage = string.Empty;
    }
}
