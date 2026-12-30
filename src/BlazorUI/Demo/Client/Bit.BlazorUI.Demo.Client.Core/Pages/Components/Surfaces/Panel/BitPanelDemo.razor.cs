namespace Bit.BlazorUI.Demo.Client.Core.Pages.Components.Surfaces.Panel;

public partial class BitPanelDemo
{
    private readonly List<ComponentParameter> componentParameters =
    [
        new()
        {
            Name = "AbsolutePosition",
            Type = "bool",
            DefaultValue = "false",
            Description = "Lays the panel and its overlay out against the nearest positioned ancestor instead of the screen. The page scroll is then left alone; a named scroller is still locked.",
        },
        new()
        {
            Name = "Alert",
            Type = "bool",
            DefaultValue = "false",
            Description = "Reports the panel as an alertdialog instead of a dialog, for urgent content the user has to deal with.",
        },
        new()
        {
            Name = "AutoToggleScroll",
            Type = "bool",
            DefaultValue = "false",
            Description = "Toggles the overflow of the scroller while the panel is open, instead of taking the scroll lock. An AbsolutePosition panel is pushed down by the room the scrollbar gave back.",
        },
        new()
        {
            Name = "Blocking",
            Type = "bool",
            DefaultValue = "false",
            Description = "Keeps a click on the overlay from dismissing the panel. Escape and the swipe are controlled by NoDismissOnEscape and NoSwipe.",
        },
        new()
        {
            Name = "Body",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "Alias of ChildContent, named for the scrolling body between the header and the footer.",
        },
        new()
        {
            Name = "ChildContent",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "The content of the panel.",
        },
        new()
        {
            Name = "Classes",
            Type = "BitPanelClassStyles?",
            DefaultValue = "null",
            Description = "Custom CSS classes for different parts of the panel.",
            Href = "#class-styles",
            LinkType = LinkType.Link,
        },
        new()
        {
            Name = "CloseButtonTitle",
            Type = "string?",
            DefaultValue = "null",
            Description = "The accessible name and tooltip of the close button. Defaults to \"Close\".",
        },
        new()
        {
            Name = "CloseIcon",
            Type = "BitIconInfo?",
            DefaultValue = "null",
            Description = "The icon of the close button from an external icon library, given as its CSS classes. Takes precedence over CloseIconName.",
        },
        new()
        {
            Name = "CloseIconName",
            Type = "string?",
            DefaultValue = "null",
            Description = "The name of the built-in Fluent UI icon of the close button. Defaults to Cancel.",
        },
        new()
        {
            Name = "CloseOnBack",
            Type = "bool",
            DefaultValue = "false",
            Description = "Closes the panel instead of leaving the page when the user goes back, with the browser's Back button or the back gesture of a phone. OnDismissing can refuse it, which keeps the panel and the page; with several open, the last one opened closes, and a modal surface opened over the panel without CloseOnBack holds the press until it is closed. A menu or dropdown open inside the panel closes first. While it is open the panel has an entry of its own in the browser's history. A browser may skip that entry when the user has not touched the page yet, as for a panel opened as the page loads. In an app without an interactive Router, load bit.blazorui.js before Blazor's script.",
        },
        new()
        {
            Name = "Footer",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "The footer of the panel, fixed at its far edge while the body scrolls.",
        },
        new()
        {
            Name = "FooterText",
            Type = "string?",
            DefaultValue = "null",
            Description = "A plain-text footer. Footer takes precedence over it.",
        },
        new()
        {
            Name = "FullSize",
            Type = "bool",
            DefaultValue = "false",
            Description = "Stretches the panel over the whole screen, overriding Size and the size cap.",
        },
        new()
        {
            Name = "GrabberAriaLabelFormat",
            Type = "string?",
            DefaultValue = "null",
            Description = "The name of the grabber of a bottom sheet with more than one snap point, as a composite format string: {0} is the snap point it is at, counted from 1, and {1} how many there are. Defaults to BitStrings.PanelSizeFormat (\"Resize, size {0} of {1}\").",
        },
        new()
        {
            Name = "Header",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "The header of the panel, fixed at the edge it slides in from while the body scrolls. It names the panel for screen readers unless TitleAriaId or AriaLabel is set.",
        },
        new()
        {
            Name = "HeaderText",
            Type = "string?",
            DefaultValue = "null",
            Description = "A plain-text header, rendered as a level-2 heading. Header takes precedence over it.",
        },
        new()
        {
            Name = "IsOpen",
            Type = "bool",
            DefaultValue = "false",
            Description = "Whether the panel is open. Two-way bindable: the panel writes it back when it dismisses itself.",
        },
        new()
        {
            Name = "KeepMounted",
            Type = "bool",
            DefaultValue = "false",
            Description = "Keeps the content in the page after the first opening, hidden while closed, so its state survives a close. Nothing is rendered before the first opening either way.",
        },
        new()
        {
            Name = "ModeFull",
            Type = "bool",
            DefaultValue = "false",
            Description = "Gives the overlay a background that dims the page.",
        },
        new()
        {
            Name = "Modeless",
            Type = "bool",
            DefaultValue = "false",
            Description = "Renders no overlay, so the page stays usable. A modeless panel is not reported as modal, does not trap the focus and does not lock the scroll.",
        },
        new()
        {
            Name = "NoAutoFocus",
            Type = "bool",
            DefaultValue = "false",
            Description = "Leaves the focus where it is when the panel opens. Otherwise the element marked data-autofocus, or the first focusable one, takes it.",
        },
        new()
        {
            Name = "NoDismissOnEscape",
            Type = "bool",
            DefaultValue = "false",
            Description = "Keeps the Escape key from dismissing the panel. OnEscapeKeyDown still fires. An Escape that closes a popup inside the panel (an open dropdown list) never reaches the panel either way.",
        },
        new()
        {
            Name = "NoFocusTrap",
            Type = "bool",
            DefaultValue = "false",
            Description = "Lets Tab leave the open panel. A Modeless panel never traps the focus.",
        },
        new()
        {
            Name = "NoRestoreFocus",
            Type = "bool",
            DefaultValue = "false",
            Description = "Leaves the focus where it is when the panel closes, instead of returning it to the element that had it before the panel opened.",
        },
        new()
        {
            Name = "NoScrollLock",
            Type = "bool",
            DefaultValue = "false",
            Description = "Leaves the page scrolling while the panel is open. Wheel and touch gestures on the overlay are forwarded to the named or app-shell scroller.",
        },
        new()
        {
            Name = "NoSwipe",
            Type = "bool",
            DefaultValue = "false",
            Description = "Turns off the swipe gesture that dismisses the panel. To keep it but exempt one region (a canvas, a sideways-scrolling table), mark that region data-no-swipe instead; fields and mouse text selection are always exempt.",
        },
        new()
        {
            Name = "OnDismiss",
            Type = "EventCallback<MouseEventArgs>",
            Description = "Fires whenever the panel closes: close button, overlay, Escape, swipe, Close/Toggle, or IsOpen set to false from outside. Carries the click where there was one.",
        },
        new()
        {
            Name = "OnDismissing",
            Type = "EventCallback<BitPanelDismissArgs>",
            Description = "Fires before the panel closes itself; set Cancel to keep it open, and read Reason to tell the closings apart. Not raised when IsOpen is set to false from outside.",
            Href = "#dismiss-args",
            LinkType = LinkType.Link,
        },
        new()
        {
            Name = "OnEscapeKeyDown",
            Type = "EventCallback<KeyboardEventArgs>",
            Description = "Fires for every Escape pressed inside the open panel, including the ones NoDismissOnEscape refuses - but not for one that closes a popup inside it.",
        },
        new()
        {
            Name = "OnOpen",
            Type = "EventCallback",
            Description = "Fires when the panel opens.",
        },
        new()
        {
            Name = "OnOverlayClick",
            Type = "EventCallback<MouseEventArgs>",
            Description = "Fires for a click on the overlay, before the panel is dismissed - and for a Blocking panel too.",
        },
        new()
        {
            Name = "OnSwipeEnd",
            Type = "EventCallback<decimal>",
            Description = "Fires when a swipe ends, with the distance along the panel's axis.",
        },
        new()
        {
            Name = "OnSwipeMove",
            Type = "EventCallback<decimal>",
            Description = "Fires while a swipe moves, with the distance along the panel's axis.",
        },
        new()
        {
            Name = "OnSwipeStart",
            Type = "EventCallback<decimal>",
            Description = "Fires when a swipe starts on the panel, with the start coordinate along its axis.",
        },
        new()
        {
            Name = "OnToggle",
            Type = "EventCallback<bool>",
            Description = "Fires when the panel opens or closes, with the new state.",
        },
        new()
        {
            Name = "OnTransitionEnd",
            Type = "EventCallback<bool>",
            Description = "Fires once the panel has finished sliding in or out, with the state it settled in. The other callbacks fire at the start of the movement.",
        },
        new()
        {
            Name = "Placement",
            Type = "BitPlacement?",
            DefaultValue = "null",
            Description = "The edge the panel slides in from; Start and End follow the text direction, Left and Right stay where they are named in both. Center and the two combined values fall back to End. Defaults to End.",
            Href = "#placement-enum",
            LinkType = LinkType.Link,
        },
        new()
        {
            Name = "Role",
            Type = "string?",
            DefaultValue = "null",
            Description = "Replaces the dialog (or alertdialog) role, e.g. complementary or region for a Modeless panel beside the page.",
        },
        new()
        {
            Name = "ScrollerElement",
            Type = "ElementReference?",
            DefaultValue = "null",
            Description = "The scroller to lock while the panel is open, when no selector can reach it. Takes precedence over ScrollerSelector and the BitAppShell scroller.",
        },
        new()
        {
            Name = "ScrollerSelector",
            Type = "string?",
            DefaultValue = "null",
            Description = "The CSS selector of the scroller to lock while the panel is open. Defaults to the BitAppShell scroller, or the page.",
        },
        new()
        {
            Name = "ShowCloseButton",
            Type = "bool",
            DefaultValue = "false",
            Description = "Shows a close button at the end of the header row, or at the top corner beside the content when the panel has no header.",
        },
        new()
        {
            Name = "Size",
            Type = "double?",
            DefaultValue = "null",
            Description = "The size in pixels along the axis the panel slides on (the width at Start/End/Left/Right, the height at Top/Bottom). Unset, the panel fits its content; other units go through --bit-Panel-size or Styles.Container.",
        },
        new()
        {
            Name = "SnapPoint",
            Type = "int?",
            DefaultValue = "null",
            Description = "The index, in SnapPoints, of the height a bottom sheet is at. Two-way bindable: it follows the sheet as it is dragged or moved with its grabber, and setting it moves the sheet. Unset, the sheet opens at the first one.",
        },
        new()
        {
            Name = "SnapPoints",
            Type = "IReadOnlyList<double>?",
            DefaultValue = "null",
            Description = "The heights a panel at the bottom settles at, from the smallest to the largest - a bottom sheet. A value of 1 or less is a fraction of the viewport's height, a larger one pixels. The sheet is dragged between them and settles at the nearest one; dragged below the smallest by more than SwipeTrigger of it, it is dismissed. With two or more it shows a grabber: a tap or Enter moves it to the next height, the arrow keys up and down, Home and End to the smallest and the largest. They take the place of Size and of the cap that leaves a strip of the page showing; read only at the bottom and when not FullSize.",
        },
        new()
        {
            Name = "Styles",
            Type = "BitPanelClassStyles?",
            DefaultValue = "null",
            Description = "Custom CSS styles for different parts of the panel.",
            Href = "#class-styles",
            LinkType = LinkType.Link,
        },
        new()
        {
            Name = "SubtitleAriaId",
            Type = "string?",
            DefaultValue = "null",
            Description = "The id of the element that describes the panel (aria-describedby).",
        },
        new()
        {
            Name = "SwipeTrigger",
            Type = "decimal?",
            DefaultValue = "null",
            Description = "How far the panel has to be dragged to be dismissed, as a fraction of its size (0 to 1, default 0.25).",
        },
        new()
        {
            Name = "TitleAriaId",
            Type = "string?",
            DefaultValue = "null",
            Description = "The id of the element that names the panel (aria-labelledby). Defaults to the header; AriaLabel takes precedence.",
        },
        new()
        {
            Name = "ZIndex",
            Type = "int?",
            DefaultValue = "null",
            Description = "The layer of the overlay; the panel sits one above it. Not needed over another panel, a dialog or a modal, where the last one opened is on top; this lifts the panel over other page chrome, and is kept whatever opens over it.",
        },
    ];

