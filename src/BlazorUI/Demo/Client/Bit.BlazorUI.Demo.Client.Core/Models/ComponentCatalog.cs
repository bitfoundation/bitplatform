using Bit.BlazorUI.Demo.Client.Core.Shared;

namespace Bit.BlazorUI.Demo.Client.Core.Models;

/// <summary>
/// The one list of components the documentation site works from: the components gallery, the home
/// page's index and the prev/next pager at the foot of every demo page all read it.
/// <para>
/// It is DERIVED from <see cref="MainLayout.NavItems"/> rather than written out a second time. The
/// nav is already the authority on which components exist, what they are called and where they
/// live, and the old home page kept a hand-maintained copy of the same list - which is exactly the
/// kind of duplicate that drifts the moment a component is added. All this file adds is the part
/// the nav has no room for: a one-line summary and a category glyph.
/// </para>
/// </summary>
public static class ComponentCatalog
{
    /// <summary>Every documented component, in nav order.</summary>
    public static IReadOnlyList<ComponentCatalogItem> Items { get; }

    /// <summary>The same components grouped the way the nav groups them.</summary>
    public static IReadOnlyList<ComponentCatalogCategory> Categories { get; }

    /// <summary>
    /// The distinct NuGet packages the catalog spans, in the order the categories introduce them.
    /// Counted rather than written out, so the figure the index quotes cannot drift from the
    /// packages the nav actually reaches.
    /// </summary>
    public static IReadOnlyList<string> Packages { get; }

    private static readonly Dictionary<string, int> _indexByUrl;


