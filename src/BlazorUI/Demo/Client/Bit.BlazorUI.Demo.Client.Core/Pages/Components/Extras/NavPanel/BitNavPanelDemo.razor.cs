namespace Bit.BlazorUI.Demo.Client.Core.Pages.Components.Extras.NavPanel;

public partial class BitNavPanelDemo
{
    private readonly List<ComponentParameter> componentParameters =
    [
        new()
        {
            Name = "Accent",
            Type = "BitColor?",
            DefaultValue = "null",
            Description = "The accent color of the nav panel: it paints the background of the panel and of the hovered and the selected item.",
            LinkType = LinkType.Link,
            Href = "#color-enum",
        },
        new()
        {
            Name = "AllExpanded",
            Type = "bool",
            DefaultValue = "false",
            Description = "Expands all items on first render."
        },
        new()
        {
            Name = "AutoFocus",
            Type = "bool",
            DefaultValue = "false",
            Description = "Moves the focus onto the search box of the drawer as it opens (or onto the first item of a panel without one) instead of onto the drawer itself, where a modal drawer puts it otherwise. Off by default because focusing an input opens the on-screen keyboard of a touch device.",
        },
        new()
        {
            Name = "AutoReorderOptions",
            Type = "bool",
            DefaultValue = "false",
            Description = "Keeps the order of the options (what the arrow keys, Home, End and type-ahead walk), at every level of the tree, in sync with their markup order when options are added, removed or reordered after the first render, as an AuthorizeView does once it knows the user. Opt-in, since it reads the DOM order back after each change.",
        },
        new()
        {
            Name = "ChevronDownIcon",
            Type = "BitIconInfo?",
            DefaultValue = "null",
            Description = "The icon of the chevron-down element of each nav item, for icons of external libraries. It takes precedence over ChevronDownIconName.",
            Href = "#bit-icon-info",
            LinkType = LinkType.Link,
        },
        new()
        {
            Name = "ChevronDownIconName",
            Type = "string?",
            DefaultValue = "null",
            Description = "The custom icon name of the chevron-down element of each nav item.",
        },
        new()
        {
            Name = "ChildContent",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "The items of the nav panel as BitNavOption children, with TItem=\"BitNavOption\". They take the place of the Items, and the search box filters them the same way.",
            Href = "#nav-option",
            LinkType = LinkType.Link,
        },
        new()
        {
            Name = "Classes",
            Type = "BitNavPanelClassStyles?",
            DefaultValue = "null",
            Description = "Custom CSS classes for different parts of the nav panel.",
            Href = "#class-styles",
            LinkType = LinkType.Link,
        },
        new()
        {
            Name = "CloseAriaLabel",
            Type = "string?",
            DefaultValue = "null",
            Description = "The aria-label and the tooltip of the close button of the nav panel.",
        },
        new()
        {
            Name = "CloseIcon",
            Type = "BitIconInfo?",
            DefaultValue = "null",
            Description = "The icon of the close button of the nav panel. Takes precedence over CloseIconName when both are set.",
        },
        new()
        {
            Name = "CloseIconName",
            Type = "string?",
            DefaultValue = "null",
            Description = "The name of the icon of the close button of the nav panel.",
        },
        new()
        {
            Name = "CloseOnBack",
            Type = "bool",
            DefaultValue = "false",
            Description = "Closes the open drawer of a small screen instead of leaving the page when the user goes back, with the browser's Back button or the back gesture of a phone. It does nothing while the panel is a column beside the page. With several surfaces open, the last one opened closes, and a modal surface opened over the drawer without CloseOnBack holds the press until it is closed. A menu or dropdown open inside the drawer closes first. While it is open the drawer has an entry of its own in the browser's history. A browser may skip that entry when the user has not touched the page yet, as for a drawer opened as the page loads. In an app without an interactive Router, load bit.blazorui.js before Blazor's script.",
        },
        new()
        {
            Name = "CollapseAriaLabel",
            Type = "string?",
            DefaultValue = "null",
            Description = "The default aria-label of the expand/collapse button of an expanded item of the nav.",
        },
        new()
        {
            Name = "Color",
            Type = "BitColor?",
            DefaultValue = "null",
            Description = "The general color of the nav.",
            LinkType = LinkType.Link,
            Href = "#color-enum",
        },
        new()
        {
            Name = "DefaultSelectedItem",
            Type = "TItem?",
            DefaultValue = "null",
            Description = "The initially selected item of the nav in manual mode.",
        },
        new()
        {
            Name = "DrawerBreakpoint",
            Type = "BitNavPanelBreakpoint?",
            DefaultValue = "null",
            Description = "The screen width below which the panel turns into an off-canvas drawer opened by IsOpen. Never keeps it a column on every screen and Always makes it a drawer on every screen. The default (null) is Md.",
            LinkType = LinkType.Link,
            Href = "#nav-panel-breakpoint-enum",
        },
        new()
        {
            Name = "ExpandAriaLabel",
            Type = "string?",
            DefaultValue = "null",
            Description = "The default aria-label of the expand/collapse button of a collapsed item of the nav.",
        },
        new()
        {
            Name = "ExpandOnHover",
            Type = "bool",
            DefaultValue = "false",
            Description = "Expands the toggled (rail) nav panel back to its full width while the pointer is over it.",
        },
        new()
        {
            Name = "FitWidth",
            Type = "bool",
            DefaultValue = "false",
            Description = "Renders the nav panel with fit-content width. The width is then the items' rather than the panel's, so this is the one mode whose toggle resizes the panel in a single step instead of travelling between the two widths.",
        },
        new()
        {
            Name = "Footer",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "The custom template to render as the footer of the nav panel.",
        },
        new()
        {
            Name = "FullWidth",
            Type = "bool",
            DefaultValue = "false",
            Description = "Renders the nav panel with full (100%) width: it fills its container, its padding included, and ignores the Width.",
        },
        new()
        {
            Name = "Header",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "The custom template to render as the header of the nav panel. It replaces the built-in buttons of the header too, so call Toggle / Close from a control of its own.",
        },
        new()
        {
            Name = "HeaderTemplate",
            Type = "RenderFragment<TItem>?",
            DefaultValue = "null",
            Description = "Used to customize how content inside the group header is rendered."
        },
        new()
        {
            Name = "HeaderTemplateRenderMode",
            Type = "BitNavItemTemplateRenderMode",
            DefaultValue = "BitNavItemTemplateRenderMode.Normal",
            Description = "The render mode of the custom HeaderTemplate.",
            LinkType = LinkType.Link,
            Href = "#nav-item-template-render-mode-enum",
        },
        new()
        {
            Name = "HeaderText",
            Type = "string?",
            DefaultValue = "null",
            Description = "The title shown beside the logo in the header - typically the name of the app. It is part of the IconNavUrl link and names it, is hidden in the rail, and keeps the built-in buttons of the header.",
        },
        new()
        {
            Name = "HideToggle",
            Type = "bool",
            DefaultValue = "false",
            Description = "Removes the toggle button.",
        },
        new()
        {
            Name = "IconAriaLabel",
            Type = "string?",
            DefaultValue = "null",
            Description = "The accessible name of the logo in the header of the nav panel: the name of the link an IconNavUrl wraps it in, and the alternative text of the image otherwise. Falls back to AriaLabel and then to a built-in name; beside a HeaderText the title names the link instead.",
        },
        new()
        {
            Name = "IconNavUrl",
            Type = "string?",
            DefaultValue = "null",
            Description = "Renders an anchor wrapping the icon (and the HeaderText) to navigate to the specified url.",
        },
        new()
        {
            Name = "IconUrl",
            Type = "string?",
            DefaultValue = "null",
            Description = "The icon url to show in the header of the nav panel.",
        },
        new()
        {
            Name = "IndentPadding",
            Type = "int",
            DefaultValue = "27",
            Description = "The width in px of the chevron, which the items without children keep as padding in its place so every text lines up."
        },
        new()
        {
            Name = "IndentReversedPadding",
            Type = "int",
            DefaultValue = "4",
            Description = "The indentation padding in px for items in reversed mode."
        },
        new()
        {
            Name = "IndentValue",
            Type = "int",
            DefaultValue = "16",
            Description = "The indentation value in px for each level of depth of child item."
        },
        new()
        {
            Name = "IsOpen",
            Type = "bool",
            DefaultValue = "false",
            Description = "Determines if the nav panel is open while it is an off-canvas drawer (see DrawerBreakpoint).",
        },
        new()
        {
            Name = "Items",
            Type = "IList<TItem>",
            DefaultValue = "[]",
            Description = "A collection of items to display in the nav panel.",
            Href = "#nav-item",
            LinkType = LinkType.Link,
        },
        new()
        {
            Name = "ItemSuffixTemplate",
            Type = "RenderFragment<TItem>?",
            DefaultValue = "null",
            Description = "Used to render custom content at the end of every item, after its text and ahead of its badge, while the item keeps its default content. The SuffixTemplate of an item wins over it, and the toggled panel, which is down to the icons of its items, keeps their badges alone.",
        },
        new()
        {
            Name = "ItemTemplate",
            Type = "RenderFragment<TItem>?",
            DefaultValue = "null",
            Description = "Used to customize how content inside the item is rendered."
        },
        new()
        {
            Name = "ItemTemplateRenderMode",
            Type = "BitNavItemTemplateRenderMode",
            DefaultValue = "BitNavItemTemplateRenderMode.Normal",
            Description = "The render mode of the custom ItemTemplate.",
            LinkType = LinkType.Link,
            Href = "#nav-item-template-render-mode-enum",
        },
        new()
        {
            Name = "NameSelectors",
            Type = "BitNavNameSelectors<TItem>?",
            DefaultValue = "null",
            Description = "Names and selectors of the custom input type properties.",
            Href = "#name-selectors",
            LinkType = LinkType.Link,
        },
        new()
        {
            Name = "NavClasses",
            Type = "BitNavClassStyles?",
            DefaultValue = "null",
            Description = "Custom CSS classes for different parts of the nav component of the nav panel.",
            Href = "#nav-class-styles",
            LinkType = LinkType.Link,
        },
        new()
        {
            Name = "NavMatch",
            Type = "BitNavMatch?",
            DefaultValue = "null",
            Description = "Determines the global URL matching behavior of the nav.",
            LinkType = LinkType.Link,
            Href = "#nav-match-enum",
        },
        new()
        {
            Name = "NavMode",
            Type = "BitNavMode",
            DefaultValue = "BitNavMode.Automatic",
            Description = "Determines how the navigation will be handled.",
            LinkType = LinkType.Link,
            Href = "#nav-mode-enum",
        },
        new()
        {
           Name = "NavStyles",
           Type = "BitNavClassStyles?",
           DefaultValue = "null",
           Description = "Custom CSS styles for different parts of the nav component of the nav panel.",
           Href = "#nav-class-styles",
           LinkType = LinkType.Link,
        },
        new()
        {
            Name = "NoAutoClose",
            Type = "bool",
            DefaultValue = "false",
            Description = "Keeps the nav panel open when an item with a URL is clicked, instead of closing it.",
        },
        new()
        {
            Name = "NoCollapse",
            Type = "bool",
            DefaultValue = "false",
            Description = "Keeps every item of the nav expanded and hides its collapse/expand buttons.",
        },
        new()
        {
            Name = "NoFocusTrap",
            Type = "bool",
            DefaultValue = "false",
            Description = "Stops the open drawer of a small screen from taking the focus as it opens and holding it inside itself. The focus is only ever held while the panel covers the page, which is the state its overlay is rendered in.",
        },
        new()
        {
            Name = "NoLazyDrawer",
            Type = "bool",
            DefaultValue = "false",
            Description = "Renders the content of the drawer of a small screen while it is still closed. By default the header, the search box, the nav and the footer of a drawer that has never been opened are left out until it first opens, and kept from then on, so the start of the app does not build what is not on screen. That needs the shape of the panel before its first render, which only a WebAssembly app can ask the browser synchronously; on Server, Hybrid and the first page of a lazy-scripts app the content is rendered as before, and a prerender and a static SSR page always render it. The content is also rendered at once while the app listens to the selection of the automatic NavMode (SelectedItemChanged, @bind-SelectedItem, OnSelectItem) or has BitNavOption children, and the moment a method that acts on the nav (SelectItem, ExpandItem, IsItemExpanded, ...) is called. Set it to true when the app reads any other navigation state before the drawer has ever been opened, such as the side effects of a template: a nav that is not rendered calls no template.",
        },
        new()
        {
            Name = "NoOverlay",
            Type = "bool",
            DefaultValue = "false",
            Description = "Removes the overlay that is rendered behind the open nav panel in small screens. Without it the drawer no longer covers the page: it stops holding the focus and the page behind it keeps scrolling.",
        },
        new()
        {
            Name = "NoPad",
            Type = "bool",
            DefaultValue = "false",
            Description = "Disables the padded mode of the nav panel.",
        },
        new()
        {
            Name = "NoRestoreFocus",
            Type = "bool",
            DefaultValue = "false",
            Description = "Stops the closing drawer of a small screen from handing the focus back to the element that had it when the drawer opened. Only ever read by a panel that took the focus in the first place: a modal drawer, or one with AutoFocus.",
        },
        new()
        {
            Name = "NoResultsTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "The custom template for when the search result is empty.",
        },
        new()
        {
            Name = "NoResultsText",
            Type = "string?",
            DefaultValue = "null",
            Description = "The custom message for when the search result is empty. Defaults to BitStrings.NoResultsFound (\"No results found\").",
        },
        new()
        {
            Name = "NoScrollLock",
            Type = "bool",
            DefaultValue = "false",
            Description = "Lets the page behind the open drawer of a small screen keep scrolling. The page is only ever held while the panel covers it, which is the state its overlay is rendered in.",
        },
        new()
        {
            Name = "NoSearchBox",
            Type = "bool",
            DefaultValue = "false",
            Description = "Removes the search box from the nav panel.",
        },
        new()
        {
            Name = "NoSwipe",
            Type = "bool",
            DefaultValue = "false",
            Description = "Disables the swipe gesture that closes the open nav panel in small screens.",
        },
        new()
        {
            Name = "NoToggle",
            Type = "bool",
            DefaultValue = "false",
            Description = "Disables the toggle feature of the nav panel.",
        },
        new()
        {
            Name = "OnItemClick",
            Type = "EventCallback<TItem>",
            DefaultValue = "",
            Description = "Event fired up when an item is clicked.",
        },
        new()
        {
            Name = "OnItemToggle",
            Type = "EventCallback<TItem>",
            Description = "Callback invoked when a group header is clicked and Expanded or Collapse."
        },
        new()
        {
            Name = "OnSearch",
            Type = "EventCallback<string?>",
            Description = "Callback invoked when the search text of the nav panel changes."
        },
        new()
        {
            Name = "OnSelectItem",
            Type = "EventCallback<TItem>",
            Description = "Callback invoked when an item is selected."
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
            Name = "Placement",
            Type = "BitPlacement?",
            DefaultValue = "null",
            Description = "The edge the off-canvas drawer of a small screen comes from, and the side it is docked to while it is open. Honours Start and End, which follow the text direction; every other value renders the default Start. It has no effect on a wide screen, where the panel is a column in the normal flow of the page.",
            LinkType = LinkType.Link,
            Href = "#placement-enum",
        },
        new()
        {
            Name = "RenderType",
            Type = "BitNavRenderType",
            DefaultValue = "BitNavRenderType.Normal",
            Description = "The way to render nav items.",
            LinkType = LinkType.Link,
            Href = "#nav-render-type-enum",
        },
        new()
        {
            Name = "Reselectable",
            Type = "bool",
            DefaultValue = "false",
            Description = "Enables recalling the select events when the same item is selected."
        },
        new()
        {
            Name = "ReversedChevron",
            Type = "bool",
            DefaultValue = "false",
            Description = "Reverses the location of the expander chevron."
        },
        new()
        {
            Name = "SearchAnnouncementProvider",
            Type = "Func<int, string?>?",
            DefaultValue = "null",
            Description = "Builds the text that the screen reader announces through the live region of the nav panel whenever the search filters the items, in place of the built-in English announcement. The argument is the number of matched items.",
        },
        new()
        {
            Name = "SearchBoxClasses",
            Type = "BitSearchBoxClassStyles?",
            DefaultValue = "null",
            Description = "Custom CSS classes for different parts of the search box of the nav panel.",
        },
        new()
        {
            Name = "SearchBoxPlaceholder",
            Type = "string?",
            DefaultValue = "null",
            Description = "The placeholder of the input element of the search box of the nav panel.",
        },
        new()
        {
            Name = "SearchBoxStyles",
            Type = "BitSearchBoxClassStyles?",
            DefaultValue = "null",
            Description = "Custom CSS styles for different parts of the search box of the nav panel.",
        },
        new()
        {
            Name = "SearchDebounceTime",
            Type = "int",
            DefaultValue = "500",
            Description = "The debounce time in milliseconds of the search box of the nav panel.",
        },
        new()
        {
            Name = "SearchFilter",
            Type = "Func<TItem, string, bool>?",
            DefaultValue = "null",
            Description = "The custom function to decide whether an item matches a search term, replacing the default matching over the text, the description and the data of an item.",
        },
        new()
        {
            Name = "SearchIcon",
            Type = "BitIconInfo?",
            DefaultValue = "null",
            Description = "The icon of the button that the collapsed (rail) nav panel shows in place of its search box. Takes precedence over SearchIconName when both are set.",
        },
        new()
        {
            Name = "SearchIconName",
            Type = "string?",
            DefaultValue = "null",
            Description = "The name of the icon of the button that the collapsed (rail) nav panel shows in place of its search box.",
        },
        new()
        {
            Name = "SearchText",
            Type = "string?",
            DefaultValue = "null",
            Description = "The search text of the nav panel that filters its items.",
        },
        new()
        {
            Name = "SelectedItem",
            Type = "TItem?",
            DefaultValue = "null",
            Description = "The selected item of the nav in manual mode.",
        },
        new()
        {
            Name = "ShowCloseButton",
            Type = "bool",
            DefaultValue = "false",
            Description = "Renders a close button in the header of the nav panel, on the screens the panel is an off-canvas drawer on. It is the control the toggle button is not: the toggle collapses a permanent panel into a rail, which a drawer that is either open or gone has no state for.",
        },
        new()
        {
            Name = "SingleExpand",
            Type = "bool",
            DefaultValue = "false",
            Description = "Enables the single-expand mode in the BitNav."
        },
        new()
        {
            Name = "Size",
            Type = "BitSize?",
            DefaultValue = "null",
            Description = "The size of the nav items.",
            Href = "#size-enum",
            LinkType = LinkType.Link,
        },
        new()
        {
            Name = "StickyEnds",
            Type = "bool",
            DefaultValue = "false",
            Description = "Pins the two ends of the nav panel - the header with its search box, and the footer - in place and scrolls only the items between them, instead of scrolling the whole panel as one.",
        },
        new()
        {
            Name = "Styles",
            Type = "BitNavPanelClassStyles?",
            DefaultValue = "null",
            Description = "Custom CSS styles for different parts of the nav panel.",
            Href = "#class-styles",
            LinkType = LinkType.Link,
        },
        new()
        {
            Name = "ToggleAriaLabel",
            Type = "string?",
            DefaultValue = "null",
            Description = "The aria-label of the toggle button of the nav panel.",
        },
        new()
        {
            Name = "Toggled",
            Type = "bool",
            DefaultValue = "false",
            Description = "Determines if the nav panel is in the toggled state.",
        },
        new()
        {
            Name = "ToggledWidth",
            Type = "int",
            DefaultValue = "0",
            Description = "The width of the nav panel in px in its toggled (rail) state.",
        },
        new()
        {
            Name = "ToggleIcon",
            Type = "BitIconInfo?",
            DefaultValue = "null",
            Description = "The icon of the toggle button of the nav panel. It takes precedence over ToggleIconName.",
            Href = "#bit-icon-info",
            LinkType = LinkType.Link,
        },
        new()
        {
            Name = "ToggleIconName",
            Type = "string?",
            DefaultValue = "null",
            Description = "The name of the icon of the toggle button of the nav panel.",
        },
        new()
        {
            Name = "Top",
            Type = "int",
            DefaultValue = "0",
            Description = "The top CSS property value of the root element of the nav panel in px. On a page that scrolls the window itself with viewport-fit=cover and has no BitAppShell, leave it unset and set Style=\"top:var(--bit-env-inset-top)\" to keep the panel below the status bar.",
        },
        new()
        {
            Name = "Width",
            Type = "int",
            DefaultValue = "0",
            Description = "The width of the nav panel in px. It is ignored in the FitWidth and FullWidth modes.",
        },
    ];