    private readonly List<ComponentParameter> componentPublicMembers =
    [
        new()
        {
            Name = "Open",
            Type = "Task",
            Description = "Opens the panel, unless it is disabled.",
        },
        new()
        {
            Name = "Close",
            Type = "Task",
            Description = "Closes the panel, unless OnDismissing refuses it.",
        },
        new()
        {
            Name = "Toggle",
            Type = "Task",
            Description = "Opens the panel when it is closed, and closes it when it is open.",
        },
    ];

    private readonly List<ComponentCssVariable> componentCssVariables =
    [
        new()
        {
            Name = "--bit-Panel-background",
            DefaultValue = "--bit-clr-bg-pri",
            Description = "Fill of the panel.",
        },
        new()
        {
            Name = "--bit-Panel-color",
            DefaultValue = "--bit-clr-fg-pri",
            Description = "Text color of the panel and its close button.",
        },
        new()
        {
            Name = "--bit-Panel-shadow",
            DefaultValue = "--bit-shd-sheet",
            Description = "Elevation of the panel.",
        },
        new()
        {
            Name = "--bit-Panel-radius",
            DefaultValue = "--bit-shp-radius-sheet",
            Description = "Radius of the two corners the panel turns towards the page. FullSize panels stay square.",
        },
        new()
        {
            Name = "--bit-Panel-border-width",
            DefaultValue = "0",
            Description = "Width of the rule along the edge the panel turns towards the page.",
        },
        new()
        {
            Name = "--bit-Panel-border-color",
            DefaultValue = "--bit-clr-brd-sec",
            Description = "Color of that rule.",
        },
        new()
        {
            Name = "--bit-Panel-size",
            DefaultValue = "fit-content",
            Description = "Size along the axis the panel slides on, in any CSS unit. The Size parameter wins.",
        },
        new()
        {
            Name = "--bit-Panel-max-size",
            DefaultValue = "85%",
            Description = "Cap of that size, which keeps a strip of the page visible. FullSize lifts it.",
        },
        new()
        {
            Name = "--bit-Panel-z-index",
            DefaultValue = "--bit-zin-overlay",
            Description = "Layer of the overlay; the panel sits one above it. The ZIndex parameter wins.",
        },
        new()
        {
            Name = "--bit-Panel-overlay-background",
            DefaultValue = "--bit-clr-bg-overlay",
            Description = "Fill of the overlay of a ModeFull panel.",
        },
        new()
        {
            Name = "--bit-Panel-overlay-backdrop-filter",
            DefaultValue = "none",
            Description = "Filter applied to the page behind the overlay, e.g. blur(4px).",
        },
        new()
        {
            Name = "--bit-Panel-padding",
            DefaultValue = "--bit-spa-dialog",
            Description = "Inset of the header, the body and the footer.",
        },
        new()
        {
            Name = "--bit-Panel-header-font-size",
            DefaultValue = "--bit-tpg-fs-xl",
            Description = "Text size of the header.",
        },
        new()
        {
            Name = "--bit-Panel-header-font-weight",
            DefaultValue = "--bit-tpg-fw-semibold",
            Description = "Weight of the header.",
        },
        new()
        {
            Name = "--bit-Panel-grabber-color",
            DefaultValue = "--bit-clr-brd-pri",
            Description = "Bar of the grabber of a bottom sheet with snap points.",
        },
    ];

