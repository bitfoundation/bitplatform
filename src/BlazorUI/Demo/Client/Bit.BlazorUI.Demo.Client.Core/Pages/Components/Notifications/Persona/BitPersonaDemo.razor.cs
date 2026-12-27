namespace Bit.BlazorUI.Demo.Client.Core.Pages.Components.Notifications.Persona;

public partial class BitPersonaDemo
{
    private readonly List<ComponentParameter> componentParameters =
    [
        new()
        {
            Name = "ActionButtonTitle",
            Type = "string",
            DefaultValue = "Edit image",
            Description = "The title of the action button (tooltip).",
        },
        new()
        {
            Name = "ActionIcon",
            Type = "BitIconInfo?",
            DefaultValue = "null",
            Description = "Icon for the icon button of the custom action using BitIconInfo. Takes precedence over ActionIconName when both are set.",
            LinkType = LinkType.Link,
            Href = "#bit-icon-info",
        },
        new()
        {
            Name = "ActionIconName",
            Type = "string?",
            DefaultValue = "null",
            Description = "Icon name for the icon button of the custom action.",
        },
        new()
        {
            Name = "ActionTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "Custom template replacing the default action button.",
        },
        new()
        {
            Name = "Active",
            Type = "bool",
            DefaultValue = "false",
            Description = "Marks the persona as active, which decorates its coin according to ActiveAppearance.",
        },
        new()
        {
            Name = "ActiveAppearance",
            Type = "BitPersonaActiveAppearance?",
            DefaultValue = "null",
            Description = "How the coin is decorated while Active is true. The default is a ring.",
            LinkType = LinkType.Link,
            Href = "#active-appearance-enum",
        },
        new()
        {
            Name = "AllowPhoneInitials",
            Type = "bool",
            DefaultValue = "false",
            Description = "Whether initials are derived from names that carry no letters at all - a phone number, an order id, a project named after a number sequence. Such a name otherwise falls back to the coin icon.",
        },
        new()
        {
            Name = "AutoCoinColor",
            Type = "bool",
            DefaultValue = "false",
            Description = "If true, automatically generates a stable coin background color derived from CoinColorSeed, ImageInitials or PrimaryText. Only takes effect when CoinColor is not explicitly set. The picked color counts as a choice, like an explicit CoinColor: it wins over the --bit-Persona-coin-background, --bit-Persona-coin-color, --bit-Persona-coin-foreground and --bit-Persona-ring-color variables.",
        },
        new()
        {
            Name = "AutoCoinColors",
            Type = "IEnumerable<BitColor>?",
            DefaultValue = "null",
            Description = "The colors AutoCoinColor is allowed to pick from, in place of the built-in set. An empty or null value falls back to the built-in set.",
            LinkType = LinkType.Link,
            Href = "#color-enum",
        },
        new()
        {
            Name = "Classes",
            Type = "BitPersonaClassStyles",
            DefaultValue = "null",
            Description = "Custom CSS classes for different parts of the BitPersona component.",
            Href = "#persona-class-styles",
            LinkType = LinkType.Link
        },
        new()
        {
            Name = "CoinColor",
            Type = "BitColor?",
            DefaultValue = "null",
            Description = "The background color when the user's initials are displayed. An explicit value wins over the --bit-Persona-coin-background, --bit-Persona-coin-color, --bit-Persona-coin-foreground and --bit-Persona-ring-color variables; left unset (and with AutoCoinColor off), the coin is Info unless they say otherwise.",
            LinkType = LinkType.Link,
            Href = "#color-enum",
        },
        new()
        {
            Name = "CoinColorSeed",
            Type = "string?",
            DefaultValue = "null",
            Description = "The text AutoCoinColor hashes to pick a coin color, so the color follows the identity of the person rather than the name being displayed. Falls back to ImageInitials and then PrimaryText.",
        },
        new()
        {
            Name = "CoinIcon",
            Type = "BitIconInfo?",
            DefaultValue = "null",
            Description = "The icon rendered inside the coin in place of the initials. Takes precedence over CoinIconName when both are set.",
            LinkType = LinkType.Link,
            Href = "#bit-icon-info",
        },
        new()
        {
            Name = "CoinIconName",
            Type = "string?",
            DefaultValue = "null",
            Description = "The name of the icon rendered inside the coin in place of the initials.",
        },
        new()
        {
            Name = "CoinSize",
            Type = "int?",
            DefaultValue = "null",
            Description = "Optional custom persona coin size in pixel.",
        },
        new()
        {
            Name = "CoinTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "Custom persona coin's image template.",
        },
        new()
        {
            Name = "CoinVariant",
            Type = "BitVariant?",
            DefaultValue = "null",
            Description = "The variant of the coin.",
            LinkType = LinkType.Link,
            Href = "#variant-enum",
        },
        new()
        {
            Name = "FullWidth",
            Type = "bool",
            DefaultValue = "false",
            Description = "Renders the persona in full width of its container element.",
        },
        new()
        {
            Name = "HidePersonaDetails",
            Type = "bool",
            DefaultValue = "false",
            Description = "Whether to not render persona details, and just render the persona image/initials.",
        },
        new()
        {
            Name = "Href",
            Type = "string?",
            DefaultValue = "null",
            Description = "The url the coin navigates to, which renders it as a link (an anchor element) instead of a plain box.",
        },
        new()
        {
            Name = "ImageAlt",
            Type = "string?",
            DefaultValue = "null",
            Description = "Alt text of the picture. Unset, the picture is decorative (an empty alt), since the name beside it already says who this is.",
        },
        new()
        {
            Name = "ImageAttributes",
            Type = "Dictionary<string, object>",
            DefaultValue = "new Dictionary<string, object>()",
            Description = "Captures additional HTML attributes to be applied to the rendered img element of the coin (crossorigin, referrerpolicy, decoding, fetchpriority, draggable, ...).",
        },
        new()
        {
            Name = "ImageFadeIn",
            Type = "bool",
            DefaultValue = "false",
            Description = "Fades the picture in once it has loaded, instead of letting it appear the instant the last byte arrives.",
        },
        new()
        {
            Name = "ImageInitials",
            Type = "string?",
            DefaultValue = "null",
            Description = "The user's initials to display in the image area when there is no image. When it is not set, the initials are derived from PrimaryText.",
        },
        new()
        {
            Name = "ImageLoading",
            Type = "BitImageLoading?",
            DefaultValue = "null",
            Description = "Specifies the loading behavior of the image. Maps to the HTML loading attribute (e.g., \"lazy\" or \"eager\").",
            LinkType = LinkType.Link,
            Href = "#image-loading-enum"
        },
        new()
        {
            Name = "ImageOverlayTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "Custom template for the overlay a clickable coin reveals.",
        },
        new()
        {
            Name = "ImageOverlayText",
            Type = "string",
            DefaultValue = "Edit image",
            Description = "The text of the image overlay.",
        },
        new()
        {
            Name = "ImageSizes",
            Type = "string?",
            DefaultValue = "null",
            Description = "The set of media conditions that tells the browser which of the ImageSrcSet candidates to pick. Maps to the HTML img sizes attribute.",
        },
        new()
        {
            Name = "ImageSrcSet",
            Type = "string?",
            DefaultValue = "null",
            Description = "A set of image source URLs for different display densities or sizes. Maps to the HTML img srcset attribute. A coin given nothing but this still shows a picture: ImageUrl is only the source the browser falls back to.",
        },
        new()
        {
            Name = "ImageUrl",
            Type = "string?",
            DefaultValue = "null",
            Description = "Url to the image to use, should be a square aspect ratio and big enough to fit in the image area.",
        },
        new()
        {
            Name = "Inactive",
            Type = "bool",
            DefaultValue = "false",
            Description = "Marks the persona as one of the people a view is not about, which shrinks its coin slightly and fades it back. Ignored while Active is true.",
        },
        new()
        {
            Name = "OnActionClick",
            Type = "EventCallback<MouseEventArgs>",
            DefaultValue = "null",
            Description = "Callback for the persona custom action.",
        },
        new()
        {
            Name = "OnImageClick",
            Type = "EventCallback<MouseEventArgs>",
            DefaultValue = "null",
            Description = "Callback for when the image clicked. Assigning it renders the coin as a real button element, so it is announced as one, takes the focus, answers Enter and Space, and goes inert with the rest of the persona when it is disabled.",
        },
        new()
        {
            Name = "OnImageError",
            Type = "EventCallback<ErrorEventArgs>",
            DefaultValue = "null",
            Description = "Callback for when the image fails to load.",
        },
        new()
        {
            Name = "OnImageLoad",
            Type = "EventCallback<ProgressEventArgs>",
            DefaultValue = "null",
            Description = "Callback for when the image successfully loads.",
        },
        new()
        {
            Name = "OptionalText",
            Type = "string?",
            DefaultValue = "null",
            Description = "Optional text to display, usually a custom message set. The optional text will only be shown when using size100 or size120.",
        },
        new()
        {
            Name = "OptionalTextTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "Custom optional text template.",
        },
        new()
        {
            Name = "Presence",
            Type = "BitPersonaPresence",
            LinkType = LinkType.Link,
            Href = "#presence-enum",
            DefaultValue = "BitPersonaPresence.None",
            Description = "Presence of the person to display - will not display presence if undefined.",
        },
        new()
        {
            Name = "PresenceIcon",
            Type = "BitIconInfo?",
            DefaultValue = "null",
            Description = "The icon rendered inside the presence dot of the current Presence, for a persona that shows a single status and needs no map of all of them. A matching entry of PresenceIcons or PresenceIconNames takes precedence over it.",
            LinkType = LinkType.Link,
            Href = "#bit-icon-info",
        },
        new()
        {
            Name = "PresenceIconName",
            Type = "string?",
            DefaultValue = "null",
            Description = "The name of the icon rendered inside the presence dot of the current Presence. Ignored when PresenceIcon is set.",
        },
        new()
        {
            Name = "PresenceIconNames",
            Type = "Dictionary<BitPersonaPresence, string>?",
            DefaultValue = "null",
            Description = "The icon names to be used for the presence status.",
        },
        new()
        {
            Name = "PresenceIcons",
            Type = "Dictionary<BitPersonaPresence, BitIconInfo>?",
            DefaultValue = "null",
            Description = "The icons to be used for the presence status with BitIconInfo. Takes precedence over PresenceIconNames when both are set.",
            LinkType = LinkType.Link,
            Href = "#bit-icon-info",
        },
        new()
        {
            Name = "PresenceTitle",
            Type = "string?",
            DefaultValue = "null",
            Description = "Presence title to be shown as a tooltip on hover over the presence icon.",
        },
        new()
        {
            Name = "PresenceTitles",
            Type = "Dictionary<BitPersonaPresence, string>?",
            DefaultValue = "null",
            Description = "The titles to be shown as a tooltip on hover over the presence dot, one per status. The matching entry also becomes the accessible name of the dot and takes precedence over PresenceTitle.",
        },
        new()
        {
            Name = "PrimaryText",
            Type = "string?",
            DefaultValue = "null",
            Description = "Primary text to display, usually the name of the person.",
        },
        new()
        {
            Name = "PrimaryTextTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "Custom primary text template.",
        },
        new()
        {
            Name = "Rel",
            Type = "BitLinkRels?",
            DefaultValue = "null",
            Description = "Sets the rel attribute of the coin when Href renders it as a link. When Target is _blank, noopener is added to it, unless it already says NoOpener, NoReferrer or Opener.",
            LinkType = LinkType.Link,
            Href = "#link-rels-enum",
        },
        new()
        {
            Name = "Reversed",
            Type = "bool",
            DefaultValue = "false",
            Description = "Puts the coin after the texts instead of before them (under them while Vertical is set).",
        },
        new()
        {
            Name = "SecondaryText",
            Type = "string?",
            DefaultValue = "null",
            Description = "Secondary text to display, usually the role of the user.",
        },
        new()
        {
            Name = "SecondaryTextTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "Custom secondary text template.",
        },
        new()
        {
            Name = "Shape",
            Type = "BitShape?",
            DefaultValue = "null",
            Description = "The outline of the coin: a circle (Pill, the default), a rounded square (Rounded) or a sharp one (Square). Circle is not honoured, since the coin already has the proportions it would ask for, and falls back to the default. Supersedes Squared, and wins over it when both are set. An explicit value wins over --bit-Persona-coin-radius; left unset (and with Squared off), the coin is a circle unless it says otherwise.",
            LinkType = LinkType.Link,
            Href = "#shape-enum",
        },
        new()
        {
            Name = "ShowDefaultPresenceIcons",
            Type = "bool",
            DefaultValue = "false",
            Description = "Puts the built-in glyph of each status in the presence dot (a check for Online, a clock for Away, ...), so the statuses differ by shape as well as color. Busy stays a plain disc and Dnd keeps its bar; a glyph of your own takes precedence, and none is drawn under 40px.",
        },
        new()
        {
            Name = "ShowInitialsUntilImageLoads",
            Type = "bool",
            DefaultValue = "false",
            Description = "If true renders the initials while the image is loading. This only applies when an imageUrl is provided. The initials sit behind the picture and go once it has loaded, or once its fade is over with ImageFadeIn.",
        },
        new()
        {
            Name = "ShowOverflowTooltip",
            Type = "bool",
            DefaultValue = "true",
            Description = "Whether each of the four detail texts carries itself as a native tooltip, for reading the part of it that the row had to clip.",
        },
        new()
        {
            Name = "ShowSecondaryText",
            Type = "bool",
            DefaultValue = "false",
            Description = "Shows the secondary text at every size, including the small ones that normally leave no room for it.",
        },
        new()
        {
            Name = "Size",
            Type = "BitPersonaSize",
            DefaultValue = "BitPersonaSize.Size48",
            LinkType = LinkType.Link,
            Href = "#persona-size-enum",
            Description = "Decides the size of the control. A value given in the markup or by a BitPersonaParams ancestor (Size48 included) wins over --bit-Persona-gap, --bit-Persona-ring-gap and --bit-Persona-ring-width; left unset, those variables restyle it.",
        },
        new()
        {
            Name = "Squared",
            Type = "bool",
            DefaultValue = "false",
            Description = "If true, renders the coin with a rounded square shape instead of the default circular shape. This is the shorthand for Shape=Rounded; a Shape of its own takes precedence over it. Like an explicit Shape, it wins over --bit-Persona-coin-radius.",
        },
        new()
        {
            Name = "Styles",
            Type = "BitPersonaClassStyles",
            DefaultValue = "null",
            Description = "Custom CSS styles for different parts of the BitPersona component.",
            Href = "#persona-class-styles",
            LinkType = LinkType.Link
        },
        new()
        {
            Name = "Target",
            Type = "string?",
            DefaultValue = "null",
            Description = "Sets the target attribute of the coin when Href renders it as a link.",
        },
        new()
        {
            Name = "TertiaryText",
            Type = "string?",
            DefaultValue = "null",
            Description = "Tertiary text to display, usually the status of the user. The tertiary text will only be shown when using size72, size100 or size120.",
        },
        new()
        {
            Name = "TertiaryTextTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "Custom tertiary text template.",
        },
        new()
        {
            Name = "Unknown",
            Type = "bool",
            DefaultValue = "false",
            Description = "If true, show the special coin for unknown persona. It shows an icon in place of the initials, and takes precedence over the image and the initials.",
        },
        new()
        {
            Name = "UnknownIcon",
            Type = "BitIconInfo?",
            DefaultValue = "null",
            Description = "Icon for the unknown persona coin using BitIconInfo. Takes precedence over UnknownIconName when both are set.",
            LinkType = LinkType.Link,
            Href = "#bit-icon-info",
        },
        new()
        {
            Name = "UnknownIconName",
            Type = "string?",
            DefaultValue = "null",
            Description = "Icon name for the unknown persona coin.",
        },
        new()
        {
            Name = "Vertical",
            Type = "bool",
            DefaultValue = "false",
            Description = "Stacks the coin over the details and centers both, for cards and tiles. Combined with Reversed it puts the details over the coin.",
        },
    ];

