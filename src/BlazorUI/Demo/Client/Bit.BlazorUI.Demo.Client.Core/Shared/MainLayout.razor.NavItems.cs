namespace Bit.BlazorUI.Demo.Client.Core.Shared;

public partial class MainLayout
{

    public static readonly List<BitNavItem> NavItems =
    [
        new() { Text = "Overview", Url = "/overview" },
        new() { Text = "Getting started", Url = "/getting-started" },
        // Right after Getting started, which summarizes it and links here: how a published app downloads
        // only the css and js it uses - the publish-time trimming and the lazy scripts.
        new() { Text = "Trimming", Url = "/trimming", Description = "BundleSize, LazyScripts, Publish" },
        // Next to the setup pages: connecting an agent to the MCP server is one of the first things an
        // app does, and the page is a working client rather than a description of one.
        new() { Text = "MCP server", Url = "/mcp-server", Description = "AI, Agent, Copilot, Cursor, Claude, Tools" },
        // The searchable index of the whole library. It used to share a route with Overview, which
        // meant the site had a "Docs" page and a "Components" page that were the same page.
        new() { Text = "All components", Url = "/components", Description = "Catalog, Gallery, Index" },
        new()
        {
            Text = "Buttons",
            ChildItems =
            [
                new() { Text = "ActionButton", Url = "/components/actionbutton", AdditionalUrls = ["/components/action-button"] },
                new() { Text = "Button", Url = "/components/button", AdditionalUrls = ["/components/compoundbutton", "/components/compound-button", "/components/iconbutton", "/components/icon-button"], Description = "CompoundButton, IconButton, LoadingButton", Data = "FAB, Floating Action Button, Submit" },
                new() { Text = "ButtonGroup", Url = "/components/button-group", Description = "SegmentedControl, SegmentedButton, ToggleGroup" },
                new() { Text = "MenuButton", Url = "/components/menubutton", AdditionalUrls = ["/components/menu-button"], Description = "DropdownButton, SplitButton, Menu" },
                new() { Text = "ScrollToTop", Url = "/components/scrolltotop", AdditionalUrls = ["/components/scroll-to-top"], Description = "BackToTop, GoToTop", Data = "Scroll to top, Back to top, Go to top, Return to top, Top of page, Floating button" },
                new() { Text = "ToggleButton", Url = "/components/togglebutton", AdditionalUrls = ["/components/toggle-button"] }
            ]
        },
        new()
        {
            Text = "Inputs",
            ChildItems =
            [
                // The forms guide heads the inputs it ties together, the way the theming guide heads its group.
                new() { Text = "Forms", Url = "/forms", Description = "EditForm, Validation, DataAnnotations" },
                new() { Text = "Calendar", Url = "/components/calendar", Match = BitNavMatch.Prefix },
                new() { Text = "Checkbox", Url = "/components/checkbox", AdditionalUrls = ["/components/check-box"] },
                new() { Text = "ChoiceGroup", Url = "/components/choicegroup", AdditionalUrls = ["/components/choice-group"], Description = "Radio, RadioButton" },
                new() { Text = "Dropdown", Url = "/components/dropdown", Description = "Select, ComboBox, MultiSelect", Data = "Chips" },
                new() { Text = "FileInput", Url = "/components/fileinput", AdditionalUrls = ["/components/file-input"], Match = BitNavMatch.Prefix },
                new() { Text = "FileUpload", Url = "/components/fileupload", AdditionalUrls = ["/components/file-upload"], Match = BitNavMatch.Prefix },
                new() { Text = "ListBox", Url = "/components/listbox", AdditionalUrls = ["/components/list-box"], Description = "SelectList, Listbox, MultiSelectList", Data = "List box, Select list, Multi select, Single select, Pick list, Selectable list, Option list, Inline select" },
                new() { Text = "NumberField", Url = "/components/numberfield", AdditionalUrls = ["/components/numerictextfield", "/components/numeric-text-field", "/components/spinbutton", "/components/spin-button"], Description = "NumberInput", Match = BitNavMatch.Prefix },
                new() { Text = "OtpInput", Url = "/components/otpinput", AdditionalUrls = ["/components/otp-input"], Description = "PinInput, VerificationCode, OneTimePassword" },
                new() { Text = "Rating", Url = "/components/rating", Description = "Rate, Stars", Data = "Review, Score, Feedback" },
                new() { Text = "SearchBox", Url = "/components/searchbox", AdditionalUrls = ["/components/search-box"], Description = "AutoComplete, Typeahead" },
                new() { Text = "Slider", Url = "/components/slider", Description = "Range" },
                new() { Text = "TagsInput", Url = "/components/tagsinput", AdditionalUrls = ["/components/tags-input"], Description = "Chips, Tokens", Data = "TagBox, TokenInput, ChipInput, TagField, Keywords, Labels, Recipients, Multiple", Match = BitNavMatch.Prefix },
                new() { Text = "TextField", Url = "/components/textfield", AdditionalUrls = ["/components/text-field"], Description = "TextInput, TextArea, PasswordField", Match = BitNavMatch.Prefix },
                new() { Text = "Toggle", Url = "/components/toggle", Description = "Switch" },
                new()
                {
                    Text = "Pickers",
                    ChildItems =
                    [
                        new() { Text = "CircularTimePicker", Url = "/components/circulartimepicker", AdditionalUrls = ["/components/circular-time-picker"], Match = BitNavMatch.Prefix },
                        new() { Text = "ColorPicker", Url = "/components/colorpicker", AdditionalUrls = ["/components/color-picker"], Description = "ColorPalette, Swatch", Data = "Hex, RGB, HSL, HSV, Alpha, Transparency, Eyedropper, Contrast" },
                        new() { Text = "DatePicker", Url = "/components/datepicker", AdditionalUrls = ["/components/date-picker"], Description = "MonthPicker, YearPicker, DateTimePicker", Match = BitNavMatch.Prefix },
                        new() { Text = "DateRangePicker", Url = "/components/daterangepicker", AdditionalUrls = ["/components/date-range-picker"], Description = "DateTimeRangePicker", Match = BitNavMatch.Prefix },
                        new() { Text = "TimePicker", Url = "/components/timepicker", AdditionalUrls = ["/components/time-picker"] },
                    ]
                },
            ]
        },
        new()
        {
            Text = "Layouts",
            ChildItems =
            [
                new() { Text = "Container", Url = "/components/container", Data = "Max width, Centered column, Content width, Page width, Gutter, Wrapper, Section" },
                new() { Text = "Footer", Url = "/components/footer" },
                new() { Text = "Grid", Url = "/components/grid" },
                new() { Text = "Header", Url = "/components/header", Description = "AppBar, TopBar" },
                new() { Text = "Layout", Url = "/components/layout" },
                new() { Text = "Spacer", Url = "/components/spacer" },
                new() { Text = "Stack", Url = "/components/stack", Description = "WrapPanel" },
            ],
        },
        new()
        {
            Text = "Lists",
            ChildItems =
            [
                new() { Text = "BasicList", Url = "/components/basiclist", AdditionalUrls = ["/components/basic-list"] },
                new() { Text = "Carousel", Url = "/components/carousel", Description = "SlideShow" },
                new() { Text = "Sortable", Url = "/components/sortable", Description = "SortableList, ReorderableList, DragAndDropList", Data = "Drag and drop, Reorder, Sort, Kanban, Board, Backlog, To-do list, Playlist, Queue, Priority, Ranking, Form builder, Palette, Clone, Tree, Nested lists, Swap, Multi-drag, Drag handle, Keyboard, SortableJS", AdditionalUrls = ["/components/sortable-list"], Match = BitNavMatch.Prefix },
                new() { Text = "Swiper", Url = "/components/swiper", Description = "TouchSlider" },
                new() { Text = "Timeline", Url = "/components/timeline" },
                new() { Text = "Virtualize", Url = "/components/virtualize", Description = "VirtualScroll, Windowing" },
            ]
        },
        new()
        {
            Text = "Navs",
            ChildItems =
            [
                new() { Text = "Breadcrumb", Url = "/components/breadcrumb" },
                new() { Text = "DropMenu", Url = "/components/dropmenu" },
                new() { Text = "Nav", Url = "/components/nav", Description = "Tree, TreeView" },
                new() { Text = "NavBar", Url = "/components/navbar", Description = "NavMenu, TabPanel, TabBar, BottomNavigation" },
                new() { Text = "Pagination", Url = "/components/pagination" },
                new() { Text = "Pivot", Url = "/components/pivot", Description = "Tab, TabPage" },
                new() { Text = "Stepper", Url = "/components/stepper", Description = "Steps, Wizard, ProgressSteps", Data = "Step indicator, Multi-step form, Checkout steps, Onboarding, Progress tracker, Linear steps, Vertical steps" },
            ]
        },
        new()
        {
            Text = "Notifications",
            ChildItems =
            [
                new() { Text = "Badge", Url = "/components/badge" },
                new() { Text = "EmptyState", Url = "/components/emptystate", AdditionalUrls = ["/components/empty-state"], Description = "Empty, NoData, ZeroState, BlankSlate", Data = "Empty list, No items, No results, No data, Placeholder, Zero state, Blank state, Nothing here, First run" },
                new() { Text = "Message", Url = "/components/message", AdditionalUrls = ["/components/messagebar", "/components/message-bar"], Description = "Alert, MessageBar" },
                new() { Text = "Persona", Url = "/components/persona", Description = "Avatar" },
                new() { Text = "SnackBar", Url = "/components/snackbar", Description = "Toast" },
                new() { Text = "Tag", Url = "/components/tag", Description = "Chip" },
            ]
        },
        new()
        {
            Text = "Progress",
            ChildItems =
            [
                new() { Text = "Loading", Url = "/components/loading" },
                new() { Text = "Progress", Url = "/components/progress", AdditionalUrls = ["/components/progressindicator", "/components/progress-indicator", "/components/progressbar", "/components/spinner"], Description = "ProgressIndicator, ProgressBar, Spinner" },
                new() { Text = "Shimmer", Url = "/components/shimmer", Description = "Skeleton" },
            ],
        },
        new()
        {
            Text = "Surfaces",
            ChildItems =
            [
                new() { Text = "Accordion", Url = "/components/accordion", Description = "Expander", Data = "Collapsible" },
                new() { Text = "Callout", Url = "/components/callout", Description = "Popover, Popup, HoverCard" },
                new() { Text = "Card", Url = "/components/card" },
                new() { Text = "Collapse", Url = "/components/collapse" },
                new() { Text = "Dialog", Url = "/components/dialog", Description = "AlertDialog" },
                new() { Text = "Modal", Url = "/components/modal", AdditionalUrls = ["/components/promodal"] },
                new() { Text = "ModalService", Url = "/components/modalservice", AdditionalUrls = ["/components/promodalservice"] },
                new() { Text = "Panel", Url = "/components/panel", AdditionalUrls = ["/components/propanel"], Description = "Drawer, Sheet, BottomSheet, Offcanvas" },
                new() { Text = "PanelService", Url = "/components/panelservice", AdditionalUrls = ["/components/panel-service"], Description = "SheetService, DrawerService" },
                new() { Text = "ScrollablePane", Url = "/components/scrollablepane", Description = "ScrollView, ScrollArea" },
                new() { Text = "Splitter", Url = "/components/splitter", Description = "SplitPane, Resizable" },
                new() { Text = "Tooltip", Url = "/components/tooltip" },
            ],
        },
        new()
        {
            Text = "Utilities",
            ChildItems =
            [
                new() { Text = "CascadingValueProvider", Url = "/components/cascadingvalueprovider" },
                new() { Text = "CodeBlock", Url = "/components/codeblock", AdditionalUrls = ["/components/code-block"], Description = "CodeSnippet, Snippet", Data = "Code, Pre, Syntax highlighting, Copy to clipboard, Copy button, Terminal, Shell, Command, Console, Monospace" },
                new() { Text = "Element", Url = "/components/element", Description = "DynamicElement, Slot", Data = "Tag, HtmlTag, Polymorphic, CustomElement, WebComponent, Wrapper" },
                new() { Text = "Embed", Url = "/components/embed", Description = "Iframe, VideoEmbed, ResponsiveEmbed", Data = "YouTube, Vimeo, Video, Map, iframe, Aspect ratio, Responsive video, Click to load, Facade, Lazy" },
                new() { Text = "FocusOnInvalidSubmit", Url = "/components/focusoninvalidsubmit", Description = "FocusFirstInvalid, ScrollToFirstError", Data = "EditForm, Validation, Submit, aria-invalid, Focus, Invalid field, Error" },
                new() { Text = "Icon", Url = "/components/icon", Description = "Glyph, Symbol" },
                new() { Text = "Image", Url = "/components/image", Description = "Img, Picture", Data = "Photo, Figure, Thumbnail, Lazy, Srcset, AspectRatio, Placeholder, Fallback" },
                new() { Text = "ImageViewer", Url = "/components/imageviewer", Description = "ZoomableImage, PanZoom, ImageZoom", Data = "Image viewer, Zoom, Pan, Pinch to zoom, Photo viewer, Magnify, Inspect, Floor plan, Diagram", AdditionalUrls = ["/components/image-viewer"] },
                new() { Text = "Label",  Url = "/components/label" },
                new() { Text = "Lazy", Url = "/components/lazy", Description = "InView, RenderOnVisible, Defer", Data = "Lazy render, Lazy load, Deferred rendering, Render on scroll, Viewport, IntersectionObserver, Below the fold, Placeholder" },
                new() { Text = "LazyLoad", Url = "/components/lazyload", AdditionalUrls = ["/components/lazy-load"], Description = "LazyAssembly, CodeSplitting", Data = "Lazy loading assemblies, BlazorWebAssemblyLazyLoad, LazyAssemblyLoader, WebAssembly payload, Download size, Startup, On demand" },
                new() { Text = "Link", Url = "/components/link", Description = "Anchor" },
                new() { Text = "LongPress", Url = "/components/longpress", AdditionalUrls = ["/components/long-press"], Description = "PressAndHold, TapAndHold", Data = "Long press, Press and hold, Tap and hold, Hold, Touch hold, Context menu on touch, Secondary action, Gesture" },
                new() { Text = "MediaQuery", Url = "/components/mediaquery", Description = "Breakpoint, Responsive", Data = "matchMedia, Hidden, Show, Hide, useMediaQuery" },
                new() { Text = "Overlay", Url = "/components/overlay", Description = "Backdrop, Scrim", Data = "Mask, Dim, BlockUI, ClickCatcher" },
                new() { Text = "Params", Url = "/components/params" },
                new() { Text = "PullToRefresh", Url = "/components/pulltorefresh", Description = "RefreshView, Refresher" },
                new() { Text = "Separator", Url = "/components/separator", Description = "Divider" },
                new() { Text = "Sticky", Url = "/components/sticky", Description = "Affix", Data = "Pin, Pinned, Sticky header, Frozen header, Frozen column, position sticky, Stuck, Scroll padding" },
                new() { Text = "SwipeTrap", Url = "/components/swipetrap", Description = "Gesture, Swipeable", Data = "Swipe, Drag, Pan, Flick, Touch, Pointer, SwipeArea, Hammer" },
                new() { Text = "Text", Url = "/components/text", Description = "Typography", Data = "Heading, Title, Paragraph, Caption, Truncate, Ellipsis, LineClamp, Clamp, Weight, Bold, Italic, Underline, Uppercase, Inline code" },
            ],
        },
        new()
        {
            Text = "Extras",
            ChildItems =
            [
                new() { Text = "AccordionList", Url = "/components/accordionlist", Description = "Expander, Accordion" },
                new() { Text = "AppShell", Url = "/components/appshell", Description = "SafeArea" },
                new() { Text = "AvatarGroup", Url = "/components/avatargroup", Description = "Facepile, PersonaGroup, AvatarStack", Data = "Avatars, Team members, People, Collaborators, Participants, Overflow, +N, Presence", AdditionalUrls = ["/components/avatar-group"] },
                new() { Text = "BlockEditor", Url = "/components/blockeditor", Description = "DocumentEditor, BlocksEditor", Data = "Block editor, Notion, Blocks, Document, Markdown, Rich text, Text editor, Headings, Lists, Tasks, To-do, Checklist, Quote, Code block, Divider, Undo, JSON", AdditionalUrls = ["/components/block-editor"] },
                new() { Text = "Chart", Url = "/components/chart", Description = "Graph, Plot", Data = "Line chart, Bar chart, Column chart, Area chart, Pie chart, Doughnut, Donut, Polar area, Radar, Spider, Scatter, Bubble, Mixed, Combo, Sparkline, Gauge, Waterfall, Error bars, Trendline, Annotations, Zoom, Chart.js", Match = BitNavMatch.Prefix },
                new() { Text = "CodeEditor", Url = "/components/codeeditor", Description = "SourceEditor, SyntaxEditor", Data = "Code editor, Syntax highlighting, Source code, Programming, Line numbers, IDE, Monaco, CodeMirror, Text editor, C#, JavaScript, TypeScript, JSON, HTML, CSS, SQL, YAML, Markdown, Undo", AdditionalUrls = ["/components/code-editor"] },
                new() { Text = "CommandPalette", Url = "/components/commandpalette", Description = "CommandMenu, Cmdk, Spotlight", Data = "Command palette, Ctrl+K, Cmd+K, Quick open, Go to anything, Launcher, Fuzzy search, Keyboard shortcuts, Actions, Search everything", AdditionalUrls = ["/components/command-palette"], Match = BitNavMatch.Prefix },
                new() { Text = "ContextMenu", Url = "/components/contextmenu", Description = "RightClickMenu, PopupMenu, ShortcutMenu", Data = "Context menu, Right click, Right-click menu, Shift+F10, Menu key, Popup menu, Actions menu", AdditionalUrls = ["/components/context-menu"] },
                new() { Text = "CopyButton", Url = "/components/copybutton", Description = "ClipboardButton, CopyToClipboardButton", Data = "Copy, Clipboard, Copy to clipboard, Copied, Code snippet, Share link, Install command", AdditionalUrls = ["/components/copy-button"] },
                new() { Text = "CountryPicker", Url = "/components/countrypicker", Description = "CountrySelector, CountrySelect", Data = "Country, Nationality, Country of residence, Billing country, Flag, ISO code", Match = BitNavMatch.Prefix },
                new() { Text = "Dashboard", Url = "/components/dashboard", Description = "WidgetBoard, WidgetDashboard", Data = "Widgets, Widget registry, Customize, Edit mode, Tiles, Cards, Charts, KPI, Layout, Drag and drop, Resize, Analytics, Admin panel" },
                new() { Text = "DataGrid", Url = "/components/datagrid", AdditionalUrls = ["/components/data-grid"], Description = "DataTable, TreeGrid, TreeList", Match = BitNavMatch.Prefix },
                new() { Text = "DiffViewer", Url = "/components/diffviewer", Description = "DiffEditor, Diff, Compare", Data = "Diff viewer, Diff editor, Compare files, Text comparison, Code review, Side by side, Inline diff, Changes, Added, Removed, Git diff, Patch, Unified diff, Monaco diff, Versions, Revisions", AdditionalUrls = ["/components/diff-viewer"] },
                new() { Text = "ErrorBoundary", Url = "/components/errorboundary" },
                new() { Text = "FileManager", Url = "/components/filemanager", Description = "FileExplorer, FileBrowser, Explorer", Data = "File manager, File explorer, File browser, Folders, Files, Storage, Documents, Cloud drive, Directory, Details view, Breadcrumb, Picker", AdditionalUrls = ["/components/file-manager"] },
                new() { Text = "FilterBuilder", Url = "/components/filterbuilder", Description = "QueryBuilder, ConditionBuilder", Data = "Query, Rules, Conditions, Groups, Advanced filter, Search, Where, And, Or, Criteria, Expression", AdditionalUrls = ["/components/filter-builder"] },
                new() { Text = "Flag", Url = "/components/flag", Description = "Country, CountryFlag" },
                new() { Text = "FullCalendar", Url = "/components/fullcalendar", Description = "Scheduler, EventCalendar, Planner", Match = BitNavMatch.Prefix },
                new() { Text = "InfiniteScrolling", Url = "/components/infinitescrolling", Description = "InfiniteScroll, LoadMore", Data = "Endless scroll, Infinite list, Lazy loading, Feed, Chat, Paging" },
                new() { Text = "Kanban", Url = "/components/kanban", Description = "TaskBoard, Board", Data = "Kanban board, Task board, Scrum board, Agile, Backlog, Sprint, Workflow, Columns, Cards, To do, Doing, Done, Drag and drop, Trello, Jira, Project management" },
                new() { Text = "Map", Url = "/components/map", Description = "GeoMap, Maps", Data = "Leaflet, MapLibre, Mapbox, OpenLayers, ArcGIS, Azure Maps, Cesium, Globe, Markers, Pins, Clustering, GeoJSON, Tiles, Location, Geolocation, GIS", Match = BitNavMatch.Prefix },
                new() { Text = "MarkdownEditor", Url = "/components/markdowneditor", Description = "MdEditor", Data = "Markdown, Text editor, Rich text, Comment box, Notes, Preview, Toolbar", Match = BitNavMatch.Prefix },
                new() { Text = "MarkdownViewer", Url = "/components/markdownviewer", Description = "MdViewer, MD", Match = BitNavMatch.Prefix },
                new() { Text = "MessageBox", Url = "/components/messagebox", Description = "Confirm, Alert, MsgBox", Data = "Confirmation dialog, Alert dialog, Yes No, Ok Cancel, Are you sure, Question" },
                new() { Text = "NavPanel", Url = "/components/navpanel", Description = "Sidebar, NavigationDrawer, SideNav" },
                new() { Text = "NotificationCenter", Url = "/components/notificationcenter", Description = "NotificationBell, NotificationInbox, NotificationsPanel", Data = "Notifications, Bell, Inbox, Unread count, Notification history, Activity feed" },
                new() { Text = "PdfViewer", Url = "/components/pdfviewer", Description = "PdfReader, Pdf", Data = "PDF, Document viewer, Preview, Print, Thumbnails, Bookmarks, Find in document, Attachments, Fullscreen, Presentation", AdditionalUrls = ["/components/pdfreader"], Match = BitNavMatch.Prefix },
                new() { Text = "PhoneInput", Url = "/components/phoneinput", Match = BitNavMatch.Prefix },
                new() { Text = "PopConfirm", Url = "/components/popconfirm", Description = "Popconfirm, ConfirmPopover, ConfirmPopup", Data = "Confirm, Confirmation, Are you sure, Delete confirmation, Inline confirm, Popover, Alert dialog", AdditionalUrls = ["/components/pop-confirm"] },
                new() { Text = "ResourceTimeline", Url = "/components/resourcetimeline", Description = "ResourceScheduler, Gantt, ResourcePlanner", Data = "Timeline, Scheduler, Planner, Gantt chart, Roster, Allocations, Bookings, Shifts, Dispatch, Fleet, Crew, Rotations, Time zone, Zoom, Drag and drop, Canvas, SVG, HTML", Match = BitNavMatch.Prefix },
                new() { Text = "RichTextEditor", Url = "/components/richtexteditor", Description = "WysiwygEditor, HtmlEditor", Data = "WYSIWYG, Rich text, HTML editor, Text editor, Content editor, Comment box, Formatting, Toolbar, Mentions", Match = BitNavMatch.Prefix },
                new() { Text = "TextRotator", Url = "/components/textrotator", Description = "RotatingText, WordRotator, TextLoop", Data = "Rotating words, Word cycle, Flip words, Hero headline, Changing text, Ticker", AdditionalUrls = ["/components/text-rotator"] },
                new() { Text = "TextShimmer", Url = "/components/textshimmer", Description = "ShinyText, Skeleton, Loading, AI" },
                new() { Text = "TileLayout", Url = "/components/tilelayout", Description = "DashboardLayout, TileGrid", Data = "Dashboard, Tiles, Widgets, Cards, Grid layout, Drag and drop, Reorder, Arrange, Panels, Gridstack" },
                new() { Text = "TimeZonePicker", Url = "/components/timezonepicker", Description = "TimeZoneSelector, TimeZoneSelect, TzPicker", Data = "Time zone, Timezone, UTC offset, GMT offset, IANA, Olson, Windows time zone, TimeZoneInfo, Daylight saving time, DST, Detect time zone", Match = BitNavMatch.Prefix },
                new() { Text = "TransferList", Url = "/components/transferlist", Description = "PickList, DualListBox, Transfer", Data = "Pick list, Dual list, Two lists, Shuttle, Move items, Multi select, Assign, Members, Permissions, Columns, Search, Reorder, Sort order", AdditionalUrls = ["/components/transfer-list"] },
                new() { Text = "VirtualKeyboard", Url = "/components/virtualkeyboard", Description = "OnScreenKeyboard, TouchKeyboard, SoftKeyboard", Data = "Keyboard, On-screen keyboard, Touch keyboard, Soft keyboard, Kiosk, POS, Numpad, PIN pad, Dial pad, Persian keyboard, Arabic keyboard", AdditionalUrls = ["/components/virtual-keyboard"] },
            ]
        },
        // The components of the Bit.BlazorUI.AI package, under /components/ai/ like the Legacy ones under theirs, then
        // the scenarios: guide pages that put those components together into the cases an AI app actually has, under
        // /ai/scenarios/ so the component catalog (which counts what is under /components/) leaves them out.
        new()
        {
            Text = "AI",
            ChildItems =
            [
                new() { Text = "AiAgentRunView", Url = "/components/ai/agentrunview", Data = "Agent, Plan, Steps, Agentic, Workflow, Run, Progress" },
                new() { Text = "AiAgentStatusBadge", Url = "/components/ai/agentstatusbadge", Data = "Agent, Status, Running, Waiting, Failed, Completed" },
                new() { Text = "AiAgentStepView", Url = "/components/ai/agentstepview", Data = "Agent, Step, Plan, Timing, Summary" },
                new() { Text = "AiArtifactPartView", Url = "/components/ai/artifactpartview", Data = "Artifact, Document, Inline card" },
                new() { Text = "AiArtifactView", Url = "/components/ai/artifactview", Description = "Canvas", Data = "Artifact, Document, Code, Versions, Preview, Download, Sandboxed HTML" },
                new() { Text = "AiAttachmentChip", Url = "/components/ai/attachmentchip", Description = "FileChip", Data = "Attachment, File, Upload, Image preview" },
                new() { Text = "AiChat", Url = "/components/ai/chat", Description = "Chatbot, Assistant, Copilot", Data = "Chat UI, Conversation, LLM, GPT, Claude, OpenAI, Streaming, Messages, Composer" },
                new() { Text = "AiChatMessage", Url = "/components/ai/chatmessage", Description = "MessageBubble", Data = "Message, Bubble, Turn, User, Assistant" },
                new() { Text = "AiCitationMarker", Url = "/components/ai/citationmarker", Data = "Citation, Footnote, Reference, Source, Superscript" },
                new() { Text = "AiCodeBlockView", Url = "/components/ai/codeblockview", Description = "CodeBlock", Data = "Code, Syntax highlighting, Fenced code, Copy code, Line numbers" },
                new() { Text = "AiCollapsible", Url = "/components/ai/collapsible", Data = "Expander, Disclosure, Details, Summary" },
                new() { Text = "AiContextMeter", Url = "/components/ai/contextmeter", Description = "TokenMeter", Data = "Context window, Tokens, Usage, Limit" },
                new() { Text = "AiConversationList", Url = "/components/ai/conversationlist", Description = "ThreadList", Data = "Conversations, Threads, Chat history, Sidebar" },
                new() { Text = "AiCopyButton", Url = "/components/ai/copybutton", Description = "CopyToClipboard", Data = "Copy, Clipboard" },
                new() { Text = "AiDataTable", Url = "/components/ai/datatable", Data = "Table, Structured output, JSON array, Rows" },
                new() { Text = "AiEmptyState", Url = "/components/ai/emptystate", Data = "Welcome, Suggestions, Starter prompts, Placeholder" },
                new() { Text = "AiErrorView", Url = "/components/ai/errorview", Data = "Error, Retry, Rate limit, Failure" },
                new() { Text = "AiForm", Url = "/components/ai/form", Description = "SchemaForm", Data = "JSON Schema, Form builder, Confirmation, Structured input" },
                new() { Text = "AiGenerativeUiView", Url = "/components/ai/generativeuiview", Data = "Generative UI, Dynamic components, Model-rendered UI, Registry" },
                new() { Text = "AiImagePartView", Url = "/components/ai/imagepartview", Data = "Image, Generated image, Vision" },
                new() { Text = "AiJsonView", Url = "/components/ai/jsonview", Description = "JsonViewer", Data = "JSON, Tree, Inspector" },
                new() { Text = "AiMarkdownView", Url = "/components/ai/markdownview", Data = "Markdown, Rich text, Tables, Code, Math" },
                new() { Text = "AiMessageActions", Url = "/components/ai/messageactions", Data = "Copy, Regenerate, Edit, Feedback, Thumbs up, Thumbs down" },
                new() { Text = "AiMessageList", Url = "/components/ai/messagelist", Description = "Transcript", Data = "Messages, Conversation, Chat history, Virtualized, Auto scroll" },
                new() { Text = "AiMessagePartView", Url = "/components/ai/messagepartview", Data = "Message part, Renderer, Dispatcher" },
                new() { Text = "AiModelSelector", Url = "/components/ai/modelselector", Description = "ModelPicker", Data = "LLM, Model, Provider, Capabilities" },
                new() { Text = "AiOptionsProvider", Url = "/components/ai/optionsprovider", Data = "Options, Strings, Localization, Cascading, Configuration" },
                new() { Text = "AiPromptInput", Url = "/components/ai/promptinput", Description = "Composer, ChatInput", Data = "Prompt, Message box, Slash commands, Mentions, Attachments, Send" },
                new() { Text = "AiReasoningPartView", Url = "/components/ai/reasoningpartview", Data = "Reasoning, Thinking, Thoughts, Chain of thought" },
                new() { Text = "AiRendererBoundary", Url = "/components/ai/rendererboundary", Data = "Error boundary, Fallback, Custom renderer" },
                new() { Text = "AiScrollToLatest", Url = "/components/ai/scrolltolatest", Data = "Scroll, Jump to bottom, New messages" },
                new() { Text = "AiSourceCard", Url = "/components/ai/sourcecard", Data = "Source, Citation, Reference, Link preview" },
                new() { Text = "AiSourceList", Url = "/components/ai/sourcelist", Data = "Sources, Citations, References, Bibliography" },
                new() { Text = "AiStreamingMarkdown", Url = "/components/ai/streamingmarkdown", Data = "Streaming, Markdown, Tokens, Typewriter, Incremental" },
                new() { Text = "AiStructuredDataView", Url = "/components/ai/structureddataview", Data = "Structured output, Partial JSON, Schema" },
                new() { Text = "AiTextPartView", Url = "/components/ai/textpartview", Data = "Text, Streaming, Caret" },
                new() { Text = "AiThinkingIndicator", Url = "/components/ai/thinkingindicator", Description = "TypingIndicator", Data = "Thinking, Generating, Loading dots, Waiting" },
                new() { Text = "AiTokenUsageView", Url = "/components/ai/tokenusageview", Data = "Tokens, Usage, Cost, Throughput, Latency" },
                new() { Text = "AiToolApproval", Url = "/components/ai/toolapproval", Data = "Approve, Deny, Human in the loop, Consent, Permission, Destructive" },
                new() { Text = "AiToolCallView", Url = "/components/ai/toolcallview", Description = "FunctionCall", Data = "Tool, Tool use, Function calling, Arguments, Progress" },
                new() { Text = "AiToolResultView", Url = "/components/ai/toolresultview", Data = "Tool result, Function result, Output" },
                new() { Text = "AiVoiceInput", Url = "/components/ai/voiceinput", Description = "Dictation, SpeechToText", Data = "Voice, Microphone, Speech recognition" },
                new()
                {
                    Text = "Scenarios",
                    ChildItems =
                    [
                        new() { Text = "Basic chat", Url = "/ai/scenarios/basic" },
                        new() { Text = "Streaming", Url = "/ai/scenarios/streaming" },
                        new() { Text = "Reasoning", Url = "/ai/scenarios/reasoning" },
                        new() { Text = "Conversations", Url = "/ai/scenarios/conversations" },
                        new() { Text = "Attachments", Url = "/ai/scenarios/attachments" },
                        new() { Text = "Commands and mentions", Url = "/ai/scenarios/commands" },
                        new() { Text = "Citations", Url = "/ai/scenarios/citations" },
                        new() { Text = "Artifacts", Url = "/ai/scenarios/artifacts" },
                        new() { Text = "Structured output", Url = "/ai/scenarios/structured" },
                        new() { Text = "Tool calling", Url = "/ai/scenarios/tools" },
                        new() { Text = "Tool approval", Url = "/ai/scenarios/approval" },
                        new() { Text = "Custom tool UI", Url = "/ai/scenarios/custom-tool" },
                        new() { Text = "Parallel tools", Url = "/ai/scenarios/parallel-tools" },
                        new() { Text = "Multi-step agent", Url = "/ai/scenarios/agent" },
                        new() { Text = "Agent asks a question", Url = "/ai/scenarios/agent-input" },
                        new() { Text = "Agent failure", Url = "/ai/scenarios/agent-failure" },
                        new() { Text = "Generative UI", Url = "/ai/scenarios/generative" },
                        new() { Text = "Forms", Url = "/ai/scenarios/forms" },
                        new() { Text = "Models and usage", Url = "/ai/scenarios/usage" },
                        new() { Text = "Errors and retry", Url = "/ai/scenarios/errors" },
                        new() { Text = "Streaming from a server", Url = "/ai/scenarios/server" },
                        new() { Text = "Long conversations", Url = "/ai/scenarios/performance" },
                        new() { Text = "Options & theming", Url = "/ai/scenarios/options-theming" },
                    ]
                },
            ]
        },
        new()
        {
            Text = "Legacy",
            ChildItems =
            [
                new() { Text = "ChartLegacy", Url = "/components/legacy/chart" },
                new() { Text = "DataGridLegacy", Url = "/components/legacy/datagrid", AdditionalUrls = ["/components/quickgrid", "/components/quick-grid"] },
                new() { Text = "MarkdownEditorLegacy", Url = "/components/legacy/markdowneditor" },
                new() { Text = "MarkdownViewerLegacy", Url = "/components/legacy/markdownviewer" },
                new() { Text = "PdfReaderLegacy", Url = "/components/legacy/pdfreader" },
                new() { Text = "RichTextEditorLegacy", Url = "/components/legacy/richtexteditor" },
            ]
        },
        new()
        {
            Text = "Theming",
            ChildItems =
            [
                new() { Text = "Theming", Url = "/theming", Description = "Theme, DesignTokens, Dark, Light" },
                new() { Text = "AccentColorSwitcher", Url = "/components/accentcolorswitcher", Description = "Accent, Brand, Theming" },
                new() { Text = "ThemeSwitcher", Url = "/components/themeswitcher", Description = "DesignSystem, DarkMode, Theming" },
            ]
        },
        new() { Text = "Iconography", Url = "/iconography" },
    ];
}