    private readonly List<ComponentSubClass> componentSubClasses =
    [
        new()
        {
            Id = "class-styles",
            Title = "BitPanelClassStyles",
            Parameters =
            [
               new()
               {
                   Name = "Root",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the root element of the BitPanel."
               },
               new()
               {
                   Name = "Overlay",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the overlay of the BitPanel."
               },
               new()
               {
                   Name = "Container",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the container of the BitPanel, which is the panel surface itself."
               },
               new()
               {
                   Name = "HeaderContainer",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the header row of the BitPanel, which holds the header beside the close button. A panel with no header has none."
               },
               new()
               {
                   Name = "Header",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the header of the BitPanel."
               },
               new()
               {
                   Name = "CloseButton",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the close button of the BitPanel."
               },
               new()
               {
                   Name = "CloseIcon",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the icon of the close button of the BitPanel."
               },
               new()
               {
                   Name = "Body",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the body of the BitPanel, which scrolls between the header and the footer."
               },
               new()
               {
                   Name = "Footer",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the footer of the BitPanel."
               },
               new()
               {
                   Name = "Grabber",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the grabber of a bottom sheet with more than one snap point, the bar at its top edge."
               }
            ]
        },
        new()
        {
            Id = "dismiss-args",
            Title = "BitPanelDismissArgs",
            Parameters =
            [
               new()
               {
                   Name = "Reason",
                   Type = "BitPanelDismissReason",
                   DefaultValue = "",
                   Description = "What is closing the panel.",
                   Href = "#dismiss-reason-enum",
                   LinkType = LinkType.Link,
               },
               new()
               {
                   Name = "Mouse",
                   Type = "MouseEventArgs?",
                   DefaultValue = "null",
                   Description = "The click that is closing the panel, for a dismissal that came from a pointer."
               },
               new()
               {
                   Name = "Cancel",
                   Type = "bool",
                   DefaultValue = "false",
                   Description = "Set to true to refuse the dismissal and keep the panel open."
               }
            ]
        }
    ];