    private readonly List<ComponentCssVariable> componentCssVariables =
    [
        new()
        {
            Name = "--bit-Persona-surface-color",
            DefaultValue = "--bit-clr-bg-pri",
            Description = "Surface the persona sits on: the Active ring's gap and the inside of the hollow Offline and Blocked dots are cut in it. Set it once for a persona on a tinted card or a dark header.",
        },
        new()
        {
            Name = "--bit-Persona-gap",
            DefaultValue = "spacing(1.5) (Size48's)",
            Description = "Room between the coin and the details. The Size parameter wins over it.",
        },
        new()
        {
            Name = "--bit-Persona-primary-color",
            DefaultValue = "--bit-clr-fg-pri",
            Description = "Text of the primary row.",
        },
        new()
        {
            Name = "--bit-Persona-primary-font-weight",
            DefaultValue = "--bit-tpg-fw-regular",
            Description = "Weight of the primary row.",
        },
        new()
        {
            Name = "--bit-Persona-secondary-color",
            DefaultValue = "--bit-clr-fg-sec",
            Description = "Text of the secondary, tertiary and optional rows.",
        },
        new()
        {
            Name = "--bit-Persona-disabled-color",
            DefaultValue = "--bit-clr-fg-dis",
            Description = "Text of every row when Disabled is true.",
        },
        new()
        {
            Name = "--bit-Persona-coin-background",
            DefaultValue = "--bit-clr-inf",
            Description = "Fill of the coin (the edge of an Outline one), and the color of the Active ring. The CoinColor and AutoCoinColor parameters win over it.",
        },
        new()
        {
            Name = "--bit-Persona-coin-color",
            DefaultValue = "--bit-clr-inf-text",
            Description = "Initials and coin icon of a Fill coin. The CoinColor and AutoCoinColor parameters win over it.",
        },
        new()
        {
            Name = "--bit-Persona-coin-foreground",
            DefaultValue = "--bit-clr-inf-fg",
            Description = "Initials and coin icon of an Outline or a Text coin, which are read on the page rather than over the fill. The CoinColor and AutoCoinColor parameters win over it.",
        },
        new()
        {
            Name = "--bit-Persona-coin-radius",
            DefaultValue = "50%",
            Description = "Corner radius of the coin and of its overlay. The Shape and Squared parameters win over it.",
        },
        new()
        {
            Name = "--bit-Persona-overlay-background",
            DefaultValue = "The coin background",
            Description = "Fill of the overlay a clickable coin reveals on hover and focus.",
        },
        new()
        {
            Name = "--bit-Persona-overlay-color",
            DefaultValue = "The coin color",
            Description = "Text of that overlay.",
        },
        new()
        {
            Name = "--bit-Persona-focus-color",
            DefaultValue = "--bit-clr-pri-focus",
            Description = "Focus ring of a clickable or link coin and of the action button. While it is unset, the focus ring is the library's own --bit-shd-focus-ring, so replacing that token re-shapes it too.",
        },
        new()
        {
            Name = "--bit-Persona-action-background",
            DefaultValue = "--bit-clr-bg-pri",
            Description = "Surface of the action button OnActionClick adds.",
        },
        new()
        {
            Name = "--bit-Persona-action-color",
            DefaultValue = "--bit-clr-fg-pri",
            Description = "Glyph of that action button.",
        },
        new()
        {
            Name = "--bit-Persona-action-hover-background",
            DefaultValue = "--bit-Persona-action-background, else --bit-clr-bg-pri-hover",
            Description = "Surface of the action button while hovered; a custom action background keeps itself on hover unless this is set too.",
        },
        new()
        {
            Name = "--bit-Persona-presence-border-color",
            DefaultValue = "--bit-clr-brd-sec",
            Description = "Ring the presence dot is cut out of; match it to the surface the persona sits on.",
        },
        new()
        {
            Name = "--bit-Persona-presence-icon-color",
            DefaultValue = "The status's paired text color (the stroke color on the hollow Offline and Blocked dots)",
            Description = "Glyph a presence icon puts inside the presence dot, and the bar across the Dnd dot.",
        },
        new()
        {
            Name = "--bit-Persona-presence-online-color",
            DefaultValue = "--bit-clr-suc",
            Description = "Fill of the Online dot.",
        },
        new()
        {
            Name = "--bit-Persona-presence-away-color",
            DefaultValue = "--bit-clr-wrn",
            Description = "Fill of the Away dot.",
        },
        new()
        {
            Name = "--bit-Persona-presence-busy-color",
            DefaultValue = "--bit-clr-err",
            Description = "Fill of the Busy dot.",
        },
        new()
        {
            Name = "--bit-Persona-presence-dnd-color",
            DefaultValue = "--bit-clr-err",
            Description = "Fill of the Dnd dot; the bar across it takes --bit-Persona-presence-icon-color.",
        },
        new()
        {
            Name = "--bit-Persona-presence-out-of-office-color",
            DefaultValue = "--bit-clr-swr",
            Description = "Fill of the OutOfOffice dot.",
        },
        new()
        {
            Name = "--bit-Persona-presence-unknown-color",
            DefaultValue = "--bit-clr-fg-ter",
            Description = "Fill of the Unknown dot.",
        },
        new()
        {
            Name = "--bit-Persona-presence-offline-color",
            DefaultValue = "--bit-clr-ntr-gray110",
            Description = "Stroke of the hollow Offline dot.",
        },
        new()
        {
            Name = "--bit-Persona-presence-blocked-color",
            DefaultValue = "--bit-clr-err",
            Description = "Stroke of the hollow Blocked dot.",
        },
        new()
        {
            Name = "--bit-Persona-ring-color",
            DefaultValue = "The coin background",
            Description = "Ring of an Active coin (Ring and RingShadow). The CoinColor and AutoCoinColor parameters win over it.",
        },
        new()
        {
            Name = "--bit-Persona-ring-width",
            DefaultValue = "2px (Size48's)",
            Description = "Width of that ring. The Size parameter wins over it.",
        },
        new()
        {
            Name = "--bit-Persona-ring-gap",
            DefaultValue = "2px (Size48's)",
            Description = "Gap between the coin and that ring. The Size parameter wins over it.",
        },
        new()
        {
            Name = "--bit-Persona-ring-gap-color",
            DefaultValue = "--bit-Persona-surface-color",
            Description = "Color the gap is cut in, when it has to differ from the surface color.",
        },
        new()
        {
            Name = "--bit-Persona-active-shadow",
            DefaultValue = "--bit-shd-card",
            Description = "Shadow of an Active coin (Shadow and RingShadow).",
        },
        new()
        {
            Name = "--bit-Persona-inactive-opacity",
            DefaultValue = "0.8",
            Description = "Opacity of an Inactive coin.",
        },
        new()
        {
            Name = "--bit-Persona-inactive-scale",
            DefaultValue = "0.875",
            Description = "Scale of an Inactive coin.",
        },
    ];