    static ComponentCatalog()
    {
        var categories = new List<ComponentCatalogCategory>();

        foreach (var navItem in MainLayout.NavItems)
        {
            if (navItem.ChildItems is null || navItem.ChildItems.Count == 0) continue;

            AddCategory(categories, navItem.Text!, navItem.ChildItems);
        }

        Categories = categories;
        Items = [.. categories.SelectMany(c => c.Items)];
        Packages = [.. Items.Select(i => i.Package).Distinct(StringComparer.Ordinal)];

        // Position rather than the item itself, because the pager needs the neighbours too. Last
        // one wins is fine: no two nav entries share a Url, and a hypothetical duplicate would only
        // ever be the same page. A page's other routes (/components/date-picker) point at it too, so
        // its topic links and canonical address are built from its Url whichever route it was reached
        // through; a primary Url is never overwritten by another item's alias.
        _indexByUrl = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < Items.Count; i++)
        {
            _indexByUrl[Items[i].Url] = i;
        }
        for (var i = 0; i < Items.Count; i++)
        {
            foreach (var url in Items[i].AdditionalUrls)
            {
                _indexByUrl.TryAdd(url, i);
            }
        }
    }


    /// <summary>
    /// The catalog entry for a demo page's route, or null when the route is not a component page
    /// (the prose pages, or a component whose nav entry was removed).
    /// </summary>
    public static ComponentCatalogItem? Find(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return null;

        return IndexOf(url) is int index ? Items[index] : null;
    }

    /// <summary>
    /// The components a term matches, the closest match first: by name, then by the names the
    /// component is also known by, then by the words that only describe it (see
    /// <see cref="ComponentCatalogItem.Relevance"/>). Ties are broken towards the shorter name -
    /// between two components whose names start the same way, the term covers more of the shorter
    /// one - and then towards nav order, so the result of a term never depends on anything else.
    /// </summary>
    /// <param name="term">What the reader typed. A blank term matches everything, in nav order.</param>
    /// <param name="take">How many to return at most; zero or less returns all of them.</param>
    public static IReadOnlyList<ComponentCatalogItem> Search(string? term, int take = 0)
    {
        if (string.IsNullOrWhiteSpace(term))
        {
            return take > 0 ? [.. Items.Take(take)] : Items;
        }

        var key = term.Trim().ToLowerInvariant();

        var ranked = Items.Select((item, index) => (item, index, score: item.Relevance(key)))
                          .Where(entry => entry.score != ComponentCatalogItem.NoMatch)
                          .OrderBy(entry => entry.score)
                          .ThenBy(entry => entry.item.Name.Length)
                          .ThenBy(entry => entry.index)
                          .Select(entry => entry.item);

        return [.. take > 0 ? ranked.Take(take) : ranked];
    }

    /// <summary>
    /// The entries either side of a page in the flattened catalog, which is what the pager at the
    /// foot of a demo page offers as "previous" and "next". Both ends are null-safe: the first page
    /// has no previous and the last has no next.
    /// </summary>
    public static (ComponentCatalogItem? Previous, ComponentCatalogItem? Next) Neighbors(string? url)
    {
        if (IndexOf(url) is not int index) return (null, null);

        return (index > 0 ? Items[index - 1] : null,
                index < Items.Count - 1 ? Items[index + 1] : null);
    }

    private static int? IndexOf(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return null;

        var path = Normalize(url);

        if (_indexByUrl.TryGetValue(path, out var index)) return index;

        // A topic of a page split into topics (/components/commandpalette/search) is that component's page too.
        // One segment up and no further, and only below /components/: /components/ai/chat is a page of its own.
        if (path.StartsWith("/components/", StringComparison.OrdinalIgnoreCase) is false) return null;

        var lastSlash = path.LastIndexOf('/');

        return lastSlash > "/components".Length && _indexByUrl.TryGetValue(path[..lastSlash], out index) ? index : null;
    }


    private static void AddCategory(List<ComponentCatalogCategory> categories, string name, IList<BitNavItem> navItems)
    {
        var items = new List<ComponentCatalogItem>();
        var nested = new List<BitNavItem>();

        // Read before the loop rather than after it: the category's glyph is what a component with
        // no entry of its own in _icons falls back to, so an item cannot be built without it.
        var (categoryIcon, blurb) = _categoryMeta.GetValueOrDefault(name, (BitIconName.Puzzle, string.Empty));
        var package = PackageOf(name);

        foreach (var navItem in navItems)
        {
            // A group nested inside a group - "Pickers" under "Inputs" - is a category in its own
            // right in the gallery, where there is no room for two levels of nesting. It is held
            // back until this category has been added, so it lands after its parent rather than
            // before it: the nav lists Pickers last among the Inputs, and recursing here would put
            // the whole Pickers category ahead of the Inputs one.
            if (navItem.ChildItems?.Count > 0)
            {
                nested.Add(navItem);
                continue;
            }

            // The Theming group mixes the theming guide in with its two components. Only pages under
            // /components are components.
            if (navItem.Url?.StartsWith("/components/", StringComparison.OrdinalIgnoreCase) is not true) continue;

            var itemName = navItem.Text!;
            var summary = _summaries.GetValueOrDefault(itemName, string.Empty);

            items.Add(new ComponentCatalogItem
            {
                Name = itemName,
                Url = navItem.Url!,
                AdditionalUrls = navItem.AdditionalUrls?.ToArray() ?? [],
                Category = name,
                Aliases = navItem.Description,
                Keywords = navItem.Data?.ToString(),
                Summary = summary,
                IconName = _icons.GetValueOrDefault(itemName, categoryIcon),
                Package = _packageOverrides.GetValueOrDefault(itemName, package),
                // Built once here rather than on every keystroke of the gallery's search box: the
                // catalog is ~150 items and the box filters on every character.
                SearchText = $"{itemName} {name} {navItem.Description} {navItem.Data} {summary}".ToLowerInvariant()
            });
        }

        if (items.Count > 0)
        {
            categories.Add(new ComponentCatalogCategory
            {
                Name = name,
                IconName = categoryIcon,
                Summary = blurb,
                Package = package,
                Packages = [.. items.Select(i => i.Package).Distinct(StringComparer.Ordinal)],
                Items = items
            });
        }

        foreach (var navItem in nested)
        {
            AddCategory(categories, navItem.Text!, navItem.ChildItems);
        }
    }

    private static string Normalize(string url)
    {
        // The pager and the gallery compare routes, and a route can arrive with the origin attached
        // (NavigationManager.Uri), with a trailing slash, or with a fragment.
        var value = url.Trim();

        var hashIndex = value.IndexOf('#');
        if (hashIndex >= 0) value = value[..hashIndex];

        var queryIndex = value.IndexOf('?');
        if (queryIndex >= 0) value = value[..queryIndex];

        value = value.TrimEnd('/');

        var componentsIndex = value.IndexOf("/components/", StringComparison.OrdinalIgnoreCase);

        return componentsIndex >= 0 ? value[componentsIndex..] : value;
    }


    /// <summary>
    /// Which project a category's components are compiled into. Derived from the category rather
    /// than listed per component, because the split is the nav's own grouping: the Extras group and
    /// the two theming switchers are the Extras package, the AI group is the AI package, the Legacy
    /// group is the Legacy package, and everything else is the one assembly the core stylesheet
    /// styles. The components of the Extras group that ship in a package split out of Extras are the
    /// exceptions, listed in <see cref="_packageOverrides"/>.
    /// </summary>
    private static string PackageOf(string category) => category switch
    {
        "Extras" or "Theming" => "Bit.BlazorUI.Extras",
        "AI" => "Bit.BlazorUI.AI",
        "Legacy" => "Bit.BlazorUI.Legacy",
        _ => "Bit.BlazorUI"
    };

    /// <summary>
    /// The components of the Extras group that ship in a package of their own, split out of Extras
    /// (Bit.BlazorUI.Extras.*), by their nav text. They stay in the group - the nav groups by what a
    /// component is, and they are still the Extras family - while the card, the badge and the
    /// component page name the package an app has to reference. Written out rather than read off the
    /// components' types, which would load the assemblies as the site starts: the WebAssembly client
    /// downloads each with the pages that show it (Routes.razor). BitPackagesTests checks every one
    /// against the assembly the component ships in.
    /// </summary>
    private static readonly Dictionary<string, string> _packageOverrides = new(StringComparer.Ordinal)
    {
        ["BlockEditor"] = "Bit.BlazorUI.Extras.Editors",
        ["Chart"] = "Bit.BlazorUI.Extras.Chart",
        ["DataGrid"] = "Bit.BlazorUI.Extras.DataGrid",
        ["FileManager"] = "Bit.BlazorUI.Extras.FileManager",
        ["FilterBuilder"] = "Bit.BlazorUI.Extras.DataGrid",
        ["FullCalendar"] = "Bit.BlazorUI.Extras.Scheduling",
        ["MarkdownEditor"] = "Bit.BlazorUI.Extras.Editors",
        ["MarkdownViewer"] = "Bit.BlazorUI.Extras.Editors",
        ["PdfViewer"] = "Bit.BlazorUI.Extras.Pdf",
        ["ResourceTimeline"] = "Bit.BlazorUI.Extras.Scheduling",
        ["RichTextEditor"] = "Bit.BlazorUI.Extras.Editors",
    };


    private static readonly Dictionary<string, (string Icon, string Summary)> _categoryMeta = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Buttons"] = (BitIconName.ButtonControl, "Trigger actions, open menus, and hold a pressed state."),
        ["Inputs"] = (BitIconName.TextField, "Collect and validate everything a form needs."),
        ["Pickers"] = (BitIconName.DateTime, "Drop-down controls for dates, times, and colors."),
        ["Layouts"] = (BitIconName.GridViewMedium, "Structure a page: headers, footers, grids, and stacks."),
        ["Lists"] = (BitIconName.CustomList, "Render collections as lists, carousels, and timelines."),
        ["Navs"] = (BitIconName.GlobalNavButton, "Move people around an app and show them where they are."),
        ["Notifications"] = (BitIconName.Ringer, "Tell people what happened, and how important it was."),
        ["Progress"] = (BitIconName.ProgressLoopOuter, "Show that work is happening, and how far along it is."),
        ["Surfaces"] = (BitIconName.Tiles, "Containers that hold content: cards, dialogs, panels, popovers."),
        ["Utilities"] = (BitIconName.Toolbox, "Small building blocks the other components are made of."),
        ["Extras"] = (BitIconName.Puzzle, "Larger components that ship in the separate Extras package."),
        ["AI"] = (BitIconName.Robot, "Chat, streaming, tools, agents and generative UI for AI apps, in the AI package."),
        ["Legacy"] = (BitIconName.History, "Previous implementations, kept unchanged for backward compatibility."),
        ["Theming"] = (BitIconName.Color, "Ready-made chrome for switching design system, scheme, and accent."),
    };

    // One glyph per component, so the gallery can be scanned rather than read. Chosen to say what
    // the component looks like on screen where a glyph can - a Checkbox is a checkbox, a Slider a
    // slider - and what it is for where none can. A component missing from here falls back to its
    // category's glyph, so the map may lag the nav without leaving a card blank.
    //
    // Two deliberate repeats: a Legacy component carries the same glyph as the component that
    // replaced it, because it IS that component's earlier implementation and the "Legacy" badge on
    // the card is what separates them.
    private static readonly Dictionary<string, string> _icons = new(StringComparer.OrdinalIgnoreCase)
    {
        // Buttons
        ["ActionButton"] = BitIconName.LightningBolt,
        ["Button"] = BitIconName.ButtonControl,
        ["ButtonGroup"] = BitIconName.Group,
        ["MenuButton"] = BitIconName.ContextMenu,
        ["ScrollToTop"] = BitIconName.Up,
        ["ToggleButton"] = BitIconName.PowerButton,

        // Inputs
        ["Calendar"] = BitIconName.Calendar,
        ["Checkbox"] = BitIconName.Checkbox,
        ["ChoiceGroup"] = BitIconName.RadioBtnOn,
        ["Dropdown"] = BitIconName.Combobox,
        ["FileInput"] = BitIconName.OpenFile,
        ["FileUpload"] = BitIconName.Upload,
        ["ListBox"] = BitIconName.BulletedList,
        ["NumberField"] = BitIconName.NumberField,
        ["OtpInput"] = BitIconName.PasswordField,
        ["Rating"] = BitIconName.FavoriteStar,
        ["SearchBox"] = BitIconName.Search,
        ["Slider"] = BitIconName.Slider,
        ["TagsInput"] = BitIconName.TagGroup,
        ["TextField"] = BitIconName.TextField,
        ["Toggle"] = BitIconName.ToggleRight,

        // Pickers
        ["CircularTimePicker"] = BitIconName.Clock,
        ["ColorPicker"] = BitIconName.Eyedropper,
        ["DatePicker"] = BitIconName.CalendarDay,
        ["DateRangePicker"] = BitIconName.CalendarWeek,
        ["TimePicker"] = BitIconName.Timer,

        // Layouts
        ["Container"] = BitIconName.SingleColumn,
        ["Footer"] = BitIconName.Footer,
        ["Grid"] = BitIconName.GridViewMedium,
        ["Header"] = BitIconName.Header,
        ["Layout"] = BitIconName.WebTemplate,
        ["Spacer"] = BitIconName.Spacer,
        ["Stack"] = BitIconName.Stack,

        // Lists
        ["BasicList"] = BitIconName.BulletedList,
        ["Carousel"] = BitIconName.Slideshow,
        ["Swiper"] = BitIconName.TouchPointer,
        ["Timeline"] = BitIconName.Timeline,

        // Navs
        ["Breadcrumb"] = BitIconName.Breadcrumb,
        ["DropMenu"] = BitIconName.ExpandMenu,
        ["Nav"] = BitIconName.BulletedTreeList,
        ["NavBar"] = BitIconName.SecondaryNav,
        ["Pagination"] = BitIconName.Page,
        ["Pivot"] = BitIconName.BrowserTab,
        ["Stepper"] = BitIconName.NumberedList,

        // Notifications
        ["Badge"] = BitIconName.Badge,
        ["EmptyState"] = BitIconName.Inbox,
        ["Message"] = BitIconName.Message,
        ["Persona"] = BitIconName.Contact,
        ["SnackBar"] = BitIconName.Feedback,
        ["Tag"] = BitIconName.Tag,

        // Progress
        ["Loading"] = BitIconName.ProgressRingDots,
        ["Progress"] = BitIconName.ProgressLoopOuter,
        ["Shimmer"] = BitIconName.Glimmer,

        // Surfaces
        ["Accordion"] = BitIconName.CollapseContent,
        ["Callout"] = BitIconName.TextCallout,
        ["Card"] = BitIconName.Section,
        ["Collapse"] = BitIconName.CollapseContentSingle,
        ["Dialog"] = BitIconName.Questionnaire,
        ["Modal"] = BitIconName.FullScreen,
        ["ModalService"] = BitIconName.Code,
        ["PanelService"] = BitIconName.Code,
        ["Panel"] = BitIconName.SidePanel,
        ["ScrollablePane"] = BitIconName.ScrollUpDown,
        ["Splitter"] = BitIconName.Split,
        ["Tooltip"] = BitIconName.Info,

        // Utilities
        ["CascadingValueProvider"] = BitIconName.Share,
        ["CodeBlock"] = BitIconName.FileCode,
        ["Element"] = BitIconName.WebComponents,
        ["Embed"] = BitIconName.Embed,
        ["FocusOnInvalidSubmit"] = BitIconName.Focus,
        ["Icon"] = BitIconName.AppIconDefault,
        ["Image"] = BitIconName.FileImage,
        ["Label"] = BitIconName.Label,
        ["Lazy"] = BitIconName.RedEye,
        ["LazyLoad"] = BitIconName.Download,
        ["Link"] = BitIconName.Link,
        ["LongPress"] = BitIconName.TouchPointer,
        ["MediaQuery"] = BitIconName.Devices3,
        ["Overlay"] = BitIconName.HalfAlpha,
        ["Params"] = BitIconName.Settings,
        ["PullToRefresh"] = BitIconName.Refresh,
        ["Separator"] = BitIconName.Separator,
        ["Sticky"] = BitIconName.Pinned,
        ["SwipeTrap"] = BitIconName.Touch,
        ["Text"] = BitIconName.Font,

        // Extras
        ["AccordionList"] = BitIconName.CollapseAll,
        ["AppShell"] = BitIconName.Devices4,
        ["AvatarGroup"] = BitIconName.People,
        ["BlockEditor"] = BitIconName.BulletedTreeList,
        ["Chart"] = BitIconName.BarChartVertical,
        ["CodeEditor"] = BitIconName.Code,
        ["CommandPalette"] = BitIconName.CommandPrompt,
        ["ContextMenu"] = BitIconName.ContextMenu,
        ["CopyButton"] = BitIconName.Copy,
        ["CountryPicker"] = BitIconName.Globe,
        ["Dashboard"] = BitIconName.ViewDashboard,
        ["DataGrid"] = BitIconName.Table,
        ["DiffViewer"] = BitIconName.DiffSideBySide,
        ["ErrorBoundary"] = BitIconName.ErrorBadge,
        ["FileManager"] = BitIconName.FabricFolder,
        ["FilterBuilder"] = BitIconName.QueryList,
        ["Flag"] = BitIconName.Flag,
        ["FullCalendar"] = BitIconName.CalendarAgenda,
        ["ImageViewer"] = BitIconName.ZoomIn,
        ["InfiniteScrolling"] = BitIconName.DoubleChevronDown,
        ["Kanban"] = BitIconName.Taskboard,
        ["Map"] = BitIconName.MapPin,
        ["MarkdownEditor"] = BitIconName.MarkDownLanguage,
        ["MarkdownViewer"] = BitIconName.Preview,
        ["MessageBox"] = BitIconName.MessageFill,
        ["NavPanel"] = BitIconName.DockLeft,
        ["NotificationCenter"] = BitIconName.Ringer,
        ["PdfViewer"] = BitIconName.PDF,
        ["PhoneInput"] = BitIconName.Phone,
        ["PopConfirm"] = BitIconName.StatusCircleQuestionMark,
        ["ResourceTimeline"] = BitIconName.TimelineMatrixView,
        ["RichTextEditor"] = BitIconName.EditNote,
        ["Sortable"] = BitIconName.Sort,
        ["TextRotator"] = BitIconName.Sync,
        ["TextShimmer"] = BitIconName.ChatBot,
        ["TileLayout"] = BitIconName.Tiles,
        ["TimeZonePicker"] = BitIconName.WorldClock,
        ["TransferList"] = BitIconName.Switch,
        ["Virtualize"] = BitIconName.RowsGroup,
        ["VirtualKeyboard"] = BitIconName.KeyboardClassic,

        // AI
        ["AiAgentRunView"] = BitIconName.FlowChart,
        ["AiAgentStatusBadge"] = BitIconName.StatusCircleCheckmark,
        ["AiAgentStepView"] = BitIconName.TaskList,
        ["AiArtifactPartView"] = BitIconName.TextDocument,
        ["AiArtifactView"] = BitIconName.Document,
        ["AiAttachmentChip"] = BitIconName.Attach,
        ["AiChat"] = BitIconName.Chat,
        ["AiChatMessage"] = BitIconName.CommentActive,
        ["AiCitationMarker"] = BitIconName.NumberSymbol,
        ["AiCodeBlockView"] = BitIconName.FileCode,
        ["AiCollapsible"] = BitIconName.ChevronFold10,
        ["AiContextMeter"] = BitIconName.SpeedHigh,
        ["AiConversationList"] = BitIconName.ViewList,
        ["AiCopyButton"] = BitIconName.Copy,
        ["AiDataTable"] = BitIconName.TableComputed,
        ["AiEmptyState"] = BitIconName.Starburst,
        ["AiErrorView"] = BitIconName.Error,
        ["AiForm"] = BitIconName.FormLibrary,
        ["AiGenerativeUiView"] = BitIconName.AutoEnhanceOn,
        ["AiImagePartView"] = BitIconName.Photo2,
        ["AiJsonView"] = BitIconName.Variable,
        ["AiMarkdownView"] = BitIconName.ReadingMode,
        ["AiMessageActions"] = BitIconName.Like,
        ["AiMessageList"] = BitIconName.Comment,
        ["AiMessagePartView"] = BitIconName.AllApps,
        ["AiModelSelector"] = BitIconName.Processing,
        ["AiOptionsProvider"] = BitIconName.DeveloperTools,
        ["AiPromptInput"] = BitIconName.Send,
        ["AiReasoningPartView"] = BitIconName.Lightbulb,
        ["AiRendererBoundary"] = BitIconName.Shield,
        ["AiScrollToLatest"] = BitIconName.Down,
        ["AiSourceCard"] = BitIconName.Page,
        ["AiSourceList"] = BitIconName.Library,
        ["AiStreamingMarkdown"] = BitIconName.Edit,
        ["AiStructuredDataView"] = BitIconName.Database,
        ["AiTextPartView"] = BitIconName.PlainText,
        ["AiThinkingIndicator"] = BitIconName.More,
        ["AiTokenUsageView"] = BitIconName.Insights,
        ["AiToolApproval"] = BitIconName.Permissions,
        ["AiToolCallView"] = BitIconName.Repair,
        ["AiToolResultView"] = BitIconName.CheckList,
        ["AiVoiceInput"] = BitIconName.Microphone,

        // Legacy - the glyph of the component that replaced it, with the badge telling them apart.
        ["ChartLegacy"] = BitIconName.BarChartVertical,
        ["DataGridLegacy"] = BitIconName.Table,
        ["MarkdownEditorLegacy"] = BitIconName.MarkDownLanguage,
        ["MarkdownViewerLegacy"] = BitIconName.Preview,
        ["PdfReaderLegacy"] = BitIconName.PDF,
        ["RichTextEditorLegacy"] = BitIconName.EditNote,

        // Theming
        ["AccentColorSwitcher"] = BitIconName.Color,
        ["ThemeSwitcher"] = BitIconName.CircleHalfFull,
    };


    // One line per component: what it is for, not what it can do. The demo page's own Description
    // carries the full paragraph; this is the version that has to fit on a card next to a hundred
    // others.
    private static readonly Dictionary<string, string> _summaries = new(StringComparer.OrdinalIgnoreCase)
    {
        // Buttons
        ["ActionButton"] = "An icon-first, transparent button for inline actions like New, Edit or Share.",
        ["Button"] = "The primary way to trigger an action, in fill, outline and text variants, floating if needed.",
        ["ButtonGroup"] = "Joins related buttons into one unit, optionally single- or multi-select.",
        ["MenuButton"] = "A button that opens a menu of related actions, with submenus, check and choice items.",
        ["ScrollToTop"] = "A button back to the top of the page or a pane, floating in a corner and revealed once the reader has scrolled away.",
        ["ToggleButton"] = "A button that stays pressed and reports its state through aria-pressed or the ARIA mode it is given.",

        // Inputs
        ["Calendar"] = "A full inline calendar for browsing and picking a date, with optional time.",
        ["Checkbox"] = "A yes/no box with a label, and an indeterminate state for partial selections.",
        ["ChoiceGroup"] = "Radio buttons: pick exactly one value from a set of mutually exclusive options.",
        ["Dropdown"] = "Single or multi select from a list, with search, chips, grouping and virtualization.",
        ["FileInput"] = "The selection half of file handling: browse, drag and drop, capture from camera.",
        ["FileUpload"] = "The transport half: chunked, resumable uploads with per-file progress.",
        ["ListBox"] = "An always-visible list to pick one item or several from, bound and validated like any input.",
        ["NumberField"] = "A text field dedicated to numbers, with steppers, bounds and formatting.",
        ["OtpInput"] = "The row of boxes a one-time passcode is typed into, with paste and auto-advance.",
        ["Rating"] = "Turns an opinion into a row of stars: hover to preview, click to commit.",
        ["SearchBox"] = "An input for searching, with suggestions, debouncing and a clear button.",
        ["Slider"] = "Turns a number into a distance you can point at, single value or range.",
        ["TagsInput"] = "Turns free text into a list of short values confirmed with Enter.",
        ["TextField"] = "The way people enter and edit text, single line or multiline.",
        ["Toggle"] = "A switch for a setting that takes effect immediately.",

        // Pickers
        ["CircularTimePicker"] = "Picks a time from an analog clock dial the pointer snaps to.",
        ["ColorPicker"] = "The panel a color is chosen on: shade, hue, alpha and a live preview.",
        ["DatePicker"] = "A drop-down calendar for a single date, with a typeable text field.",
        ["DateRangePicker"] = "A drop-down calendar for a start and end date, with optional times.",
        ["TimePicker"] = "A drop-down for an hour and minute value, with a typeable text field.",

        // Layouts
        ["Container"] = "Centers the content of a page in a column with a maximum width and side gutters.",
        ["Footer"] = "The bar at the bottom of a site or an application.",
        ["Grid"] = "Divides the available width into equal columns and lays its items out on them.",
        ["Header"] = "The bar at the top of a site or an application.",
        ["Layout"] = "The base structure of an app: header, footer, nav panel and a scrolling middle.",
        ["Spacer"] = "Pushes flex siblings apart, absorbing whatever space is left over.",
        ["Stack"] = "A flexbox container that expresses direction, alignment and gap as parameters.",

        // Lists
        ["BasicList"] = "Renders a list of items into a scrolling region, one template per item.",
        ["Carousel"] = "A slideshow of items across sliding pages, with autoplay and indicators.",
        ["Swiper"] = "A touch slider: a swiping row of items with momentum and snapping.",
        ["Timeline"] = "Events in chronological order along a vertical or horizontal line.",

        // Navs
        ["Breadcrumb"] = "Shows where a page sits in the hierarchy, and the way back up.",
        ["DropMenu"] = "A button that opens a callout hosting any content: a list, a form, a filter.",
        ["Nav"] = "Links to the main areas of an app, and a tree view for hierarchical data.",
        ["NavBar"] = "A bar of navigation links to the main areas of an app, the way a mobile app puts its top-level destinations along the bottom of the screen.",
        ["Pagination"] = "Moves between pages of a long collection.",
        ["Pivot"] = "Tabs for switching between frequently accessed, distinct content categories.",
        ["Stepper"] = "The steps of a process in their order - done, current and upcoming - horizontally or vertically.",

        // Notifications
        ["Badge"] = "A small marker on another element: a count, a dot, a status.",
        ["EmptyState"] = "What a page, a panel or a list shows when it has nothing to show: an icon, a title, a line on what to do, and the actions to get going.",
        ["Message"] = "An inline bar for an error, a warning, or something worth knowing.",
        ["Persona"] = "A person: their avatar, name, secondary text and presence.",
        ["SnackBar"] = "A brief, dismissible notification that stacks in a corner of the screen.",
        ["Tag"] = "A compact chip for an attribute, a person or an asset - dismissible, selectable or clickable.",

        // Progress
        ["Loading"] = "Eighteen ready-made loading animations with one shared API.",
        ["Progress"] = "The completion status of an operation, determinate or indeterminate.",
        ["Shimmer"] = "A placeholder that stands in for content while it is being fetched.",

        // Surfaces
        ["Accordion"] = "Shows and hides one section of related content at a time.",
        ["Callout"] = "An anchored tip that teaches or guides without blocking the app.",
        ["Card"] = "A surface that wraps one subject, with a cover, a header, a body and a footer of its own.",
        ["Collapse"] = "Animates a block of content open and shut.",
        ["Dialog"] = "A temporary pop-up that takes focus and asks for a decision.",
        ["Modal"] = "A full overlay for content that has to be dealt with before anything else.",
        ["ModalService"] = "Opens modals from anywhere in the app, with any content.",
        ["PanelService"] = "Opens panels and bottom sheets from anywhere in the app, with any content.",
        ["Panel"] = "A sheet that slides in from an edge, with an optional header and footer.",
        ["ScrollablePane"] = "A scrolling box with themed scrollbars, faded edges and a scrolling API.",
        ["Splitter"] = "Divides a container into two sections the reader can resize.",
        ["Tooltip"] = "A short description that appears on hover or focus.",

        // Utilities
        ["CascadingValueProvider"] = "Cascades several values to child components without nesting providers.",
        ["CodeBlock"] = "Shows a block of syntax-highlighted code with a button that copies it, an optional header naming it, and a terminal look for shell commands.",
        ["Element"] = "Renders any HTML tag with the library's own styling parameters.",
        ["Embed"] = "Frames a video, a map or another site in an iframe at an aspect ratio that scales with its container, with an optional click-to-load placeholder.",
        ["FocusOnInvalidSubmit"] = "Moves the focus to the first invalid field of an EditForm when its submit fails.",
        ["Icon"] = "Renders a Fabric glyph, or an icon from any other set you point it at.",
        ["Image"] = "An image with fit, shape and responsive sources, loading states and a fallback.",
        ["Label"] = "Gives a name to a control or a group of controls.",
        ["Lazy"] = "Renders its content only once it comes into, or near, the viewport, and keeps it from then on - for heavy content further down a page.",
        ["LazyLoad"] = "Downloads the assemblies its content needs before it renders it, for a WebAssembly app that fetches a heavy package only where it shows it.",
        ["Link"] = "Navigates elsewhere, inside the app or out of it.",
        ["LongPress"] = "Raises an event when its content is pressed and held - touch, pen, mouse or the context-menu keys - for the secondary action a touch screen has instead of a right-click.",
        ["MediaQuery"] = "Renders content, or reports a state, by what a media query matches.",
        ["Overlay"] = "Covers the page or a container, catching its clicks to put the emphasis on what it hosts.",
        ["Params"] = "Cascades shared parameter objects so components inherit common defaults.",
        ["PullToRefresh"] = "Adds pull-down-to-refresh to a page or a scrolling element.",
        ["Separator"] = "Visually divides content into groups, with an optional label.",
        ["Sticky"] = "Pins an element in place while the rest of the page scrolls past.",
        ["SwipeTrap"] = "Traps swipe gestures - touch, mouse, pen or the arrow keys - and reports them as events.",
        ["Text"] = "Applies the theme's typography ramp to a run of text.",

        // Extras
        ["AccordionList"] = "An accordion that builds its expandable items from a single collection.",
        ["AppShell"] = "The cross-platform application container: safe areas, scroll state, chrome.",
        ["AvatarGroup"] = "The avatars of a group of people as overlapping coins, with a +N coin for the rest.",
        ["BlockEditor"] = "A Notion-style editor of typed blocks, bound to a document that reads and writes Markdown, HTML and JSON.",
        ["Chart"] = "A native Blazor charting component rendered entirely with SVG.",
        ["CodeEditor"] = "A code editor with syntax highlighting, line numbers and its own undo history, on a native text area.",
        ["CommandPalette"] = "The Ctrl+K box that fuzzy-searches every page, action and setting of an app and runs the one picked.",
        ["ContextMenu"] = "A menu opened where an area of the page is right-clicked, or with Shift+F10 or the Menu key.",
        ["CopyButton"] = "A button that copies a value to the clipboard and says so for a moment, to the eye and to screen readers.",
        ["CountryPicker"] = "A searchable country selector with flags, bound to a BitCountry.",
        ["Dashboard"] = "A dashboard put together from widgets of a registry, customized by moving and resizing them.",
        ["DataGrid"] = "An information-rich grid with sorting, filtering, paging and virtualization.",
        ["DiffViewer"] = "How one text became another, side by side or inline, with the changed lines and words marked.",
        ["ErrorBoundary"] = "Catches exceptions thrown by its children and renders a recoverable fallback UI.",
        ["FileManager"] = "Browses and manages the folders and files of a storage the app supplies, as a sortable list or tiles beside a folder tree, with previews.",
        ["FilterBuilder"] = "Puts a filter together out of conditions and nested AND/OR groups, to apply to a list or an IQueryable and store as JSON.",
        ["Flag"] = "Renders the flag of a country from its ISO code, dialing code or name.",
        ["FullCalendar"] = "A scheduler with day, week, month, year, agenda and resource views.",
        ["ImageViewer"] = "An image in a frame it is zoomed and panned in, by pointer, pinch, keyboard and buttons.",
        ["InfiniteScrolling"] = "Loads the next page of a list as the reader reaches the bottom.",
        ["Kanban"] = "A board of cards in columns that work moves through, dragged by pointer, touch or keyboard.",
        ["Map"] = "An interactive map with pluggable providers, markers, vectors and GeoJSON.",
        ["MarkdownEditor"] = "A native markdown editor with a toolbar, shortcuts and smart lists.",
        ["MarkdownViewer"] = "Renders Markdown to HTML entirely in C#, so it survives prerendering.",
        ["MessageBox"] = "A ready-made box for showing a message with a title, a body, a severity icon and the buttons it is answered with.",
        ["NavPanel"] = "A vertical navigation panel with search, grouping and a collapsed rail.",
        ["NotificationCenter"] = "A bell with an unread count that opens a panel listing the notifications the app's snack bar showed.",
        ["PdfViewer"] = "A pure-C# PDF viewer: no pdf.js, works in every render mode.",
        ["PhoneInput"] = "A phone number field with a searchable country selector and flags.",
        ["PopConfirm"] = "A confirmation asked in a small popup anchored to the action that needs it.",
        ["ResourceTimeline"] = "A resource planner: allocation bars on resource rows along a zoomable, time-zone-aware time axis.",
        ["RichTextEditor"] = "A native WYSIWYG editor written in C#, with a configurable toolbar.",
        ["Sortable"] = "A drag-and-drop sortable list: reorder items, or drag them between lists of a group, by pointer, touch or keyboard.",
        ["TextRotator"] = "Cycles through words or phrases in one place, without moving the text around it.",
        ["TextShimmer"] = "A gradient band sweeping across text, for AI-style streaming states.",
        ["TileLayout"] = "A grid of tiles a person arranges, each spanning columns and rows, moved by pointer, touch or keyboard.",
        ["TimeZonePicker"] = "A searchable time zone selector with UTC offsets, bound to a TimeZoneInfo or its IANA id.",
        ["TransferList"] = "Two lists that items are moved between, to choose some out of many as one validated input.",
        ["Virtualize"] = "Renders only the rows currently in view, for very long lists.",
        ["VirtualKeyboard"] = "An on-screen keyboard of language layouts and purpose pads (phone, PIN, POS, ...), typing into a value or into the focused input.",

        // AI
        ["AiAgentRunView"] = "An agent's run: its goal, its plan, each step's state and timing, and the question it is waiting on.",
        ["AiAgentStatusBadge"] = "A compact badge for the state of an agent run or one of its steps.",
        ["AiAgentStepView"] = "One step of an agent's plan, with its state, its timing and its summary or error.",
        ["AiArtifactPartView"] = "Marks the place in a message where it introduced an artifact.",
        ["AiArtifactView"] = "The panel an artifact lives in: versions, copy, download and full screen around its body.",
        ["AiAttachmentChip"] = "One attachment as a chip: a thumbnail or a glyph of its kind, its name, its size or its upload progress.",
        ["AiChat"] = "A complete chat - transcript, composer, empty state and suggestions - over one session.",
        ["AiChatMessage"] = "One message of a conversation, with its parts, its metadata and its actions.",
        ["AiCitationMarker"] = "The numbered marker placed where a claim is made, linking it to its source.",
        ["AiCodeBlockView"] = "A highlighted code block with a header naming its language or file, and a copy button.",
        ["AiCollapsible"] = "A header that shows and hides its content, the shell of reasoning and tool panels.",
        ["AiContextMeter"] = "How much of the model's context window a conversation has used, and when to worry.",
        ["AiConversationList"] = "A sidebar of conversations grouped by recency, with new, switch and delete.",
        ["AiCopyButton"] = "Copies a text to the clipboard and confirms that it did.",
        ["AiDataTable"] = "Renders a JSON array as a table, filling in row by row as it streams.",
        ["AiEmptyState"] = "What an empty conversation shows: a title, a line of help and starter prompts.",
        ["AiErrorView"] = "A failure the user can act on: what went wrong, the detail, and a retry when it can help.",
        ["AiForm"] = "A form built from a JSON Schema the model proposed, validated and confirmed by the user.",
        ["AiGenerativeUiView"] = "Renders a component the model chose from a registry, bound to the properties it supplied.",
        ["AiImagePartView"] = "An image a model generated or a tool returned, with its caption.",
        ["AiJsonView"] = "A collapsible tree for any JSON value.",
        ["AiMarkdownView"] = "Renders Markdown to HTML in C#: tables, code, math, citations, safe links.",
        ["AiMessageActions"] = "The row under an answer: copy, regenerate and feedback, with its model, usage and time.",
        ["AiMessageList"] = "The transcript of a conversation, following new content and virtualized when long.",
        ["AiMessagePartView"] = "Renders one part of a message with the view, or the custom renderer, of its kind.",
        ["AiModelSelector"] = "A picker for the model a conversation runs on, grouped by family or provider.",
        ["AiOptionsProvider"] = "Cascades the AI components' options - strings, render interval, what a message shows.",
        ["AiPromptInput"] = "The composer: a growing text box with attachments, slash commands, mentions and send.",
        ["AiReasoningPartView"] = "The model's reasoning in its own collapsed panel, timed and kept out of the answer.",
        ["AiRendererBoundary"] = "Keeps a custom renderer that throws from taking the conversation down with it.",
        ["AiScrollToLatest"] = "The button that jumps back to the newest message once the reader has scrolled away.",
        ["AiSourceCard"] = "One source of a citation: its title, site and link.",
        ["AiSourceList"] = "The deduplicated, numbered sources under an answer.",
        ["AiStreamingMarkdown"] = "Markdown that is still arriving, re-parsed only at its tail so it never flickers.",
        ["AiStructuredDataView"] = "Structured output as it streams: partial JSON repaired into a table, a tree or a renderer.",
        ["AiTextPartView"] = "A text part of a message, rendered as Markdown with its citations woven in.",
        ["AiThinkingIndicator"] = "Shows that the model is working before its first token arrives.",
        ["AiTokenUsageView"] = "A turn's tokens, cost, throughput and latency.",
        ["AiToolApproval"] = "Stops a risky tool call for a human decision: allow once, allow always, or decline.",
        ["AiToolCallView"] = "A tool call as a card: its arguments as they stream, its progress, its result.",
        ["AiToolResultView"] = "A tool result that arrived without its call, as some providers send it.",
        ["AiVoiceInput"] = "Dictation into the composer through the browser's speech recognition.",

        // Legacy
        ["ChartLegacy"] = "The original Chart.js based charting component.",
        ["DataGridLegacy"] = "The original data grid, previously named BitQuickGrid.",
        ["MarkdownEditorLegacy"] = "The original markdown editor.",
        ["MarkdownViewerLegacy"] = "The original marked.js based markdown viewer.",
        ["PdfReaderLegacy"] = "The original pdf.js based PDF reader.",
        ["RichTextEditorLegacy"] = "The original Quill based rich text editor.",

        // Theming
        ["AccentColorSwitcher"] = "Swatches that re-derive the whole palette from one brand color.",
        ["ThemeSwitcher"] = "Ready-made chrome for picking a design system and a light/dark scheme.",
    };
}