    private readonly List<ComponentSubEnum> componentSubEnums =
    [
        DemoSharedEnums.BitPlacement(),
        new()
        {
            Id = "dismiss-reason-enum",
            Name = "BitPanelDismissReason",
            Description = "What is closing the panel, reported to OnDismissing.",
            Items =
            [
                new() { Name = "Programmatic", Description = "The Close or Toggle method.", Value = "0" },
                new() { Name = "Overlay", Description = "A click on the overlay.", Value = "1" },
                new() { Name = "Escape", Description = "The Escape key.", Value = "2" },
                new() { Name = "Swipe", Description = "A swipe towards the edge the panel slid in from.", Value = "3" },
                new() { Name = "CloseButton", Description = "The close button in the header.", Value = "4" },
                new() { Name = "Back", Description = "Going back, on a panel with CloseOnBack.", Value = "5" }
            ]
        }
    ];



    private bool isBasicPanelOpen;
    private BitPanel basicPanelRef = default!;

    private bool isHeaderTextPanelOpen;
    private bool isTemplatePanelOpen;

    private BitPlacement panelPosition = BitPlacement.End;
    private double panelSize = 300;
    private bool panelFullSize;
    private bool isPositionPanelOpen;

    private bool overlayModeFull;
    private bool overlayBlocking;
    private bool overlayNoEscape;
    private bool overlayModeless;
    private bool overlayCloseOnBack;
    private int overlayClickCount;
    private int escapeKeyCount;
    private int dismissCount;
    private bool isOverlayPanelOpen;
    private readonly List<BitDropdownItem<string>> dismissalItems =
    [
        new() { Text = "A", Value = "A" },
        new() { Text = "B", Value = "B" },
        new() { Text = "C", Value = "C" },
    ];