    private readonly List<ComponentSubClass> componentSubClasses =
    [
        new()
        {
            Id = "persona-class-styles",
            Title = "BitPersonaClassStyles",
            Parameters =
            [
                new()
                {
                    Name = "Root",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the root element of the BitPersona."
                },
                new()
                {
                    Name = "CoinContainer",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the coin container of the BitPersona."
                },
                new()
                {
                    Name = "PresentationIcon",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the presentation icon of the BitPersona."
                },
                new()
                {
                    Name = "Presentation",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the presence dot of the BitPersona at Size8. Kept for backward compatibility - Presence is applied to the dot at every size and is what new code should use."
                },
                new()
                {
                    Name = "ImageContainer",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the image container of the BitPersona."
                },
                new()
                {
                    Name = "UnknownIcon",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the unknown icon of the BitPersona."
                },
                new()
                {
                    Name = "CoinIcon",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the coin icon of the BitPersona, which is the icon shown inside the coin in place of the initials."
                },
                new()
                {
                    Name = "ImageOverlay",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the image overlay of the BitPersona."
                },
                new()
                {
                    Name = "ImageOverlayText",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the image overlay text of the BitPersona."
                },
                new()
                {
                    Name = "Initials",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the initials of the BitPersona."
                },
                new()
                {
                    Name = "Image",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the image of the BitPersona."
                },
                new()
                {
                    Name = "ActionButton",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the action button of the BitPersona."
                },
                new()
                {
                    Name = "ActionButtonIcon",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the action button icon of the BitPersona."
                },
                new()
                {
                    Name = "Presence",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the presence dot of the BitPersona."
                },
                new()
                {
                    Name = "DetailsContainer",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the details container of the BitPersona."
                },
                new()
                {
                    Name = "PrimaryTextContainer",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the primary text container of the BitPersona."
                },
                new()
                {
                    Name = "SecondaryTextContainer",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the secondary text container of the BitPersona."
                },
                new()
                {
                    Name = "TertiaryTextContainer",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the tertiary text container of the BitPersona."
                },
                new()
                {
                    Name = "OptionalTextContainer",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the optional text container of the BitPersona."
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
                   Description = @"Gets or sets the name of the icon. 
                                   For external icons, this can be the full CSS class name if ""BaseClass"" and ""Prefix"" are empty."
               },
               new()
               {
                   Name = "BaseClass",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = @"Gets or sets the base CSS class for the icon.
                                   For external icon libraries like FontAwesome, you might set this to ""fa"" or leave empty."
               },
               new()
               {
                   Name = "Prefix",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = @"Gets or sets the CSS class prefix used before the icon name.
                                   For external icon libraries, you might set this to ""fa-"" or leave empty."
               },
            ]
        }
    ];