    private readonly List<ComponentSubClass> componentSubClasses =
    [
        new()
         {
            Id = "class-styles",
            Title = "BitNavPanelClassStyles",
            Parameters=
            [
                new()
                {
                    Name = "Overlay",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the overlay of the BitNavPanel.",
                },
                new()
                {
                    Name = "Root",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the root element of the BitNavPanel.",
                },
                new()
                {
                    Name = "Toggled",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the root element of the BitNavPanel when toggled.",
                },
                new()
                {
                    Name = "Container",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the container of the BitNavPanel.",
                },
                new()
                {
                    Name = "Header",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the header container of the BitNavPanel.",
                },
                new()
                {
                    Name = "HeaderIcon",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the header icon of the BitNavPanel.",
                },
                new()
                {
                    Name = "HeaderText",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the header text (title) of the BitNavPanel.",
                },
                new()
                {
                    Name = "ToggleButton",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the toggle button of the BitNavPanel.",
                },
                new()
                {
                    Name = "CloseButton",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the close button of the BitNavPanel.",
                },
                new()
                {
                    Name = "SearchBox",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the search box of the BitNavPanel.",
                },
                new()
                {
                    Name = "ToggleSearchButton",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the toggle search button of the BitNavPanel.",
                },
                new()
                {
                    Name = "NoResults",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the empty list message of the BitNavPanel.",
                },
                new()
                {
                    Name = "Nav",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the nav component of the BitNavPanel.",
                },
            ]
        },
        new()
        {
            Id = "nav-item",
            Title = "BitNavItem",
            Parameters =
            [
               new()
               {
                   Name = "AriaCurrent",
                   Type = "BitNavAriaCurrent",
                   DefaultValue = "BitNavAriaCurrent.Page",
                   Description = "Aria-current token for active nav item. Must be a valid token value, and defaults to 'page'.",
                   Href = "#nav-aria-current-enum",
                   LinkType = LinkType.Link,
               },
               new()
               {
                   Name = "AriaLabel",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Aria label for nav item. Ignored if CollapseAriaLabel or ExpandAriaLabel is provided.",
               },
               new()
               {
                   Name = "Class",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS class for the nav item.",
               },
               new()
               {
                   Name = "ChildItems",
                   Type = "List<BitNavItem>",
                   DefaultValue = "[]",
                   Description = "A list of items to render as children of the current nav item.",
               },
               new()
               {
                   Name = "CollapseAriaLabel",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Aria label of the toggle button when the nav item is expanded and can be collapsed.",
               },
               new()
               {
                   Name = "Data",
                   Type = "object?",
                   DefaultValue = "null",
                   Description = "The custom data for the nav item to provide additional state.",
               },
               new()
               {
                   Name = "Description",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "The description for the nav item.",
               },
               new()
               {
                   Name = "ExpandAriaLabel",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Aria label of the toggle button when the nav item is collapsed and can be expanded.",
               },
               new()
               {
                   Name = "ForceAnchor",
                   Type = "bool",
                   DefaultValue = "false",
                   Description = "Forces an anchor element render instead of button.",
               },
               new()
               {
                   Name = "Icon",
                   Type = "BitIconInfo?",
                   DefaultValue = "null",
                   Description = "The icon to render next to the nav item. Takes precedence over IconName when both are set.",
                   LinkType = LinkType.Link,
                   Href = "#bit-icon-info",
               },
               new()
               {
                   Name = "IconName",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Name of an icon to render next to the nav item.",
               },
               new()
               {
                   Name = "IsDisabled",
                   Type = "bool",
                   DefaultValue = "false",
                   Description = "Whether or not the nav item is disabled.",
               },
               new()
               {
                   Name = "IsExpanded",
                   Type = "bool",
                   DefaultValue = "false",
                   Description = "Whether or not the nav item is in an expanded state.",
               },
               new()
               {
                   Name = "IsSeparator",
                   Type = "bool",
                   DefaultValue = "false",
                   Description = "Indicates that the nav item should render as a separator.",
               },
               new()
               {
                   Name = "Key",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "A unique value to use as a key or id of the nav item.",
               },
               new()
               {
                   Name = "Match",
                   Type = "BitNavMatch?",
                   DefaultValue = "null",
                   Description = "Gets or sets a value representing the URL matching behavior of the nav item.",
                   Href = "#nav-match-enum",
                   LinkType = LinkType.Link,
               },
               new()
               {
                   Name = "Style",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS style for the nav item.",
               },
               new()
               {
                   Name = "Target",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Link target, specifies how to open the nav item's link.",
               },
               new()
               {
                   Name = "Template",
                   Type = "RenderFragment<BitNavItem>?",
                   DefaultValue = "null",
                   Description = "The custom template for the nav item to render.",
               },
               new()
               {
                   Name = "TemplateRenderMode",
                   Type = "BitNavItemTemplateRenderMode",
                   DefaultValue = "BitNavItemTemplateRenderMode.Normal",
                   Description = "The render mode of the nav item's custom template.",
                   Href = "#nav-item-template-render-mode-enum",
                   LinkType = LinkType.Link,
               },
               new()
               {
                   Name = "Text",
                   Type = "string",
                   DefaultValue = "string.Empty",
                   Description = "Text to render for the nav item.",
               },
               new()
               {
                   Name = "Title",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Text for the tooltip of the nav item.",
               },
               new()
               {
                   Name = "Url",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "The nav item's link URL.",
               },
               new()
               {
                   Name = "AdditionalUrls",
                   Type = "IEnumerable<string>?",
                   DefaultValue = "null",
                   Description = "Alternative URLs to be considered when auto mode tries to detect the selected nav item by the current URL.",
               }
            ]
        },
        new()
        {
            Id = "nav-option",
            Title = "BitNavOption",
            Parameters =
            [
               new()
               {
                   Name = "AriaCurrent",
                   Type = "BitNavAriaCurrent",
                   DefaultValue = "BitNavAriaCurrent.Page",
                   Description = "Aria-current token for active nav option. Must be a valid token value, and defaults to 'page'.",
                   Href = "#nav-aria-current-enum",
                   LinkType = LinkType.Link,
               },
               new()
               {
                   Name = "AriaLabel",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "The accessible name of the nav option, in place of its text. It also names a group header, whose CollapseAriaLabel/ExpandAriaLabel only apply when it is not set.",
               },
               new()
               {
                   Name = "Badge",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "The badge text to render after the text of the nav option, for a count or a short status (\"3\", \"New\"). The option keeps its icon, its text and its states; a template in the Normal mode replaces the default icon and text, but the badge remains. Wins over Dot. Group headers, separators and a template in the Replace mode do not render it; the IconOnly nav pins it to the corner of the icon.",
               },
               new()
               {
                   Name = "BadgeAriaLabel",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "The accessible description of the badge (or the dot) of the nav option, folded into its accessible name (\"Inbox (3 unread)\"). It falls back to the Badge text, and a Dot is only announced while this is set.",
               },
               new()
               {
                   Name = "Class",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS class for the nav option.",
               },
               new()
               {
                   Name = "ChildContent",
                   Type = "RenderFragment?",
                   DefaultValue = "null",
                   Description = "A list of options to render as children of the current nav option.",
               },
               new()
               {
                   Name = "CollapseAriaLabel",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Aria label of the toggle button when the nav option is expanded and can be collapsed.",
               },
               new()
               {
                   Name = "Data",
                   Type = "object?",
                   DefaultValue = "null",
                   Description = "The custom data for the nav option to provide additional state.",
               },
               new()
               {
                   Name = "Description",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "The description for the nav option.",
               },
               new()
               {
                   Name = "Dot",
                   Type = "bool",
                   DefaultValue = "false",
                   Description = "Renders a small dot after the text of the nav option, to mark it as needing attention without showing a number. Ignored while Badge is set.",
               },
               new()
               {
                   Name = "ExpandAriaLabel",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Aria label of the toggle button when the nav option is collapsed and can be expanded.",
               },
               new()
               {
                   Name = "ForceAnchor",
                   Type = "bool",
                   DefaultValue = "false",
                   Description = "Forces an anchor element render instead of button.",
               },
               new()
               {
                   Name = "Icon",
                   Type = "BitIconInfo?",
                   DefaultValue = "null",
                   Description = "The icon to render next to the nav option. Takes precedence over IconName when both are set.",
                   LinkType = LinkType.Link,
                   Href = "#bit-icon-info",
               },
               new()
               {
                   Name = "IconName",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Name of an icon to render next to the nav option.",
               },
               new()
               {
                   Name = "IsDisabled",
                   Type = "bool",
                   DefaultValue = "false",
                   Description = "Whether or not the nav option is disabled.",
               },
               new()
               {
                   Name = "IsExpanded",
                   Type = "bool",
                   DefaultValue = "false",
                   Description = "Whether or not the nav option is in an expanded state.",
               },
               new()
               {
                   Name = "IsSeparator",
                   Type = "bool",
                   DefaultValue = "false",
                   Description = "Indicates that the nav option should render as a separator.",
               },
               new()
               {
                   Name = "Key",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "A unique value to use as a key or id of the nav option.",
               },
               new()
               {
                   Name = "Match",
                   Type = "BitNavMatch?",
                   DefaultValue = "null",
                   Description = "Gets or sets a value representing the URL matching behavior of the nav option.",
                   Href = "#nav-match-enum",
                   LinkType = LinkType.Link,
               },
               new()
               {
                   Name = "Rel",
                   Type = "BitLinkRels?",
                   DefaultValue = "null",
                   Description = "The rel attribute of the link of the nav option. A Target of _blank adds noopener to it, unless it already says NoOpener, NoReferrer or Opener; noreferrer is never added on its own.",
                   LinkType = LinkType.Link,
                   Href = "#link-rels-enum",
               },
               new()
               {
                   Name = "Style",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS style for the nav option.",
               },
               new()
               {
                   Name = "SuffixTemplate",
                   Type = "RenderFragment<BitNavOption>?",
                   DefaultValue = "null",
                   Description = "The custom template to render at the end of the nav option, after its text and ahead of its badge, while the option keeps its default content. Wins over the ItemSuffixTemplate of the nav. It holds content to look at, never a control of its own, and the IconOnly nav does not render it.",
               },
               new()
               {
                   Name = "Target",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Link target, specifies how to open the nav option's link.",
               },
               new()
               {
                   Name = "Template",
                   Type = "RenderFragment<BitNavOption>?",
                   DefaultValue = "null",
                   Description = "The custom template for the nav option to render.",
               },
               new()
               {
                   Name = "TemplateRenderMode",
                   Type = "BitNavItemTemplateRenderMode",
                   DefaultValue = "BitNavItemTemplateRenderMode.Normal",
                   Description = "The render mode of the nav option's custom template.",
                   Href = "#nav-item-template-render-mode-enum",
                   LinkType = LinkType.Link,
               },
               new()
               {
                   Name = "Text",
                   Type = "string",
                   DefaultValue = "string.Empty",
                   Description = "Text to render for the nav option.",
               },
               new()
               {
                   Name = "Title",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Text for the tooltip of the nav option.",
               },
               new()
               {
                   Name = "Url",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "The nav option's link URL.",
               },
               new()
               {
                   Name = "AdditionalUrls",
                   Type = "IEnumerable<string>?",
                   DefaultValue = "null",
                   Description = "Alternative URLs to be considered when auto mode tries to detect the selected nav option by the current URL.",
               }
            ]
        },
        new()
        {
            Id = "name-selectors",
            Title = "BitNavNameSelectors<TItem>",
            Parameters =
            [
               new()
               {
                   Name = "AriaCurrent",
                   Type = "BitNameSelectorPair<TItem, BitNavAriaCurrent?>",
                   DefaultValue = "new(nameof(BitNavItem.AriaCurrent))",
                   Description = "The AriaCurrent field name and selector of the custom input class.",
                   Href = "#nav-aria-current-enum",
                   LinkType = LinkType.Link,
               },
               new()
               {
                   Name = "AriaLabel",
                   Type = "BitNameSelectorPair<TItem, string?>",
                   DefaultValue = "new(nameof(BitNavItem.AriaLabel))",
                   Description = "The AriaLabel field name and selector of the custom input class."
               },
               new()
               {
                   Name = "Class",
                   Type = "BitNameSelectorPair<TItem, string?>",
                   DefaultValue = "new(nameof(BitNavItem.Class))",
                   Description = "The Class field name and selector of the custom input class."
               },
               new()
               {
                   Name = "ChildItems",
                   Type = "BitNameSelectorPair<TItem, List<TItem>?>",
                   DefaultValue = "new(nameof(BitNavItem.ChildItems))",
                   Description = "The ChildItems field name and selector of the custom input class."
               },
               new()
               {
                   Name = "CollapseAriaLabel",
                   Type = "BitNameSelectorPair<TItem, string?>",
                   DefaultValue = "new(nameof(BitNavItem.CollapseAriaLabel))",
                   Description = "The CollapseAriaLabel field name and selector of the custom input class."
               },
               new()
               {
                   Name = "Data",
                   Type = "BitNameSelectorPair<TItem, object?>",
                   DefaultValue = "new(nameof(BitNavItem.Data))",
                   Description = "The Data field name and selector of the custom input class."
               },
               new()
               {
                   Name = "Description",
                   Type = "BitNameSelectorPair<TItem, string?>",
                   DefaultValue = "new(nameof(BitNavItem.Description))",
                   Description = "The Description field name and selector of the custom input class."
               },
               new()
               {
                   Name = "ExpandAriaLabel",
                   Type = "BitNameSelectorPair<TItem, string?>",
                   DefaultValue = "new(nameof(BitNavItem.ExpandAriaLabel))",
                   Description = "The ExpandAriaLabel field name and selector of the custom input class."
               },
               new()
               {
                   Name = "ForceAnchor",
                   Type = "BitNameSelectorPair<TItem, bool?>",
                   DefaultValue = "new(nameof(BitNavItem.ForceAnchor))",
                   Description = "The ForceAnchor field name and selector of the custom input class."
               },
               new()
               {
                   Name = "Icon",
                   Type = "BitNameSelectorPair<TItem, BitIconInfo?>",
                   DefaultValue = "new(nameof(BitNavItem.Icon))",
                   Description = "The Icon field name and selector of the custom input class.",
                   LinkType = LinkType.Link,
                   Href = "#bit-icon-info",
               },
               new()
               {
                   Name = "IconName",
                   Type = "BitNameSelectorPair<TItem, string?>",
                   DefaultValue = "new(nameof(BitNavItem.IconName))",
                   Description = "The IconName field name and selector of the custom input class."
               },
               new()
               {
                   Name = "IsDisabled",
                   Type = "BitNameSelectorPair<TItem, bool?>",
                   DefaultValue = "new(nameof(BitNavItem.IsDisabled))",
                   Description = "The IsDisabled field name and selector of the custom input class."
               },
               new()
               {
                   Name = "IsExpanded",
                   Type = "BitNameSelectorPair<TItem, bool?>",
                   DefaultValue = "new(nameof(BitNavItem.IsExpanded))",
                   Description = "The IsExpanded field name and selector of the custom input class."
               },
               new()
               {
                   Name = "IsSeparator",
                   Type = "BitNameSelectorPair<TItem, bool?>",
                   DefaultValue = "new(nameof(BitNavItem.IsSeparator))",
                   Description = "The IsSeparator field name and selector of the custom input class."
               },
               new()
               {
                   Name = "Key",
                   Type = "BitNameSelectorPair<TItem, string?>",
                   DefaultValue = "new(nameof(BitNavItem.Key))",
                   Description = "The Key field name and selector of the custom input class."
               },
               new()
               {
                   Name = "Match",
                   Type = "BitNameSelectorPair<TItem, BitNavMatch?>",
                   DefaultValue = "new(nameof(BitNavItem.Match))",
                   Description = "The Match field name and selector of the custom input class.",
                   Href = "#nav-match-enum",
                   LinkType = LinkType.Link,
               },
               new()
               {
                   Name = "Style",
                   Type = "BitNameSelectorPair<TItem, string?>",
                   DefaultValue = "new(nameof(BitNavItem.Style))",
                   Description = "The Style field name and selector of the custom input class."
               },
               new()
               {
                   Name = "Target",
                   Type = "BitNameSelectorPair<TItem, string?>",
                   DefaultValue = "new(nameof(BitNavItem.Target))",
                   Description = "The Target field name and selector of the custom input class."
               },
               new()
               {
                   Name = "Template",
                   Type = "BitNameSelectorPair<TItem, RenderFragment<TItem>?>",
                   DefaultValue = "new(nameof(BitNavItem.Template))",
                   Description = "The Template field name and selector of the custom input class."
               },
               new()
               {
                   Name = "TemplateRenderMode",
                   Type = "BitNameSelectorPair<TItem, BitNavItemTemplateRenderMode?>",
                   DefaultValue = "new(nameof(BitNavItem.TemplateRenderMode))",
                   Description = "The TemplateRenderMode field name and selector of the custom input class.",
                   Href = "#nav-item-template-render-mode-enum",
                   LinkType = LinkType.Link,
               },
               new()
               {
                   Name = "Text",
                   Type = "BitNameSelectorPair<TItem, string?>",
                   DefaultValue = "new(nameof(BitNavItem.Text))",
                   Description = "The Text field name and selector of the custom input class."
               },
               new()
               {
                   Name = "Title",
                   Type = "BitNameSelectorPair<TItem, string?>",
                   DefaultValue = "new(nameof(BitNavItem.Title))",
                   Description = "The Title field name and selector of the custom input class."
               },
               new()
               {
                   Name = "Url",
                   Type = "BitNameSelectorPair<TItem, string?>",
                   DefaultValue = "new(nameof(BitNavItem.Url))",
                   Description = "The Url field name and selector of the custom input class."
               },
               new()
               {
                   Name = "AdditionalUrls",
                   Type = "BitNameSelectorPair<TItem, IEnumerable<string>?>",
                   DefaultValue = "new(nameof(BitNavItem.AdditionalUrls))",
                   Description = "The AdditionalUrls field name and selector of the custom input class."
               },
            ]
        },
        new()
        {
            Id = "nav-class-styles",
            Title = "BitNavClassStyles",
            Parameters =
            [
               new()
               {
                   Name = "Root",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the root element of the BitNav."
               },
               new()
               {
                   Name = "Description",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the description of the BitNav."
               },
               new()
               {
                   Name = "Header",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the group header button of the BitNav in the Grouped render type."
               },
               new()
               {
                   Name = "HeaderText",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the text of the group header of the BitNav in the Grouped render type."
               },
               new()
               {
                   Name = "Item",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the item of the BitNav."
               },
               new()
               {
                   Name = "SelectedItem",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the selected item of the BitNav."
               },
               new()
               {
                   Name = "ItemContainer",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the item container of the BitNav."
               },
               new()
               {
                   Name = "ItemIcon",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the item icon of the BitNav."
               },
               new()
               {
                   Name = "ItemText",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the item text of the BitNav."
               },
               new()
               {
                   Name = "SelectedItemContainer",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the selected item container of the BitNav."
               },
               new()
               {
                   Name = "ToggleButton",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the toggle button of the BitNav."
               },
               new()
               {
                   Name = "ToggleIcon",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the chevron icon inside the toggle button of the BitNav."
               },
               new()
               {
                   Name = "Separator",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the separator of the BitNav."
               },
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
        }
    ];

    private readonly List<ComponentParameter> componentPublicMembers =
    [
        new()
        {
            Name = "ClearSearch",
            Type = "Task",
            Description = "Clears the search text of the nav panel, so the whole list of items is shown again.",
        },
        new()
        {
            Name = "Close",
            Type = "Task",
            Description = "Closes the nav panel.",
        },
        new()
        {
            Name = "CollapseAll",
            Type = "void",
            Description = "Collapses all items of the nav.",
        },
        new()
        {
            Name = "CollapseItem",
            Type = "Task",
            Description = "Collapses an item of the nav, and does nothing when it is already collapsed.",
        },
        new()
        {
            Name = "ExpandAll",
            Type = "void",
            Description = "Expands all items of the nav in non-SingleExpand mode.",
        },
        new()
        {
            Name = "ExpandItem",
            Type = "Task",
            Description = "Expands an item of the nav, and does nothing when it is already expanded.",
        },
        new()
        {
            Name = "FocusItem",
            Type = "ValueTask",
            Description = "Moves the focus to an item of the nav, opening the branches it is nested in when it is not rendered yet.",
        },
        new()
        {
            Name = "FocusSearchBox",
            Type = "Task",
            Description = "Moves the focus to the search box of the nav panel, opening the panel out of its toggled state first when the search box is not on screen.",
        },
        new()
        {
            Name = "IsItemExpanded",
            Type = "bool",
            Description = "Whether an item of the nav is currently expanded.",
        },
        new()
        {
            Name = "Open",
            Type = "Task",
            Description = "Opens the nav panel.",
        },
        new()
        {
            Name = "SelectItem",
            Type = "Task",
            Description = "Selects an item of the nav programmatically, exactly like a click on that item would in the manual mode.",
        },
        new()
        {
            Name = "Toggle",
            Type = "Task",
            Description = "Toggles the nav panel if possible.",
        },
        new()
        {
            Name = "ToggleItem",
            Type = "Task",
            Description = "Toggles an item of the nav.",
        }
    ];

    private readonly List<ComponentCssVariable> componentCssVariables =
    [
        new()
        {
            Name = "--bit-NavPanel-background",
            DefaultValue = "--bit-clr-bg-pri",
            Description = "Fill of the panel. Accent paints its content over it.",
        },
        new()
        {
            Name = "--bit-NavPanel-width",
            DefaultValue = "auto",
            Description = "Width of the open panel. The Width parameter wins; FitWidth and FullWidth ignore it.",
        },
        new()
        {
            Name = "--bit-NavPanel-toggled-width",
            DefaultValue = "96px (64px on the drawer, 48px with NoPad)",
            Description = "Width of the rail. The ToggledWidth parameter wins.",
        },
        new()
        {
            Name = "--bit-NavPanel-padding",
            DefaultValue = "16px (0 on the drawer)",
            Description = "Inset of the panel. NoPad removes it.",
        },
        new()
        {
            Name = "--bit-NavPanel-container-padding",
            DefaultValue = "8px",
            Description = "Inset of the content inside the panel. NoPad removes it.",
        },
        new()
        {
            Name = "--bit-NavPanel-gap",
            DefaultValue = "16px",
            Description = "Space between the header, the search box, the items and the footer.",
        },
        new()
        {
            Name = "--bit-NavPanel-radius",
            DefaultValue = "var(--bit-shp-radius-sheet)",
            Description = "Corner radius of the panel, for a floating sidebar.",
        },
        new()
        {
            Name = "--bit-NavPanel-border-width",
            DefaultValue = "0",
            Description = "Width of the rule along the edge the panel turns to the page (the inline end, or the inline start with Placement End). A forced-colors mode always draws it.",
        },
        new()
        {
            Name = "--bit-NavPanel-border-color",
            DefaultValue = "--bit-clr-brd-sec",
            Description = "Color of that rule.",
        },
        new()
        {
            Name = "--bit-NavPanel-header-icon-size",
            DefaultValue = "38px",
            Description = "Largest width and height of the logo of IconUrl.",
        },
        new()
        {
            Name = "--bit-NavPanel-shadow",
            DefaultValue = "none",
            Description = "Elevation of the column of a wide screen, for a floating panel (with the radius and the border).",
        },
        new()
        {
            Name = "--bit-NavPanel-drawer-shadow",
            DefaultValue = "--bit-shd-sheet",
            Description = "Elevation of the drawer.",
        },
        new()
        {
            Name = "--bit-NavPanel-overlay-background",
            DefaultValue = "--bit-clr-bg-overlay",
            Description = "Fill of the overlay behind the drawer. The overlay sits beside the panel, so set it on an ancestor or :root.",
        },
        new()
        {
            Name = "--bit-NavPanel-overlay-backdrop-filter",
            DefaultValue = "none",
            Description = "Filter over the page behind the overlay, e.g. blur(4px). Set it on an ancestor or :root.",
        },
    ];

    private readonly List<ComponentSubEnum> componentSubEnums =
    [
        DemoSharedEnums.BitColor(),
        DemoSharedEnums.BitNavAriaCurrent(),
        DemoSharedEnums.BitNavMatch(),
        DemoSharedEnums.BitNavMode(),
        new()
        {
            Id = "nav-panel-breakpoint-enum",
            Name = "BitNavPanelBreakpoint",
            Description = "The screen width below which a BitNavPanel stops being a column of the page and turns into an off-canvas drawer.",
            Items =
            [
                new()
                {
                    Name = "Never",
                    Description = "The panel is never a drawer: it stays a column of the page on every screen.",
                    Value = "0",
                },
                new()
                {
                    Name = "Sm",
                    Description = "The panel is a drawer below the sm breakpoint (600px).",
                    Value = "1",
                },
                new()
                {
                    Name = "Md",
                    Description = "The panel is a drawer below the md breakpoint (960px). This is the default.",
                    Value = "2",
                },
                new()
                {
                    Name = "Lg",
                    Description = "The panel is a drawer below the lg breakpoint (1280px).",
                    Value = "3",
                },
                new()
                {
                    Name = "Xl",
                    Description = "The panel is a drawer below the xl breakpoint (1920px).",
                    Value = "4",
                },
                new()
                {
                    Name = "Always",
                    Description = "The panel is a drawer on every screen, opened and closed through IsOpen.",
                    Value = "5",
                }
            ]
        },
        DemoSharedEnums.BitPlacement(),
        DemoSharedEnums.BitNavRenderType(),
        DemoSharedEnums.BitNavItemTemplateRenderMode(),
        DemoSharedEnums.BitLinkRels(),
        DemoSharedEnums.BitSize(),
    ];


    
    private bool basicIsOpen;
    private bool fitWidthIsOpen;
    private bool fullWidthIsOpen;
    private bool widthIsOpen;
    private bool expandOnHoverIsOpen;
    private bool noToggleIsOpen;
    private bool iconUrlIsOpen;
    private bool headerTextIsOpen;
    private bool searchIsOpen;
    private bool selectionIsOpen;
    private bool singleExpandIsOpen;
    private bool customIsOpen;
    private bool isAdmin = true;
    private bool optionsIsOpen;
    private bool behaviorIsOpen;
    private bool templateIsOpen;
    private bool eventIsOpen;
    private bool colorIsOpen;
    private bool externalIconIsOpen;
    private bool sizeIsOpen;
    private bool classStyleIsOpen;
    private bool cssVariablesIsOpen;
    private bool rtlIsOpen;
    private bool groupedIsOpen;
    private bool drawerIsOpen;
    private bool alwaysDrawerIsOpen;
    private bool stickyIsOpen;
    private bool cascadeIsOpen;
    private bool cascadeOwnIsOpen;
    private bool a11yIsOpen;

    private readonly BitNavPanelParams[] navPanelParams =
    [
        new()
        {
            ExpandOnHover = true,
            SearchBoxPlaceholder = "Find a page...",
            NoResultsText = "No page matches.",
            ToggleAriaLabel = "Collapse or expand the menu",
            SearchAnnouncementProvider = count => count == 1 ? "One page matches." : $"{count} pages match.",
        }
    ];

    private readonly Func<int, string?> a11ySearchAnnouncement = count => count switch
    {
        0 => "No page matches.",
        1 => "One page matches.",
        _ => $"{count} pages match."
    };

    private bool publicApiIsOpen;
    private BitNavPanel<BitNavItem> navPanelRef = default!;

    private string? searchText;
    private string? lastSearchedTerm;

    private BitNavItem? selectedItem;

    private BitNavItem? onItemClick;
    private BitNavItem? onItemToggle;

    // The expanded state of a nav item lives on the item itself, so every example that opens or closes a
    // group gets a tree of its own: one list shared between two of them would carry what was opened here
    // into the other - and the AllExpanded of the StickyEnds panel would open the groups of both.
    private readonly List<BitNavItem> basicNavItems = CreateBasicNavItems();
    private readonly List<BitNavItem> fitWidthNavItems = CreateBasicNavItems();
    private readonly List<BitNavItem> fullWidthNavItems = CreateBasicNavItems();
    private readonly List<BitNavItem> widthNavItems = CreateBasicNavItems();
    private readonly List<BitNavItem> expandOnHoverNavItems = CreateBasicNavItems();
    private readonly List<BitNavItem> noToggleNavItems = CreateBasicNavItems();
    private readonly List<BitNavItem> iconUrlNavItems = CreateBasicNavItems();
    private readonly List<BitNavItem> headerTextNavItems = CreateBasicNavItems();
    private readonly List<BitNavItem> searchNavItems = CreateBasicNavItems();
    private readonly List<BitNavItem> drawerNavItems = CreateBasicNavItems();
    private readonly List<BitNavItem> behaviorNavItems = CreateBasicNavItems();
    private readonly List<BitNavItem> alwaysDrawerNavItems = CreateBasicNavItems();
    private readonly List<BitNavItem> templateNavItems = CreateBasicNavItems();
    private readonly List<BitNavItem> cascadeNavItems = CreateBasicNavItems();
    private readonly List<BitNavItem> cascadeOwnNavItems = CreateBasicNavItems();
    private readonly List<BitNavItem> a11yNavItems = CreateBasicNavItems();
    private readonly List<BitNavItem> colorNavItems = CreateBasicNavItems();
    private readonly List<BitNavItem> sizeSmallNavItems = CreateBasicNavItems();
    private readonly List<BitNavItem> sizeMediumNavItems = CreateBasicNavItems();
    private readonly List<BitNavItem> sizeLargeNavItems = CreateBasicNavItems();
    private readonly List<BitNavItem> classStyleNavItems = CreateBasicNavItems();
    private readonly List<BitNavItem> cssVariablesNavItems = CreateBasicNavItems();
    private readonly List<BitNavItem> publicApiNavItems = CreateBasicNavItems();
    private readonly List<BitNavItem> singleExpandNavItems = CreateExpansionNavItems();
    private readonly List<BitNavItem> groupedNavItems = CreateExpansionNavItems();
    private readonly List<BitNavItem> stickyNavItems = CreateExpansionNavItems();

    private static List<BitNavItem> CreateBasicNavItems() =>
    [
        new()
        {
            Text = "Home",
            IconName = BitIconName.Home,
            Url = "HomePage",
            Data = 13,
        },
        new()
        {
            Text = "AdminPanel",
            IconName = BitIconName.Admin,
            ChildItems =
            [
                new() {
                    Text = "Dashboard",
                    IconName = BitIconName.BarChartVerticalFill,
                    Url = "DashboardPage",
                    Data = 63,
                },
                new() {
                    Text = "Categories",
                    IconName = BitIconName.BuildQueue,
                    Url = "CategoriesPage",
                },
                new() {
                    Text = "Products",
                    IconName = BitIconName.Product,
                    Url = "ProductsPage",
                }
            ]
        },
        new()
        {
            Text = "Todo",
            IconName = BitIconName.ToDoLogoOutline,
            Url = "TodoPage",
        },
        new()
        {
            Text = "Settings",
            IconName = BitIconName.Equalizer,
            Url = "SettingsPage",
            Data = 85,
        },
        new()
        {
            Text = "Terms",
            IconName = BitIconName.EntityExtraction,
            Url = "TermsPage",
        }
    ];

    private static List<BitNavItem> CreateExpansionNavItems() =>
    [
        new()
        {
            Text = "Home",
            IconName = BitIconName.Home,
            Url = "HomePage",
            Data = 13,
        },
        new()
        {
            Text = "AdminPanel",
            IconName = BitIconName.Admin,
            ChildItems =
            [
                new() {
                    Text = "Dashboard",
                    IconName = BitIconName.BarChartVerticalFill,
                    Url = "DashboardPage",
                    Data = 63,
                },
                new() {
                    Text = "Categories",
                    IconName = BitIconName.BuildQueue,
                    Url = "CategoriesPage",
                },
                new() {
                    Text = "Products",
                    IconName = BitIconName.Product,
                    Url = "ProductsPage",
                }
            ]
        },
        new()
        {
            Text = "Todo",
            IconName = BitIconName.ToDoLogoOutline,
            Url = "TodoPage",
        },
        new()
        {
            Text = "Settings",
            IconName = BitIconName.Equalizer,
            ChildItems =
            [
                new() {
                    Text = "Views",
                    IconName = BitIconName.BarChartVerticalFill,
                    Url = "ViewsPage",
                    Data = 63,
                },
                new() {
                    Text = "Users",
                    IconName = BitIconName.BuildQueue,
                    Url = "UsersPage",
                }
            ]
        },
        new()
        {
            Text = "Terms",
            IconName = BitIconName.EntityExtraction,
            Url = "TermsPage",
        }
    ];

    // The manual mode reports the clicked item instead of following it, so none of these items carries a
    // URL: an item with one is still a link, and the click that selects it would leave this page.
    private readonly List<BitNavItem> selectionNavItems =
    [
        new()
        {
            Text = "Home",
            IconName = BitIconName.Home,
        },
        new()
        {
            Text = "AdminPanel",
            IconName = BitIconName.Admin,
            ChildItems =
            [
                new() { Text = "Dashboard", IconName = BitIconName.BarChartVerticalFill },
                new() { Text = "Categories", IconName = BitIconName.BuildQueue },
                new() { Text = "Products", IconName = BitIconName.Product }
            ]
        },
        new()
        {
            Text = "Todo",
            IconName = BitIconName.ToDoLogoOutline,
        },
        new()
        {
            Text = "Settings",
            IconName = BitIconName.Equalizer,
        },
        new()
        {
            Text = "Terms",
            IconName = BitIconName.EntityExtraction,
        }
    ];

    private List<BitNavItem> eventNavItems =
    [
        new()
        {
            Text = "Home",
            IconName = BitIconName.Home,
        },
        new()
        {
            Text = "AdminPanel",
            IconName = BitIconName.Admin,
            ChildItems =
            [
                new() {
                    Text = "Dashboard",
                    IconName = BitIconName.BarChartVerticalFill,
                },
                new() {
                    Text = "Categories",
                    IconName = BitIconName.BuildQueue,
                },
                new() {
                    Text = "Products",
                    IconName = BitIconName.Product,
                }
            ]
        },
        new()
        {
            Text = "Todo",
            IconName = BitIconName.ToDoLogoOutline,
        },
        new()
        {
            Text = "Settings",
            IconName = BitIconName.Equalizer,
        },
        new()
        {
            Text = "Terms",
            IconName = BitIconName.EntityExtraction,
        }
    ];
    private List<BitNavItem> rtlNavItems =
    [
        new()
        {
            Text = "خانه",
            IconName = BitIconName.Home,
            Url = "HomePage",
        },
        new()
        {
            Text = "ادمین پنل",
            IconName = BitIconName.Admin,
            ChildItems =
            [
                new() {
                    Text = "داشبورد",
                    IconName = BitIconName.BarChartVerticalFill,
                    Url = "DashboardPage",
                },
                new() {
                    Text = "دسته‌ها",
                    IconName = BitIconName.BuildQueue,
                    Url = "CategoriesPage",
                },
                new() {
                    Text = "کالاها",
                    IconName = BitIconName.Product,
                    Url = "ProductsPage",
                }
            ]
        },
        new()
        {
            Text = "وظایف",
            IconName = BitIconName.ToDoLogoOutline,
            Url = "TodoPage",
        },
        new()
        {
            Text = "تنظیمات",
            IconName = BitIconName.Equalizer,
            Url = "SettingsPage"
        },
        new()
        {
            Text = "قوانین",
            IconName = BitIconName.EntityExtraction,
            Url = "TermsPage",
        }
    ];

    // Only the members whose names differ from the ones of BitNavItem are mapped here; the rest (Url, for
    // instance) keep matching by convention.
    private static readonly BitNavNameSelectors<CustomNavItem> customSelectors = new()
    {
        Text = { Name = nameof(CustomNavItem.Name) },
        IconName = { Name = nameof(CustomNavItem.Glyph) },
        ChildItems = { Name = nameof(CustomNavItem.Children) },
    };

    private readonly List<CustomNavItem> customNavItems =
    [
        new()
        {
            Name = "Home",
            Glyph = BitIconName.Home,
            Url = "HomePage",
        },
        new()
        {
            Name = "AdminPanel",
            Glyph = BitIconName.Admin,
            Children =
            [
                new() { Name = "Dashboard", Glyph = BitIconName.BarChartVerticalFill, Url = "DashboardPage" },
                new() { Name = "Categories", Glyph = BitIconName.BuildQueue, Url = "CategoriesPage" },
                new() { Name = "Products", Glyph = BitIconName.Product, Url = "ProductsPage" }
            ]
        },
        new()
        {
            Name = "Settings",
            Glyph = BitIconName.Equalizer,
            Url = "SettingsPage",
        }
    ];

    private readonly List<BitNavItem> externalIconNavItems =
    [
        new()
        {
            Text = "Home",
            Icon = BitIconInfo.Fa("solid house"),
            Url = "HomePage",
        },
        new()
        {
            Text = "AdminPanel",
            Icon = BitIconInfo.Fa("solid user-shield"),
            ChildItems =
            [
                new() { Text = "Dashboard", Icon = BitIconInfo.Fa("solid chart-simple"), Url = "DashboardPage" },
                new() { Text = "Products", Icon = BitIconInfo.Fa("solid box"), Url = "ProductsPage" }
            ]
        },
        new()
        {
            Text = "Settings",
            Icon = BitIconInfo.Fa("solid gear"),
            Url = "SettingsPage",
        }
    ];

    public class CustomNavItem
    {
        public string? Name { get; set; }
        public string? Glyph { get; set; }
        public string? Url { get; set; }
        public List<CustomNavItem>? Children { get; set; }
    }

    private void HandleOnItemClick(BitNavItem item)
    {
        onItemClick = item;
    }

    private void HandleOnItemToggle(BitNavItem item)
    {
        onItemToggle = item;
    }
}