    private bool guardPanel = true;
    private bool guardedRefused;
    private BitPanelDismissReason? guardedReason;
    private bool isGuardedPanelOpen;
    private BitPanel guardedPanelRef = default!;

    private bool a11yNoAutoFocus;
    private bool a11yNoFocusTrap;
    private bool a11yNoRestoreFocus;
    private bool a11yAlert;
    private bool isA11yPanelOpen;

    private string scrollMode = "Lock";
    private bool isScrollPanelOpen;

    private double swipeTrigger = 0.25;
    private bool noSwipe;
    private decimal swipeStart;
    private decimal swipeDiff;
    private bool isSwipePanelOpen;

    private bool isSheetOpen;
    private int? sheetSnapPoint;

    // A quarter of the screen, 400 pixels, and nine tenths of the screen.
    private static readonly double[] sheetSnapPoints = [0.25, 400, 0.9];

    private static readonly string[] places = ["Bakery", "Bookshop", "Café", "Florist", "Gallery", "Library", "Market", "Museum", "Park", "Pharmacy", "Post office", "Station"];

    private bool isOuterPanelOpen;
    private bool isInnerPanelOpen;
    private bool isSiblingPanelOpen;

    private bool isAbsolutePanelOpen;

    private bool keepMounted;
    private int openCount;
    private bool lastToggleState;
    private bool lastSettledState;
    private bool isRenderPanelOpen;

    private readonly BitPanelParams[] panelParams =
    [
        new()
        {
            Placement = BitPlacement.Start,
            Size = 320,
            ModeFull = true,
            ShowCloseButton = true,
        }
    ];
    private bool isCascadedPanelOpen;
    private bool isOverridingPanelOpen;

    private bool isExternalIconPanelOpen;
    private bool isIconNamePanelOpen;

    private bool isStylesPanelOpen;
    private bool isClassesPanelOpen;
    private bool isCssVarsPanelOpen;

    private bool isRtlPanelOpenStart;
    private bool isRtlPanelOpenEnd;

    // The gestures that could be a slip are refused; the close button and the panel's own Save go through.
    private void HandleOnDismissing(BitPanelDismissArgs args)
    {
        guardedReason = args.Reason;
        args.Cancel = guardPanel && args.Reason is BitPanelDismissReason.Overlay
                                                or BitPanelDismissReason.Escape
                                                or BitPanelDismissReason.Swipe;
        guardedRefused = args.Cancel;
    }
}