    private readonly List<ComponentSubEnum> componentSubEnums =
    [
        new()
        {
            Id = "presence-enum",
            Name = "BitPersonaPresence",
            Description = "The availability of the person a BitPersona represents, shown as a dot on the coin.",
            Items =
            [
                new()
                {
                    Name = "None",
                    Description = "No presence is known or worth showing, so no dot is rendered at all.",
                    Value = "0",
                },
                new()
                {
                    Name = "Offline",
                    Description = "The person is signed out.",
                    Value = "1",
                },
                new()
                {
                    Name = "Online",
                    Description = "The person is signed in and available.",
                    Value = "2",
                },
                new()
                {
                    Name = "Away",
                    Description = "The person is signed in but idle.",
                    Value = "3",
                },
                new()
                {
                    Name = "Dnd",
                    Description = "The person has asked not to be interrupted.",
                    Value = "4",
                },
                new()
                {
                    Name = "Blocked",
                    Description = "The person cannot be reached from here.",
                    Value = "5",
                },
                new()
                {
                    Name = "Busy",
                    Description = "The person is signed in and occupied.",
                    Value = "6",
                },
                new()
                {
                    Name = "OutOfOffice",
                    Description = "The person is away from work for an extended period.",
                    Value = "7",
                },
                new()
                {
                    Name = "Unknown",
                    Description = "The presence of the person could not be determined.",
                    Value = "8",
                },
            ]
        },
        new()
        {
            Id = "persona-size-enum",
            Name = "BitPersonaSize",
            Items =
            [
                new()
                {
                    Name = "Size8",
                    Description = "A presence dot and the primary text only, with no coin at all.",
                    Value = "0",
                },
                new()
                {
                    Name = "Size24",
                    Description = "A 24px coin with the primary text.",
                    Value = "1",
                },
                new()
                {
                    Name = "Size32",
                    Description = "A 32px coin with the primary text.",
                    Value = "2",
                },
                new()
                {
                    Name = "Size40",
                    Description = "A 40px coin with the primary and secondary texts.",
                    Value = "3",
                },
                new()
                {
                    Name = "Size48",
                    Description = "A 48px coin with the primary and secondary texts.",
                    Value = "4",
                },
                new()
                {
                    Name = "Size56",
                    Description = "A 56px coin with the primary and secondary texts.",
                    Value = "5",
                },
                new()
                {
                    Name = "Size72",
                    Description = "A 72px coin with the primary, secondary and tertiary texts.",
                    Value = "6",
                },
                new()
                {
                    Name = "Size100",
                    Description = "A 100px coin with all four texts.",
                    Value = "7",
                },
                new()
                {
                    Name = "Size120",
                    Description = "A 120px coin with all four texts.",
                    Value = "8",
                }
            ]
        },
        DemoSharedEnums.BitColor(),
        DemoSharedEnums.BitShape(),
        new()
        {
            Id = "active-appearance-enum",
            Name = "BitPersonaActiveAppearance",
            Description = "Determines how the coin of a BitPersona is decorated while the persona is active.",
            Items =
            [
                new()
                {
                    Name = "Ring",
                    Description = "Draws a ring around the coin in the coin color, separated from it by a gap in the page background color.",
                    Value = "0",
                },
                new()
                {
                    Name = "Shadow",
                    Description = "Lifts the coin with an elevation shadow.",
                    Value = "1",
                },
                new()
                {
                    Name = "RingShadow",
                    Description = "Combines the ring and the elevation shadow.",
                    Value = "2",
                },
            ]
        },
        DemoSharedEnums.BitVariant(),
        DemoSharedEnums.BitImageLoading(),
        DemoSharedEnums.BitLinkRels(),
    ];



    private int imageClickCount = 0;
    private int actionClickCount = 0;
    private int imageLoadCount = 0;
    private int imageErrorCount = 0;
    private bool isDetailsShown = true;
    private bool isFadeInPersonaShown = true;
    private bool showDefaultPresenceIcons = true;

    private readonly BitPersonaParams[] personaParams =
    [
        new()
        {
            Size = BitPersonaSize.Size40,
            AutoCoinColor = true,
            Shape = BitShape.Rounded,
            ShowDefaultPresenceIcons = true,
            PresenceTitles = new()
            {
                { BitPersonaPresence.Online, "Available" },
                { BitPersonaPresence.Away, "Be right back" },
                { BitPersonaPresence.Busy, "In a call" },
            },
        }
    ];

    private readonly BitColor[] _coinColors = [BitColor.Primary, BitColor.Info, BitColor.Tertiary];

    private readonly Dictionary<BitPersonaPresence, BitIconInfo> _icons = new()
    {
        { BitPersonaPresence.Offline, BitIconInfo.Bi("wifi-off") },
        { BitPersonaPresence.Online, BitIconInfo.Bi("check-circle-fill") },
        { BitPersonaPresence.Away, BitIconInfo.Bi("clock-fill") },
        { BitPersonaPresence.Dnd, BitIconInfo.Bi("dash-circle-fill") },
        { BitPersonaPresence.Blocked, BitIconInfo.Bi("ban") },
        { BitPersonaPresence.Busy, BitIconInfo.Bi("exclamation-circle-fill") },
    };

    private readonly Dictionary<BitPersonaPresence, string> _iconNames = new()
    {
        { BitPersonaPresence.Offline, BitIconName.UnavailableOffline },
        { BitPersonaPresence.Online, BitIconName.SkypeCheck },
        { BitPersonaPresence.Away, BitIconName.SkypeClock },
        { BitPersonaPresence.Dnd, BitIconName.SkypeMinus },
        { BitPersonaPresence.Blocked, BitIconName.BlockedSolid },
        { BitPersonaPresence.Busy, BitIconName.Blocked2Solid },
        { BitPersonaPresence.OutOfOffice, BitIconName.Airplane },
        { BitPersonaPresence.Unknown, BitIconName.StatusCircleQuestionMark },
    };

    private readonly Dictionary<BitPersonaPresence, string> _presenceTitles = new()
    {
        { BitPersonaPresence.Offline, "Signed out" },
        { BitPersonaPresence.Online, "Available" },
        { BitPersonaPresence.Away, "Be right back" },
        { BitPersonaPresence.Dnd, "Do not disturb" },
        { BitPersonaPresence.Blocked, "Blocked" },
        { BitPersonaPresence.Busy, "In a call" },
        { BitPersonaPresence.OutOfOffice, "Out of office" },
        { BitPersonaPresence.Unknown, "Presence unknown" },
    };
}
