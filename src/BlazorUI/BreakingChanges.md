# bit BlazorUI breaking changes

Breaking changes to the public API of the bit BlazorUI packages (`Bit.BlazorUI`, `Bit.BlazorUI.Extras` and the packages
split out of it, `Bit.BlazorUI.AI`, `Bit.BlazorUI.Assets`), newest version first, each with what to change in your code.

**A name removed or renamed since 10.5.0 fails your build** once you upgrade: the `Bit.BlazorUI` package ships an
analyzer that reports every one your code still uses - a parameter on a component (`BITBC001`), a component's tag or a
type (`BITBC002`), and one that moved to another package your app does not reference yet (`BITBC003`) - at the line it is
written on, with what to write instead. Without it most of them would build silently: a component renders an attribute
it does not take as an HTML attribute, and the setting does nothing. Set
`<BitBlazorUIBreakingChangeAnalyzer>false</BitBlazorUIBreakingChangeAnalyzer>` in the project file to turn it off, or
change one rule's severity in a `.globalconfig` beside the project file (`is_global = true`, then
`dotnet_diagnostic.BITBC001.severity = warning`), or silence it with `<NoWarn>$(NoWarn);BITBC001</NoWarn>`. An
`.editorconfig` cannot do it for the markup: those errors point into the `.razor` file, which no `.editorconfig` section
applies to. An AI agent connected
to the bit BlazorUI MCP server gets the same list from `GetBitBlazorUIBreakingChanges`, and the `upgrade-bit-blazorui`
prompt walks it through an upgrade. What changed without a name changing - markup, CSS classes, defaults, behaviour - is
only in this file.

**Fix the compiler's `CS0246` errors first.** The compiler stops before it runs any analyzer while a declaration - a field,
a property, a parameter, a return type, a base class - names a type it cannot find, so an app that still writes one of
these names there (`private List<BitFullCalendarEvent> _events`) gets `CS0246` for it, which names no package, and none of
the `BITBC` errors. The ones for what is left come with the next build, once every declaration compiles. A type that moved
is told by its name:

| The type starts with | Add the package |
|---|---|
| `BitFullCalendar`, `BitResourceTimeline` | `Bit.BlazorUI.Extras.Scheduling` |
| `BitChart` | `Bit.BlazorUI.Extras.Chart` |
| `BitDataGrid`, `BitFilterBuilder` | `Bit.BlazorUI.Extras.DataGrid` |
| `BitFileManager` | `Bit.BlazorUI.Extras.FileManager` |
| `BitPdf` | `Bit.BlazorUI.Extras.Pdf` |
| `BitRichTextEditor`, `BitBlock`, `BitMarkdown` | `Bit.BlazorUI.Extras.Editors` |

## 12.0.0

### `BitFullCalendar` and `BitResourceTimeline` ship in `Bit.BlazorUI.Extras.Scheduling`

The two scheduling components, and every public type of theirs (`BitFullCalendarEvent`, `BitFullCalendarSettings`,
`BitFullCalendarStrings`, `BitResourceTimelineConfig`, `BitResourceTimelineAllocation`, ... - their `Params`, `ClassStyles`,
enums and models), moved out of `Bit.BlazorUI.Extras` into a package of their own, `Bit.BlazorUI.Extras.Scheduling`. Their
names, their namespace (`Bit.BlazorUI`), their parameters, their CSS classes and variables and their behaviour are the
same; only the package they ship in is new. It references the core package alone and needs nothing registered, so a Blazor
WebAssembly app can lazy-load it with the pages that schedule rather than download it with the app (see "Lazy-loading the
Scheduling package" on the Trimming page).

An app that uses either component:

1. Adds the package: `dotnet add package Bit.BlazorUI.Extras.Scheduling`.
2. Links its stylesheet after the core one (and after Extras' where it has it):
   `<link rel="stylesheet" href="_content/Bit.BlazorUI.Extras.Scheduling/styles/bit.blazorui.extras.scheduling.css" />`.
3. Where it links the script bundles, links its script after the core one:
   `<script src="_content/Bit.BlazorUI.Extras.Scheduling/scripts/bit.blazorui.extras.scheduling.js"></script>`. An app on
   the lazy scripts (`BitBlazorUILazyScripts`) adds no tag.

Nothing else changes: `AddBitBlazorUIExtrasServices` never registered anything for them, and an app that uses nothing
else of Extras can drop that package. Without the package, the analyzer reports every tag and type name of theirs the app
still writes (`BITBC003`, naming the package) - unless one of the types is named in a declaration, where the compiler
reports `CS0246` and stops before the analyzer runs (above). With the analyzer turned off, a tag left behind renders as an
unknown element (the warning `RZ10012`) and a type name fails to compile (`CS0246`).

Unlike `BitSortable`'s (below), these types are not forwarded - Extras does not reference the new packages, so it cannot
forward to them - and a library compiled against an earlier `Bit.BlazorUI.Extras` that uses one of them fails to load it
(`TypeLoadException`) until it is rebuilt against the new package. The same goes for the Chart, DataGrid,
FileManager, Pdf and Editors packages below.

### `BitChart`, `BitDataGrid`, `BitFilterBuilder` and `BitFileManager` ship in packages of their own

The chart, the data grid with its filter builder, and the file manager moved out of `Bit.BlazorUI.Extras` as the scheduling
components did (above), each with every public type of its own: same names, namespace, parameters, CSS classes and variables
and behaviour, the core package alone beneath each, nothing to register, and a Blazor WebAssembly app can lazy-load each with
the pages that use it (the Trimming page has a section per package). An app adds the package of what it uses, links its
stylesheet after the core one and, where it links the script bundles, its script after the core one:

| Component | Package | Stylesheet and script, under `_content/<package>/` |
|---|---|---|
| `BitChart` | `Bit.BlazorUI.Extras.Chart` | `styles/bit.blazorui.extras.chart.css`, `scripts/bit.blazorui.extras.chart.js` |
| `BitDataGrid`, `BitFilterBuilder` | `Bit.BlazorUI.Extras.DataGrid` | `styles/bit.blazorui.extras.datagrid.css`, `scripts/bit.blazorui.extras.datagrid.js` |
| `BitFileManager` | `Bit.BlazorUI.Extras.FileManager` | `styles/bit.blazorui.extras.filemanager.css`, `scripts/bit.blazorui.extras.filemanager.js` |

The analyzer reports what is left (`BITBC003`).

### `BitPdfViewer` ships in `Bit.BlazorUI.Extras.Pdf`

The PDF viewer, the PDF engine it renders with and every public type of theirs (`BitPdfSource`, `BitPdfDocument`,
`BitPdfViewerStrings`, `BitPdfZoomMode`, ... - its `Params`, `ClassStyles`, enums, models and the engine's types) moved out
of `Bit.BlazorUI.Extras` into a package of their own, `Bit.BlazorUI.Extras.Pdf`, as the scheduling components did (above):
same names, namespace, parameters, CSS and behaviour, the core package alone beneath it, nothing to register, and a Blazor
WebAssembly app can lazy-load it with the pages that show a PDF ("Lazy-loading the Pdf package" on the Trimming page). An
app that uses it adds the package (`dotnet add package Bit.BlazorUI.Extras.Pdf`), links
`_content/Bit.BlazorUI.Extras.Pdf/styles/bit.blazorui.extras.pdf.css` after the core stylesheet and, where it links the
script bundles, `_content/Bit.BlazorUI.Extras.Pdf/scripts/bit.blazorui.extras.pdf.js` after the core script. The analyzer
reports what is left (`BITBC003`).

A new in-memory `Source` over the same byte array, under the same file name and password, is the same document now: the
viewer keeps what it shows rather than open it again, so markup that builds its source as it renders
(`Source="BitPdfSource.FromBytes(bytes, name)"`) no longer reloads the document on every render. A source at an address or
from a stream factory opens again whenever it is a new instance, as before; call `OpenAsync` to reload an in-memory one.

### `BitFileManager` previews a PDF through `PdfPreviewTemplate`

`BitFileManager` showed a PDF in its details pane in a `BitPdfViewer` of its own, which tied it to the viewer and its
engine. It no longer does: a PDF shows the large icon of its kind - and is not read at all - unless the new
`PdfPreviewTemplate` says how to show it. The template is handed the bytes the file manager read (up to 16 MB, through the
provider, a PDF at an address read by the browser as before) and the item:

```razor
<BitFileManager Provider="provider" ShowDetails>
    <PdfPreviewTemplate>
        <BitPdfViewer Source="BitPdfSource.FromBytes(context.Bytes, context.Item.Name)" ShowToolbar="false" />
    </PdfPreviewTemplate>
</BitFileManager>
```

which needs `Bit.BlazorUI.Extras.Pdf` (above). `PreviewTemplate` still replaces every preview, the PDF's included.

### `BitSortable` ships in the core package

`BitSortable` and its public types (`BitSortableParams`, `BitSortableClassStyles`, `BitSortableStrings`,
`BitSortableEventArgs<TItem>`, `BitSortableDirection`, `BitSortableInput`, `BitSortablePull`, `BitSortableAnnouncement`)
moved from `Bit.BlazorUI.Extras` into `Bit.BlazorUI`, so `BitBlockEditor` (below) can drag its blocks on it without
referencing Extras. Nothing to change: Extras references the core package and forwards each of those types to it, so code
compiled against an earlier version still runs, and its stylesheet and script are in `bit.blazorui.css` and
`bit.blazorui.js` now. An app that uses `BitSortable` and nothing else of Extras can drop that package.

### `BitVirtualize` and `BitImageViewer` ship in the core package

Both, with their public types, moved from `Bit.BlazorUI.Extras` into `Bit.BlazorUI` the same way, so `BitFileManager` (above)
can render them without referencing Extras. Nothing to change: Extras forwards each of their types to the core package, and
their stylesheets and scripts are in `bit.blazorui.css` and `bit.blazorui.js` now.

### `BitRichTextEditor`, `BitBlockEditor`, `BitMarkdownEditor` and `BitMarkdownViewer` ship in `Bit.BlazorUI.Extras.Editors`

The four editors, the Markdown engine they share (`BitMarkdownPipeline`, `BitMarkdownPipelines`, `BitMarkdownRenderer`, the
`BitMarkdown*` nodes, parsers and extensions) and every public type of theirs (`BitBlockDocument`, `BitRichTextEditorToolbar`,
`BitMarkdownEditorStrings`, ...) moved out of `Bit.BlazorUI.Extras` into a package of their own, `Bit.BlazorUI.Extras.Editors`,
as the scheduling components did (above): same names, namespace, parameters, CSS and behaviour, the core package alone
beneath it (`BitSortable`, above, included), nothing to register, and a Blazor WebAssembly app can lazy-load it with the
pages that edit or show rich text and Markdown ("Lazy-loading the Editors package" on the Trimming page). An app that uses
one of them adds the package (`dotnet add package Bit.BlazorUI.Extras.Editors`), links
`_content/Bit.BlazorUI.Extras.Editors/styles/bit.blazorui.extras.editors.css` after the core stylesheet and, where it links
the script bundles, `_content/Bit.BlazorUI.Extras.Editors/scripts/bit.blazorui.extras.editors.js` after the core script.
The analyzer reports what is left (`BITBC003`).

### Content reading what a component is not handed renders less often ([#16175](https://github.com/bitfoundation/bitplatform/issues/16175))

A few components stopped rendering what has not changed. Content of the app inside them that depends on something they are
not told about - a field of the page, a static - is drawn again a little later than it was:

- **The `ItemTemplate` of `BitCommandPalette`** renders again when its row changes or the page renders, not with every arrow
  key. The first row highlighted is also the first enabled one now.
- **A template of `BitFullCalendar`** whose component reads only the cascaded `BitFullCalendarStrings` or
  `BitFullCalendarSettings` renders again when it is handed parameters. One that has to follow the calendar takes the
  cascaded `BitFullCalendarState`, which notifies it of every change.
- **The table `BitChart` writes for screen readers** follows data edited in place once `Refresh()` is called, as the drawing
  already did.

### `BitCodeEditor` and `BitBlockEditor` look invalid while their value is

No name changes. In an `EditForm` whose validation refuses their value, the two editors used to get the `bit-inv` class and
look the same. They now take a border and a focus ring in the error color, as the other inputs do, and the texts of a
`BitBlockEditor` say `aria-invalid="true"`. If your stylesheet already draws a refused editor through `.bit-inv`, remove
those rules, or set `--bit-CodeEditor-invalid-color` and `--bit-BlockEditor-invalid-color` instead.

### `BitListBox`, `BitCalendar` and `BitBlockEditor` post their value under their `Name`

No name changes. The `Name` of these three was taken and never used, so a plain HTML form left them out. They now render
a `type="hidden"` input under it, as the other inputs do:

- `BitListBox` posts the selected value, or a field per selected value in `MultiSelect` mode, written in the invariant
  culture. A selected item whose value is `null` posts an empty field, and nothing selected posts no field.
- `BitCalendar` posts the selected day in the round-trip form of ISO 8601 (`2026-12-30T00:00:00.0000000+00:00`),
  whatever its `Culture` and `DateFormat`, and an empty field while no day is selected.
- `BitBlockEditor` posts its document as the JSON `BitBlockDocument.FromJson` reads. The form's submission is held until the
  editor has taken in what was typed last, then made again, so a `submit` listener on the window in the capture phase can
  hear it twice.

Without a `Name`, or while disabled, they render no field. If your form already carries the value in a hidden input of its
own under the same name, remove one of the two: the form would post both.

### The zoom buttons of `BitImageViewer` stay focusable at a limit

No name changes. *Zoom out*, *Zoom in* and *Fit to view* used to take the native `disabled` attribute once there was
nothing left for them to do, which dropped the keyboard focus out of the viewer on the very press that got there. They now
say so with `aria-disabled="true"` alone, and `disabled` is left for the `Disabled` parameter. In a stylesheet or a test
that reads `:disabled` or `[disabled]` on them, read `[aria-disabled="true"]`.

### Error messages and status texts take the readable shade of their color

No name changes. The error message of an input, a counter past its limit, the text of a step in error, a destructive command
of `BitCommandPalette` and the status line of a file were written in the main color of their role (`--bit-clr-err`,
`--bit-clr-suc`, `--bit-clr-wrn`), which is picked to fill a surface and is too light to be read in some themes. They are now
written in the role's foreground (`--bit-clr-err-fg` and its siblings), which is darker in a light theme and lighter in a
dark one. Borders, fills, focus rings and icons on their own keep the main color.

- To have the previous color back on one component, set its variable, such as
  `--bit-TextField-error-color: var(--bit-clr-err)`. Every variable is listed on the demo page of its component. The ones named
  `--bit-<Component>-invalid-color` (and the `error` ones of `BitNumberField`, `BitToggle`, `BitFileInput`, `BitStepper`,
  `BitRichTextEditor`, `BitMarkdownEditor` and `BitAiForm`) paint the borders as well, and the focus ring of some.
- `BitCommandPalette` has no variable for it (nor do `BitBlockEditor` and `BitPdfViewer`): its destructive commands and its
  errors read `--bit-clr-err-fg` itself. Set that token on the component, which changes everything inside it that reads it:
  `<BitCommandPalette Style="--bit-clr-err-fg: var(--bit-clr-err)" />`.
- To have it back everywhere, set the foreground of each role, in a stylesheet linked after the ones of the packages. Every
  element with a `bit-theme` attribute declares these tokens again, so a value set on `:root` alone does not reach the text
  inside a scoped theme:

  ```css
  :root,
  :root [bit-theme] {
      --bit-clr-err-fg: var(--bit-clr-err);
      --bit-clr-suc-fg: var(--bit-clr-suc);
      --bit-clr-wrn-fg: var(--bit-clr-wrn);
  }
  ```

  A `BitThemeProvider` whose theme sets one of these colors, or the primary text color, declares them again too: set the
  `Foreground` of the role in that theme. The outlined and text variants of the components with a `Color` read the same
  tokens, and change with them.

### The drawer of a `BitNavPanel` is a surface of the page ([#16205](https://github.com/bitfoundation/bitplatform/issues/16205))

No name changes. The open drawer now takes its place among the open modals, dialogs and panels: what is opened over it is
over its overlay too, and what is under it is not closed by going back.

- The panel and its overlay are rendered inside one more element, `.bit-npn-srf`, which has no box (`display: contents`)
  and leaves the layout as it was. A selector that names the parent of the panel (`.my-layout > .bit-npn`), or its place
  among its siblings (`:first-child`), no longer matches: use a descendant selector, or a `Class` of your own.
- A closed drawer is `inert`.
- Clicking the item that is selected already closes the drawer as well, and clears the search, as any other item with a
  url does. `OnItemClick` is still raised for it only with `Reselectable`. Set `NoAutoClose` to keep the drawer open.
- A swipe no longer closes, or drags, the drawer of a `Disabled` panel.
- Going back while a menu, a dropdown or another popup opened from inside a surface with `CloseOnBack` is open closes the
  popup first and keeps the surface, on `BitModal`, `BitDialog` and `BitPanel` too.

### A `BitNavPanel` measures its padding in and fits its container ([#16188](https://github.com/bitfoundation/bitplatform/issues/16188))

No name changes. The column used to be as tall as the window with its padding on top, on a page without a
`box-sizing: border-box` reset, and ran past a region shorter than the window. On a page with such a reset the first two
points change nothing.

- `Width`, `ToggledWidth`, `--bit-NavPanel-width` and `--bit-NavPanel-toggled-width` are the width of the whole panel, its
  padding and its border included, and a `height` in its `Style` is its whole height. Without a reset, add the padding
  (32px by default, nothing with `NoPad`) to a width or a height you set, or set `box-sizing: content-box` on its `Style`.
- The rail is 96px wide by default there, rather than 128px.
- The column is never taller than a container with a height of its own (`max-height: 100%`). To have it run past the
  container as before, set `max-height: none` on its `Style`.
- The rules of `.bit-macos` are gone: the column has the same height on every system.
- The drawer keeps clear of the safe areas of a `BitAppShell` (`--bit-AppShell-safe-area-*`) and of the insets of the
  screen at its two sides too. An offset of your own that made up for them is no longer needed.
- With `StickyEnds`, a `Header` or a `Footer` with a height of its own keeps it, and a `BitNav` in either no longer
  scrolls on its own. Give one that is too tall for the panel an `overflow` of its own.

### The `Actions` of a `BitCard` move under a title they do not fit beside ([#16160](https://github.com/bitfoundation/bitplatform/issues/16160))

No name changes. The header of a `BitCard` with `Actions` used to stay on one line, squeezing the title and running past a
narrow container. The actions now move to a line of their own where less than a third of the header (6rem at most, in the
default spacing) is left for the title, and buttons, links, icons, menus and tooltips that do not fit one line wrap onto
more, at the end of the header. Where the slot holds anything else (a dropdown, a stack) they stay on one line; set
`flex-wrap: wrap` on `Styles.Actions` to have them wrap there too. A header without a title does the same. That of a `HeaderTemplate` is laid out as before.

- To keep a header on one line, set `flex-wrap: nowrap` on it, through `Styles="@(new() { Header = "flex-wrap: nowrap;" })"`
  or a class in `Classes.Header`.
- A header given a fixed `height` does not grow for the second line, which is drawn over the top of the body, or past the
  edge of a card without one. Give it a `min-height` instead, or keep it on one line.
- The title block (`Classes.HeaderText` / `Styles.HeaderText`) of a card with `Actions` is only as wide as its text, so a
  title centered or aligned to the end, or a background on the block, no longer spans the room up to the actions, and
  actions put before the title with an `order` do not reach the start of the header. Set `max-width: none` on the block to
  have it fill the header again. On a card as wide as its content (without `FullWidth` or a width of its own) add
  `flex-basis: auto` for a short title, or the actions move under it.
- A `width`, a `flex-basis` or a `max-width` of your own on the title block meets the ones it has now. Set
  `max-width: none; flex-basis: auto` ahead of a `width`, and `max-width: none` ahead of a `flex-basis`. To cap a long
  title, put the `max-width` on `Styles.Title` rather than on the block.
- A title block told not to grow (`flex-grow: 0`), to keep the actions right after the title, breaks into a narrow column
  with the actions at the far end. Add `flex-basis: auto; margin-inline-end: 0` to it.
- The title block has a `margin-inline-end: auto`. In a header turned into a centered column, set it back to `0`, and set
  `flex-wrap: nowrap` on the header: one stretched by a grid or a flex parent would send the actions to a second column.
- A `margin-inline-start` of your own on the actions replaces the auto margin that keeps them at the end of a line of their
  own, so they start that line instead. Use a `padding-inline-start`. With a margin on the title block as well (a class
  setting the margins of both to 0) they follow the title on its line too: leave the inline margins of the two alone, or
  set `max-width: none` on the title block.
- The buttons of an `Actions` slot stretched wider than its content (`width: 100%`, `flex: 1`) sit at its end rather than at
  its start. Set `justify-content: flex-start` on `Styles.Actions` to have them back.
- An action whose width changes as it is used (a `BitButton` with a longer `LoadingLabel`, a toggle with two texts) can move
  to the second line while it is pressed, which on a card with an `Href` leaves the link under the pointer. Give it the
  width of its longest label, or keep the header on one line.
- A `FullWidth` button, link or tag (or one with `width: 100%`) beside any other action takes a line of its own however wide
  the card is, since it asks for the whole width of the slot. Drop its `FullWidth`, or set `flex-wrap: nowrap` on
  `Styles.Actions`.

### An open popup follows the element it was opened from ([#16160](https://github.com/bitfoundation/bitplatform/issues/16160))

No name changes. A menu, a dropdown, a picker or a `BitCallout` that is open used to follow its trigger only where that
changed size, and was left behind where the layout of the page moved it: a banner above it, a button beside it, a header
that wraps. It now moves along with its trigger, and stays where it was while the trigger is off the screen. A scroll
still dismisses it as before, and a responsive panel still keeps to its edge of the screen.

- A `Reposition()` called after such a move is no longer needed. It still is for a `BitCallout` whose own content changed size.
- A `BitCallout` opened with an `AnchorEl` is laid out again against that element, by `Reposition()` too, rather than against
  its own root.

### An in-page `Href` is rendered with the page it is on ([#16177](https://github.com/bitfoundation/bitplatform/issues/16177))

No name changes. The browser resolves a fragment alone against the `<base href="/">` of the app, so an in-page link such as
`#reviews` led to the home page: before the app had started, and as a copied address or in a new tab. The components that
render an anchor from an address of the app now write it as `./product/5/mug#reviews`: `BitLink`, `BitButton`,
`BitActionButton`, `BitButtonGroup`, `BitMenuButton`, `BitBreadcrumb`, `BitNav`, `BitNavBar`, `BitPagination` (`GetPageHref`),
`BitTag`, `BitBadge`, `BitCard`, `BitPersona` and `BitNavPanel` (`IconNavUrl`); a `BitCommandPalette` command follows its
`Href` the same way. The links of `BitAiMarkdownView` stay as the model wrote them. On the base address, and where there is
no page (no initialized `NavigationManager`), it stays `#reviews`.

- A click on an in-page link of any of them but `BitLink` used to leave the page for the home page in a running app too, and
  now goes to the element on the page. Blazor looks the element up by the fragment as it is encoded in the address, so an
  id with a space or a non-ASCII character is only found by `BitLink`: give the element a plain id for the others.
- An in-page item of `BitNav`, `BitNavBar` or `BitMenuButton` is matched against the page it is on, rather than against the
  home page alone, and a click on it makes it the current one. In `BitNav` and `BitNavBar` an item naming the section of the
  address wins over one of the page alone, whichever comes first; an item whose address is a bare `#` is never the current one.
- The page is the one Blazor knows of (`NavigationManager.Uri`): an interactive island in a static layout that is kept through
  an enhanced form's redirect, or a re-executed not-found page, may name another one than the address bar. Write the whole
  address of the page there.
- A link to a section of the home page that is shown on other pages too, such as `#features` in a header, now names the
  page it is on. Write it as `./#features`.
- The page needs a `<base>` element, since the address is written relative to the base address of the app. Without one, such
  as in the stock layout of an MVC or Razor Pages app, the link breaks on a page more than one segment deep: add
  `<base href="~/" />` to the layout.
- The address carries the query string of the request, so an output cache has to vary by the whole query string for a page
  with in-page links. Otherwise the query string of one visitor is served to the others.
- An `HtmlRenderer` given the services of a running circuit or form handler writes the page of the app into an email. On the
  server, give it a DI scope of its own.
- A selector or a test that reads the attribute (`a[href="#reviews"]`) matches its end instead: `a[href$="#reviews"]`.

### A tool choice of the AI packages forces only the tools of its own side ([#16179](https://github.com/bitfoundation/bitplatform/issues/16179))

No name changes. `ToChatOptions` and `StreamBitAiEventsAsync` of `Bit.BlazorUI.AI.ChatClient` and
`BitAiWireSerializer.ToRequest` keep a `BitAiRequestOptions.ToolChoice` read off the wire only where it lands on a tool the
browser declares:

- `Specific` is dropped for a tool the browser does not declare, or that the server's `ChatOptions.Tools` has under the
  same name. A server tool that is only a declaration of the browser's still counts as the browser's.
- `Required` is dropped when the browser declares no tools. When the server has tools too, it becomes a choice of the
  browser's only tool, and is dropped when the browser has several.

To have the model always call one of the server's tools, set `ChatOptions.ToolMode` on the server:
`new ChatOptions { Tools = [search], ToolMode = ChatToolMode.RequireSpecific("search") }`. When the chat client's pipeline
adds tools that are not in those options, set it to `ChatToolMode.Auto`, so the browser's choice is never applied. An app that runs its chat client
where its components run (`UseChatClient`) keeps every choice; a transport of your own that calls `ToChatOptions` sets
`ToolMode` instead.

`BitAiChatSession` now also sends a `Required` or `Specific` choice with the first request of a turn alone. It used to repeat
it with the result of each tool, so the model called the tool again until the turn stopped with `tool_loop_limit`.

### A request no AI provider can be sent is answered with 400 ([#16179](https://github.com/bitfoundation/bitplatform/issues/16179))

No name changes. `BitAiWireSerializer.ToRequest` throws a `JsonException` for a `temperature` or `topP` out of the range of a
`float` and for a schema that is not a JSON object, and `DeserializeRequest` throws one, rather than an `ArgumentException`,
for a tool with no name, an attachment with no id or a citation with no source. The endpoints answer each as a bad request.
A blank `modelId` is read as none.

### An attachment address of the browser reaches the AI provider only when it is public ([#16179](https://github.com/bitfoundation/bitplatform/issues/16179))

No name changes. `StreamBitAiEventsAsync` and `ToChatMessagesAsync` of `Bit.BlazorUI.AI.ChatClient` leave out an image or a
file whose address is not `http` or `https` (`gs://`, `s3://`), or whose host is internal: a private, loopback or link-local
IP address, a name with no dot, `.local`, `.internal`. The provider would fetch it with the server's reach rather than the
browser's. To allow an address of yours, pass a check of your own:

```csharp
chatClient.StreamBitAiEventsAsync(request, chatOptions,
    uri => BitAiChatClientExtensions.IsPublicAddress(uri) || uri is { Scheme: "gs", Host: "my-app-uploads" },
    cancellationToken);
```

An app that runs its chat client where its components run (`UseChatClient`) sends every address, as before.

### `DeriveTokens` of `BitAccentColorConfig` takes a context ([#16159](https://github.com/bitfoundation/bitplatform/issues/16159))

Only for an app on a 12.0.0 pre-release: no stable version has `DeriveTokens`. It received the seed and whether the theme
is dark, and now receives one `BitAccentColorDerivationContext`, which also names the design system of the page:

```csharp
options.DeriveTokens = (seed, isDark) => Derive(seed, isDark);               // before
options.DeriveTokens = context => Derive(context.Seed, context.IsDark);      // after
```

- Returning `null` keeps the palette `BitThemeFactory` derives, where it applied nothing. Return an empty dictionary to
  apply nothing.
- The overloads of `BitAccentColorSsr.BuildStaticCss` and `BuildPrerenderCss` that took the delegate take the
  configuration: `BuildStaticCss(config.Accents, config.DeriveTokens)` is `BuildStaticCss(config)`, and
  `BuildPrerenderCss(accent, config.Accents, config.DeriveTokens)` is `BuildPrerenderCss(accent, config)`.

### The high-contrast tokens outrank the first paint of an accent ([#16159](https://github.com/bitfoundation/bitplatform/issues/16159))

No name changes. The tokens the core stylesheet sets on the document element under `forced-colors: active` and
`prefers-contrast: more` are declared at six `:root`s rather than three, so the first-paint CSS of an accent no longer
paints over them. A rule of your own that re-values one of them on the root element in those modes needs the same weight.

### A `Dynamic` `BitDropdown` keeps the typed text when it is left ([#15910](https://github.com/bitfoundation/bitplatform/issues/15910))

No name changes. A text typed into the ComboBox of a `BitDropdown` with `Combo` and `Dynamic` used to be dropped when the
input was left with Tab or with a click outside, and only Enter or the add row kept it. Leaving the input now commits the
text as Enter does: it selects the item the text names, or creates one and raises `OnDynamicAdd`. A text that was only the
filter an item was picked with is still dropped, and so is one whose list is closed any other way (Escape, a scroll of the
page, the close button of the responsive panel) or by a click on the dropdown itself. A ComboBox without `Dynamic` still
drops it either way.

- An `OnDynamicAdd` that does something costly or final (saving the item right away) now also runs when the user tabs on.
- A browser test that types into such a dropdown and leaves it presses Escape first to add nothing.

The add row, the search, selection limit and minimum length messages, the count of the selected items and the remove buttons
of the chips now take their default from `BitStrings` (`AddItemFormat`, `SearchResultsFormat`, `OneSearchResult`,
`MinSearchLengthFormat`, `OneMoreCharacterToSearch`, `MaxSelectedItemsFormat`, `SelectedItemsFormat` and `RemoveFormat`), with
the same English as before. An app that already translates `RemoveFormat` sees it on the chips too.

### A theme is stored only once the visitor picks one ([#16142](https://github.com/bitfoundation/bitplatform/issues/16142))

No name changes, and most apps have nothing to do. On a page with `bit-theme-persist` or `bit-theme-persist-cookie` that
doesn't follow the OS, the first visit used to store the page's own theme (`bit-theme` or `bit-theme-default`) as if the
visitor had picked it. Nothing is stored now until they do, so a later change of the page's default reaches a visitor who
never picked a theme - unless an earlier version has already stored the default for them, which can't be told from a pick
and is kept as one. A preference that only the cookie holds is painted as before, and is no longer copied into
`localStorage`.

`BitThemeManager.GetCurrentPersistedThemeAsync()` and `BitBlazorUI.Theme.getPersisted()` return `null` for such a visitor,
as they already did on a page that follows the OS. To know the theme on the page, call `GetCurrentThemeAsync()` or
`BitBlazorUI.Theme.get()`.

**An app that renders the theme on the server and lets its visitors pick a design system** (`BitThemeSwitcher`,
`SetThemePairAsync`, `BitBlazorUI.Theme.setPair`) has to read the `bit-theme-pair` cookie too, if it reads only
`bit-theme-preference`. A visitor who picks a design system and no theme has the pair stored alone, so the preference cookie
is absent where it used to hold a theme of that design system, and the server would paint the page's default until the script
runs. Pass the cookie as `PersistedThemePair`, and as the `InitialThemePair` of a `BitThemeSwitcher` that is given
`InitialTheme`:

```csharp
var cookies = HttpContext.Request.Cookies;
var attributes = BitThemeSsr.BuildRootThemeAttributeMap(cookies[BitThemeCookie.PreferenceCookieName], new BitThemeSsrOptions
{
    DefaultTheme = BitThemePresets.Fluent2Light, // what was passed as defaultTheme
    PersistedThemePair = cookies[BitThemeCookie.PairCookieName],
});
```

### `BitAccentColorSwitcher` skips an accent that is not a hex color ([#16167](https://github.com/bitfoundation/bitplatform/issues/16167))

No name changes. An item of the `Accents` whose `Color` is not a `#RGB` or `#RRGGBB` hex (`rebeccapurple`, `rgb(...)`) used to be
drawn as a swatch that raised `OnChange` and applied nothing. It is now left out, as its documentation already said, and a
warning is logged. Write the color as hex to offer it. A `null` item, which used to throw, is left out too.

### An `aria-label` attribute wins over the `AriaLabel` of a `BitParams` ([#16167](https://github.com/bitfoundation/bitplatform/issues/16167))

No name changes. A component written with a plain `aria-label` attribute under a `BitParams` that sets its `AriaLabel` used to
take the cascaded name. It now keeps its own, since what a `BitParams` carries is a default. This covers the components whose
`AriaLabel` names their root; one that names a part inside it, such as the input of a field, still takes the cascaded name.
The `AriaLabel` parameter set on the component itself still wins over the attribute.

`BitAvatarGroup`, `BitFileManager`, `BitKanban` and `BitVirtualKeyboard` used to drop an `aria-label` attribute even without a
`BitParams`, and now keep it.

### The `=` and `≠` filters of a `BitDataGrid` over an `IQueryable` ignore case ([#16137](https://github.com/bitfoundation/bitplatform/issues/16137))

No name changes. A column filter with `Equals` or `NotEquals` on text compared it exactly when `Items` is an `IQueryable`, while
the same filter over a list, and every other text operator over either, ignored case. The two now agree: both sides are lowered
with `ToLower()`, as `Contains` already lowered them, so a provider such as EF Core translates the filter to
`LOWER(column) = @value`.

- A database whose collation ignores case gives the same rows as before. One that tells case apart now finds more of them with
  `Equals`, and fewer with `NotEquals`: "not apple" leaves out "Apple" too.
- A plain index on the column cannot serve `LOWER(column)`. Where such a filter runs over a large table, index the expression,
  or filter the query yourself before handing it to the grid.

### An `Immediate` `BitNumberField` commits a number still waiting as the focus leaves it ([#16137](https://github.com/bitfoundation/bitplatform/issues/16137))

No name changes. With `Immediate` and a `DebounceTime` or a `ThrottleTime`, a number typed right before the field was left
reached the bound value only once that time had passed, and the field showed the old value until then. A form saved by the
press that took the focus away was saved without it. The field now commits it as the focus leaves, as `BitTextField` does:
`ValueChanged` and `OnChange` are raised earlier, once, and before `OnFocusOut`, which waits for their handlers.

### The items of `BitMenuButton` are in the regular weight ([#15819](https://github.com/bitfoundation/bitplatform/issues/15819))

No name changes. The items of a menu, those of `BitContextMenu` included, used to take the weight a theme gives the label of
a control (`--bit-tpg-font-weight`), which is heavier than body text in every packaged theme. They now take the regular one
(`--bit-tpg-fw-regular`), like the items of `BitDropdown`. The button and the group headers keep their weight.

- A `font-weight: 400` written on the items to undo the semibold can be removed.
- To have the previous weight back, add `.bit-mnb-cal { font-weight: var(--bit-tpg-font-weight); }` to a stylesheet linked
  after the library's. Setting `--bit-MenuButton-item-font-weight` on `:root` to a weight of your own works too, but not to
  `var(--bit-tpg-font-weight)`: it is resolved on `:root`, so a weight set lower down, by a `BitThemeProvider` or
  `ApplyBitThemeAsync`, does not reach the items.

### A few looks of `BitMenuButton` follow its parameters and the theme ([#15819](https://github.com/bitfoundation/bitplatform/issues/15819))

No name changes, and most apps have nothing to do.

- **An explicit `Background`** other than `Transparent` brings the hovered, pressed and checked shades of the items along with
  the fill, so they show on a secondary or tertiary menu. It wins over `--bit-MenuButton-item-hover-background`,
  `-item-active-background` and `-item-checked-background`: to keep your own shades, leave `Background` unset and set
  `--bit-MenuButton-callout-background` beside them.
- **The label of the button** takes the letter spacing and the casing the theme gives control labels
  (`--bit-tpg-ctrl-letter-spacing`, `--bit-tpg-ctrl-text-transform`), like the other buttons. A menu item takes the casing and
  the font style of the content around the menu button whether it is a link or a command.
- **A disabled toggled header** keeps its toggled colors, dimmed. **A disabled item** greys out its secondary text, description
  and check mark with its label.

### The content of `BitDropMenu` is in the regular weight ([#15819](https://github.com/bitfoundation/bitplatform/issues/15819))

No name changes. What an app puts inside a `BitDropMenu` used to take the weight of a control's label
(`--bit-tpg-font-weight`). It now takes the regular one (`--bit-tpg-fw-regular`), like the rest of the page, and so does the
text of a read item in `BitNotificationCenter`.

- A `font-weight: 400` written on the content to undo the semibold can be removed.
- To have the previous weight back, add `.bit-drm-cal { font-weight: var(--bit-tpg-font-weight); }` to a stylesheet linked after
  the library's.

### Control labels are medium under the Material preset ([#15819](https://github.com/bitfoundation/bitplatform/issues/15819))

No name changes. The Material preset now sets `--bit-tpg-font-weight` to 500, the weight Material 3 gives them, where it used to
inherit the 600 of the core stylesheet: buttons, tags, pagination pages and dialog actions are drawn lighter there.

- To have the previous weight back, set `--bit-tpg-font-weight: 600` on `:root[bit-theme="material-light"]` and
  `:root[bit-theme="material-dark"]` in a stylesheet linked after the preset's.

### `--bit-Persona-coin-background` no longer colors the initials of an unfilled coin ([#15841](https://github.com/bitfoundation/bitplatform/issues/15841))

No name changes. The initials and the icon of a `BitPersona` coin with `CoinVariant="BitVariant.Outline"` or
`BitVariant.Text` used to be drawn in `--bit-Persona-coin-background`, so a theme with a light coin made them unreadable on
the page. They now read the new `--bit-Persona-coin-foreground`, which defaults to `--bit-clr-inf-fg`, and the coin
background is only the fill, the edge of an Outline coin, the ring of an active one and the overlay of a clickable one. An
app that sets `--bit-Persona-coin-background` and wants the initials of its outlined and text coins to follow it sets both
variables. The initials of a persona with a `CoinColor` or `AutoCoinColor` do not read either variable.

The overflow coin of a `BitAvatarGroup` is a persona too: where a `BitPersonaParams` cascades an Outline or a Text
`CoinVariant` to it, its count reads the new `--bit-AvatarGroup-overflow-foreground` (default `--bit-clr-fg-pri`) instead of
`--bit-AvatarGroup-overflow-background`.

### `BitPivot` reports and resets a few things it used to miss ([#15920](https://github.com/bitfoundation/bitplatform/issues/15920))

No name changes, and most apps have nothing to do. What an app may notice:

- **A panel belongs to its tab.** Without `KeepMounted` or `MountAll`, tabs written by a loop used to share the components of
  their content, so a tab could open with the text typed into the previous one. The content of a tab is now always created
  anew when the tab opens; set `KeepMounted` to keep it. The element of the panel is another one for each tab too.
- **`OnChange`** is also raised when the open tab is removed and another one takes over, and when a tab that has just been
  added is selected. The tab the pivot starts on still raises nothing.
- **`IsSelected` of a `BitPivotItem`** selects the tab when the page turns it on after the first render. Left on one way, it no
  longer keeps the tab looking selected once another one has been picked.
- **A bound `SelectedKey` that starts on a disabled or hidden tab** is sent back as the key of the tab that opens instead.
- **With `KeepMounted` or `MountAll`**, the panels stay in the order their tabs were created in when the tabs are reordered.

### The pager of `BitDataGrid` keeps to one row in a narrow grid ([#16036](https://github.com/bitfoundation/bitplatform/issues/16036))

No name changes, and most apps have nothing to do. The pager used to wrap onto a second row where its parts did not fit. It
now leaves parts out instead, by the width the range and the page size leave to its buttons: first the page number, which
screen readers still read, and then the First page and Last page buttons, which are gone for everyone (`display: none`) and
no longer a tab stop. On a phone that is usually the case. The range, the page size, Previous page and Next page stay at any
width, and one of the two buttons that has the focus stays until the focus leaves it.

- A browser test that presses First page or Last page at a phone's width uses Previous page and Next page instead, or a wider
  viewport. To offer those jumps there, call `GoToPageAsync` from a button of your own.
- `.bit-dtg-pager` is a grid container rather than a wrapping flex one, so a `flex-wrap` or `justify-content` written on it
  through `Styles.Pager` or `Classes.Pager` no longer does what it did.

A pager button that disables itself by reaching the first or the last page now hands the focus to Next page or Previous page,
where it used to drop to the document.

### The `Color` of `BitDialog` paints the Ok button alone ([#15958](https://github.com/bitfoundation/bitplatform/issues/15958))

No name changes. A `Color` on `BitDialog` (or on `BitDialogParams`) used to paint the Cancel button as well, so a dialog
confirming a delete with `BitColor.Error` had a red Cancel beside its red Ok. It now paints the Ok button, its spinner and
its focus ring. The Cancel button keeps its own look under any `Color`: the `--bit-Dialog-cancel-button-*` variables, which
an explicit `Color` used to win over, then the primary outline it has in a dialog without a `Color`, and the focus ring of
every other control. A dialog without a `Color` looks the same as before.

- If you set `--bit-Dialog-ok-button-*` variables on a dialog only to keep the color off its Cancel button, set `Color`
  instead and remove them.
- To keep the Cancel button in the color, set its variables on the dialog, on an ancestor or on `:root`:

```razor
<BitDialog Color="BitColor.Error"
           Style="--bit-Dialog-cancel-button-color: var(--bit-clr-err-fg);
                  --bit-Dialog-cancel-button-hover-color: var(--bit-clr-err-text);
                  --bit-Dialog-cancel-button-hover-background: var(--bit-clr-err-hover);
                  --bit-Dialog-cancel-button-active-background: var(--bit-clr-err-active);" />
```

### The labels of the fields are as tall as `BitTextField`'s ([#15959](https://github.com/bitfoundation/bitplatform/issues/15959))

No name changes, and most apps have nothing to do. The label above a `BitDatePicker`, `BitDateRangePicker`, `BitTimePicker`,
`BitCircularTimePicker`, `BitDropdown`, `BitOtpInput`, `BitPhoneInput`, `BitCountryPicker` or `BitTimeZonePicker` is 30px high
on one line in the default theme, as `BitTextField`'s already was, so the boxes of a row of fields start at one height. It used
to be as tall as its font made it, and 32px (`Medium`) or 34px (`Large`) on a `BitDropdown`. A page laid out around the old
heights moves by a few pixels; `Styles.Label` or `Classes.Label` sets another `line-height` or `padding`.

A label in a font larger than 16px gets lines of 1.25 times its size, on `BitTextField`, `BitNumberField`, `BitSearchBox` and
`BitTagsInput` too, whose lines were 20px high whatever the font. The `LabelTemplate` of a `BitOtpInput`, `BitPhoneInput`,
`BitCountryPicker` or `BitTimeZonePicker` now inherits the line height of the label, as `BitTextField`'s does: text the template
itself draws larger than the label needs a `line-height` of its own where it wraps.

The label of a `BitOtpInput` no longer takes the size of the code: it is as large as the labels of the other fields under a
`--bit-OtpInput-font-size`, or a `font-size` written on `Style` or `Class`, that enlarges the code. To have it follow the
code again, set `--bit-OtpInput-label-font-size` to the same value. As on the other fields, an explicit `Size` now wins over
that variable.

### `BitButtonGroup` counts its border towards its height ([#15964](https://github.com/bitfoundation/bitplatform/issues/15964))

No name changes, and most apps have nothing to do. A row of buttons is as tall as a `BitButton` of its size, and a vertical
`IconOnly` group as wide as an icon button: the group's border used to be added around that size, which made it 2px larger
with the default 1px border. `--bit-ButtonGroup-min-height` is now the height of the row with that border. A detached and a
wrapping group keep their size, and so do the buttons of a vertical one along the column.

To get the size of before back, add twice the border width, a border thinner than 1px counting as 1px:

- A row without a `Size`: add it to `--bit-ButtonGroup-min-height`. 50px becomes 52px with the default 1px border, and 56px
  with a 3px one. Set it on those rows alone: a detached, wrapping or vertical group would get taller buttons from it.
- A row with a `Size`, `Medium` included: the variable has no effect, since `Size` wins over it. Set the `min-height` of the
  group itself, as in `Style="min-height: 28px"` for a `Small` one, 26px tall in the default theme.
- A vertical `IconOnly` group, with or without a `Size`: set the `min-width` of the group itself the same way.

A thicker border is best set through `--bit-ButtonGroup-border-width`: the buttons make room for that one, while a
`border-width` written on `Style` or `Class` can still make the group taller, as before.

The focus ring of the first and the last button follows the corners of the group, a `border-radius` of `Style` or `Class`
included, wherever the button reaches them. The buttons of a wrapping group, and one wrapped in an element of its own, stay
square.

### `BitSwipeTrap` raises `OnMove` once a frame at most ([#1552](https://github.com/bitfoundation/bitplatform/issues/1552))

No name changes, and a handler that draws the latest position has nothing to change. Without a `Throttle`, every move of the
pointer used to raise `OnMove`, a round trip each on Blazor Server. It is now raised once an animation frame at most, with the
latest position, and not again before the call before it has returned. A move still waiting when the swipe ends is dropped, as
it is with a `Throttle`: a swipe over within a frame or two may raise no `OnMove` at all.

Code that takes the final position of a swipe from its last `OnMove` reads it from `OnEnd` instead, which always carries it,
and code that counts the moves or adds them up works from `DiffX` and `DiffY`, which are measured from where the swipe began.

### `BitLoading` is `_BitLoading` ([#15739](https://github.com/bitfoundation/bitplatform/issues/15739))

`BitLoading` is the shell every loader (`BitRingLoading`, `BitCircleLoading`, `BitSpinnerLoading`, ...) renders its
drawing into. It takes the loader itself as a parameter and has nothing to draw without it, so it cannot be used on its
own, and it was public only because a Razor component cannot be anything else: written on its own it failed with a
`NullReferenceException`. It now carries the leading underscore of the library's other parts (`_BitDataGridRow`,
`_BitDropdownItem`), is hidden from IntelliSense, and renders nothing when it is not given a loader.

An app that only uses the loaders has nothing to change, and what they render is unchanged. `BitLoadingBase`,
`BitLoadingParams` and `BitLoadingClassStyles`, the family's base, params and class-styles, keep their names. A loader
of your own - a `BitLoadingBase` subclass that renders its drawing into `<BitLoading This="this">`, as the built-in
loaders did - writes `<_BitLoading This="this">` instead, with the same content. A `<BitLoading>` written on its own,
without a loader, never worked; remove it, or use one of the loaders instead.

### `BitSearchBox` writes its description and error message smaller ([#15962](https://github.com/bitfoundation/bitplatform/issues/15962))

The description and the error message under a `BitSearchBox` are drawn at the smallest step of the type ramp
(`--bit-tpg-fs-2xs`), like those of `BitTextField`, instead of at the text size of the field, and neither `Size` nor
`--bit-SearchBox-font-size` changes them any more. Set `--bit-SearchBox-footer-font-size` to choose another size:
`--bit-SearchBox-footer-font-size: var(--bit-tpg-fs-sm)` is the size a medium search box drew them at.

### Components report misuse through the logger instead of throwing ([#15739](https://github.com/bitfoundation/bitplatform/issues/15739))

No component of the packages throws an exception of its own any more: a missing parameter renders nothing (or the
empty state), a value it cannot use falls back, and a public method given input it cannot use does nothing and returns
what says so. The misuse is reported as a warning through `ILogger` (a generic component is named as written in markup,
`BitKanban`, not ``BitKanban`1``). Code that caught one of these exceptions should check the result or the log instead.

Methods whose result changed:

- `BitDashboard.ApplyLayoutAsync` and `ImportLayoutAsync` return `Task<bool>`: `true` when the layout was restored,
  `false` when the widgets were left as they are (no layout, a newer version, JSON it cannot read, a missing or
  read-only `Widgets`). They used to throw `JsonException` / `NotSupportedException`. `ApplyLayoutAsync` takes a
  `BitDashboardLayout?`.
- `BitResourceTimeline.UpsertAllocationsAsync` and `RemoveAllocationsAsync` return `Task<bool>`: `false` when the
  engine fails to apply the batch (the timeline is then reloaded from the `Config` or the current window, which drops
  an upserted allocation the `Config` lacks), when the timeline is not ready, or when the list is null.
  `RemoveAllocationsAsync` skips null ids.
- `BitFileInput.OpenReadStreamAsync` returns `Task<Stream?>`: `null`, with a warning, when the file cannot be read -
  the input is disposed, the file is gone, or the interop call times out. `ReadContentAsync` leaves `Content` null in
  the same cases. Only a cancellation of the token you pass still throws.
- `BitMap.GetView` returns `ValueTask<BitMapViewState?>`: `null` before the map is ready and when the provider fails
  to read the view (reported through `OnInteropError`); `IsLayerVisible` and `IsTileOverlayVisible` return
  `false` for a null id.
- `BitPdfViewer.GetBytesAsync`, `ExtractTextAsync`, `ExtractPageTextAsync`, `RenderPageHtmlAsync`,
  `LoadDocumentDetailsAsync` and `GoToNamedDestination` no longer throw when the source cannot be read: they return
  `null`, `""` or nothing and raise `OnError`, and the document stays open (an `OnError` handler that closes the
  document should check whether `Document` is still set). A damaged page reads as empty text, as `ExtractText` and the
  find box already read it, instead of failing the whole call.
- `BitDataGrid` methods taking a column id (`SortByAsync`, `ApplyFilterAsync`, `ClearFilterAsync`, `GroupByAsync`,
  ...) do nothing for a null id.

Behaviour that changed:

- **Inputs:** a null passed for `Value`, `DefaultValue`, `ValueChanged`, `OnChange`, `NoValidate`, `ReadOnly` or
  `Required` (through a `DynamicComponent`, say) reads as the default. A `ValueExpression` whose owner is or becomes
  null keeps the field it had and logs a warning. An input removed from the form, or switched to `NoValidate`, takes
  its parse error out of the `EditContext`, as the framework's `InputBase` does, so the form can submit. An input whose
  bound model is replaced by a copy holding the same value keeps the text the user typed and its parse error.
- **BitFileUpload:** a file canceled, paused or removed while its request was being sent keeps that status when the
  browser then fails the request, and `OnAllUploadsComplete` waits until every file of an `Upload()` call has started.
- **BitDataGrid:** null entries of `Items` are no rows - not rendered and not counted in `TotalCount`, paging,
  `aria-rowcount` or the selection. Columns whose ids change or clash, as in a `@foreach` without `@key`, are settled
  once the render is over: they keep their place, their sort, filter and group state follows the field, and a column
  whose id another one holds stays out until its id is unique. An `OnRead` page reported with a `TotalCount` smaller
  than its items counts `Skip + Items.Count` and stays on that page.
- **BitMap:** an out-of-range bound `Zoom` or `MarkerListZoom` is ignored (the current zoom is kept and a bound
  `Center` still applies) and reported once through the log and `OnInteropError`. A provider change on a working map
  whose scripts fail to load, or that needs WebGL the browser lacks, keeps the working map shown and is reported
  through `OnInteropError` instead of switching `LoadState` to `Failed` / `Unsupported`.
- **BitCommandPalette:** a partial registration of its services, or one the container cannot activate, no longer makes
  the palette create services of its own beside the app's. The palette shows no registered commands, keeps no history
  and logs an error with the container's exception: call `AddBitBlazorUIExtrasServices()` and replace parts after it.
- **BitKanban** `ApplyStateAsync` and **BitInfiniteScrolling** `AppendItemsAsync`, `PrependItemsAsync` and
  `SetItemsAsync` run on the renderer's dispatcher, so they can be called from any thread.
- **BitAiAgentRunView:** a `ClockInterval` of zero, a negative one or `Timeout.InfiniteTimeSpan` turns the clock off;
  one under a millisecond ticks every millisecond.
- **BitFullCalendar:** of two resources with the same id only the first is shown.
- Parameters such as `Part`, `Message`, `Artifact` and `Run` of the AI components, and the parameters of the internal
  parts (`_BitEditorMenu`, `_BitFc*`, `_BitDataGrid*`), are nullable now: a nullable annotation only, but code reading
  them gets nullable warnings.

### Today takes the colors of the selection in `BitDatePicker` and `BitCalendar` while it is the selected day ([#15961](https://github.com/bitfoundation/bitplatform/issues/15961))

A day that was both today and the selected one kept today's fill, so picking today changed next to nothing. It now takes
the selected colors (`--bit-DatePicker-selected-*` / `--bit-Calendar-selected-*`) and keeps today's corner radius and
weight. A stylesheet that painted that day through `--bit-DatePicker-today-background` / `-today-color` (or the calendar's)
sets the selected variables, or paints `.bit-dtp-dbs.bit-dtp-dtd` / `.bit-cal-dbs.bit-cal-dtd`.

### A standalone `BitDatePicker` and `BitDateRangePicker` fold their month and time pickers in a narrow container ([#15961](https://github.com/bitfoundation/bitplatform/issues/15961))

A `Standalone` picker whose container is too narrow for its panes side by side shows its month and time pickers as
overlays, as a callout does on a narrow viewport, and puts them back beside the days once there is room. It used to run
out of its container instead. `ShowMonthPickerAsOverlay` and `ShowTimePickerAsOverlay` still fold them at every width.
The months of a `MonthCount` strip wrap onto the next line there, and each keeps its own padding so they line up, which
makes the gap between two of them wider by that padding at every width.

### `BitDropdown` and `BitTimeZonePicker` show each text in its own direction ([#15988](https://github.com/bitfoundation/bitplatform/issues/15988))

A text longer than its room in a page of the other direction lost its beginning. The text of a `BitDropdown` (the
selection, the placeholder, the rows of the list) and the names of a `BitTimeZonePicker` now read in the direction all
their letters agree on, and are cut at their own end; a text with letters of both directions, or of none (a price, a
time), reads in the direction of the component, as before. Nothing changes in the API. The markup and the layout do:

- The text sits in two elements of its own (`bit-drp-txo` > `bit-drp-txi`, `bit-tzp-txo` > `bit-tzp-txi`) inside the part
  it was written straight into: `TextContainer` and `ItemText` of the dropdown, `ItemName` and `ItemCountry` of the time
  zone picker. The parts keep their classes, their styles and the direction of the component. A test that reads the
  inner HTML of one of them should read its text instead.
- A row of a `MultiSelect` dropdown keeps its text on one line and ends it with an ellipsis, as a row of a single select
  one does, instead of wrapping over the row below. For rows that wrap, set `white-space: normal` and a height of your own
  through `Styles.ItemButton` and `Styles.ItemWrapper`.
- The text container of a `Combo` dropdown without `Chips` is a flex row: the selected text gives way with an ellipsis,
  and the input takes the rest of the field, never less than half of it.

### `BitDataGrid` shows each value in its own direction ([#15972](https://github.com/bitfoundation/bitplatform/issues/15972))

A value longer than its column in a grid of the other direction lost its beginning, and a sign at its end moved to its
start ("+EQS 450"). The value a cell writes itself now reads in the direction all its letters agree on, and is cut at its
own end; a value with letters of both directions, or of none (a price, a date), reads in the direction of the grid, as
before. The value still lines up with its column, and nothing changes in the API: the `bit-dtg-cell-text` element also
carries `bit-dtg-ltx` or `bit-dtg-rtx`. A cell drawn by a `Template` is the template's, and is left as it is.

A `direction` set on a cell (`CellClass`, `CellClassSelector`, `CellStyleSelector`, `Styles.Cell`) no longer reaches a
value whose letters agree on a direction. Set `--bit-DataGrid-value-direction` to `ltr` or `rtl` there instead, or on the
grid for all of its values: a column of codes such as "12 ب 345" keeps its order with
`CellStyleSelector="@(_ => "--bit-DataGrid-value-direction:ltr")"`.

### The prefix and the suffix of the inputs read in their own direction ([#15963](https://github.com/bitfoundation/bitplatform/issues/15963))

The `Prefix` and the `Suffix` of `BitTextField`, `BitDropdown`, `BitNumberField`, `BitSearchBox`, `BitTagsInput` and
`BitTimePicker` took the direction of the field, so the punctuation at their ends moved to the other side: "https://" read
"//:https" in a right-to-left page. Each now reads in the direction its letters agree on, and left to right when it has
neither letters nor directional marks ("+98"). One with letters of both directions ("GB باقی") still reads in the
direction of the field. They stay at the same ends of the field, and nothing changes in the API. A `PrefixTemplate` or a
`SuffixTemplate` is left as it is.

- The text of an affix sits in a `span` of its own inside the part: `bit-tfl-afx`, `bit-drp-afx`, `bit-nfl-afx`,
  `bit-srb-afx`, `bit-tgi-afx` and `bit-tpc-afx`, in the order above. A test that reads the inner HTML of the part should
  read its text instead, and one that finds the affix with `.bit-nfl-pre span` should use `.bit-nfl-pre > span`.
- For an affix that has to follow the field, set `direction: inherit` on that `span`.

### `BitDropdown` re-reads an item or a value edited in place only when asked to ([#15525](https://github.com/bitfoundation/bitplatform/issues/15525))

Every time its page rendered, a `BitDropdown` of the `Items` API used to redo its search, its item positions and its
selection lookup, and render every item again: 200 item renders and 200 value comparisons for a closed dropdown of 200
items on a page that changed nothing about it. It did so to notice an item, or a value of `Values`, that the page had
changed in place. Now a render of the page reaches the items only when something they draw from changed:

- another `Items` collection, or a different number of items in the same one (an item added or removed in place);
- another `Values` collection, or a different number of values in it - or, for a `Values` that is not a collection (a
  lazily enumerated sequence), every render, as before;
- a search or selector parameter (`SearchFunction`, `SearchMode`, `SearchIgnoreDiacritics`, `MinSearchLength`,
  `NameSelectors`, `HideSelectedItems`, `ValueComparer`, `Combo`, `Dynamic`, `ItemsProvider`), the selection, the
  search text, or anything an item is drawn with (`Classes`, `Styles` - changed in place too -, `ItemTemplate`,
  `HeaderTemplate`, `MultiSelect`, `MaxSelectedItems`, `HighlightSearch`).

What it no longer notices on its own is an item changed in place in a collection that kept its count (its `Text` edited,
its `IsDisabled` turned on), and a value swapped for another in a `Values` collection that kept its count. After such
an edit, call `RefreshItemsAsync()` on the dropdown (through `@ref`), which now re-reads `Items` and `Values` and draws
the items again; with an `ItemsProvider` it asks the provider again, as it always did. Replacing the collection
(`_items = [.. _items]`) works as well. A `SearchFunction` that reads state of the page is run again when the search
text changes or after `RefreshItemsAsync()`. The `Options` API (`BitDropdownOption`) is unchanged: an option re-reads its
own parameters on every render.

### `BitRichTextEditor` raises `OnSelectionChange` only when what the snapshot says changes ([#15525](https://github.com/bitfoundation/bitplatform/issues/15525))

`OnSelectionChange` used to be raised for every `selectionchange` of the browser - every character typed, every arrow
key, many times a drag - with the same snapshot again and again while the caret moved through text formatted alike,
and the editor rendered itself and its toolbar for each. Now the editor's script reports the selection at most once a
frame while it keeps changing, and only when the snapshot (`BitRichTextEditorSelectionState`) differs from the one it reported last: the
formatting under the selection, the link, list, table or image it is in, and, while the selection toolbar is on, the
rectangle of the selection. The handler is raised for those, and the editor renders for them; a caret that moves
without changing any of them raises nothing.

A handler that counted the calls, or took one as "the caret moved", hears fewer now: read what it needs from the
snapshot, which is what changed when it is raised.

### `BitDataGrid` works its view out again only when its `Items` or what the view is made with changes ([#15525](https://github.com/bitfoundation/bitplatform/issues/15525))

A grid of `Items` (in memory, not `OnRead`) used to run its whole pipeline - search, filter, sort, aggregates, groups,
the row map - on every render of the page around it, and to render every row and cell again with it, so that an item
edited in place showed without being asked for. Now it works the view out again when another collection or another
count is handed in, a parameter the view is made with changes (`Pageable`, `PageSize`, `KeyField`, the tree's
selectors, `Sortable`, `Filterable`, `Groupable`, ...) or the culture does; and a row or a cell renders only when what it
draws changed - its item, its selection, its edit, the focus on it, the grid's settings, columns or data - or, while a
column has a template or a selector (`Template`, `CellClassSelector`, `ColSpan`, ...) or the grid a `RowClass`, `RowStyle`
or `DetailTemplate`, on every render of the page, since those can read anything of it.

An item whose values are changed in place, the count kept, shows once `RefreshAsync()` is called - as it did for a
server grid (`OnRead`) already. An item added to the same list, or removed from it, still shows on the next render, the
count having changed - an add and a remove together keep it, and need the call too - and so does anything the grid's own
editing writes (`OnRowSave` refreshes the view).

### `BitChart` builds its scene again only when what it is drawn from changes ([#15525](https://github.com/bitfoundation/bitplatform/issues/15525))

A chart used to lay out and draw its whole scene again on every render of the page around it - the render its own
`OnElementHover` and `OnZoomChange` cause included, on a long line thousands of elements each time. Now it builds the
scene when the page hands in another `Config`, `Data`, `Options`, `Type` or `Strings` (the `Config`'s own `Data`,
`Options` and `Type` included), another list of labels, datasets or values, or a list whose count changed, or a
dataset's `Hidden` changes; and, as before, when the chart is resized, zoomed or panned, or a dataset or a slice is
shown or hidden.

A value, a color or an option changed in place, with every list and count kept, shows once `Refresh()` is called, as its
documentation has always asked. `BitChartSvgPrimitive` draws a node again only when it is handed another one.

### `BitAiConversationList` re-reads a conversation replaced in place only when asked to ([#15525](https://github.com/bitfoundation/bitplatform/issues/15525))

A conversation list used to sort, group and draw every conversation again on every render of the page around it - on a
chat page, for every frame a reply streams in. Now it does so when the page hands in another `Conversations`
collection, or a different number of conversations in the same one, when the day or the time zone changes, or when
anything else it draws from does (`SelectedId`, `PageSize`, `Classes`, `Styles`, the options in force, ...).

What it no longer notices on its own is a conversation replaced in a collection that kept its count (its `Title` or its
`UpdatedAt` updated). After such an edit, call the new `RefreshAsync()` on the list (through `@ref`), which sorts, groups
and draws the conversations again. Handing in a new collection (`_conversations = [.. _conversations]`) works as well.

### `BitMarkdownViewer` draws its document again only when what it draws from changes ([#15525](https://github.com/bitfoundation/bitplatform/issues/15525))

A viewer used to walk its whole document into the page on every render of the page around it - the `BitMarkdownEditor`'s
preview on every move of its caret - whether or not anything had changed. Now it renders when the source or an option
it is parsed with changes, the task handler comes or goes, the page's address moves under a document with in-page
links, `OnParsed` has run, or anything of its root changes (`Class`, `Style`, `Dir`, `AriaLabel`, `TabIndex`, `Inline`,
`Id`, a splatted attribute); and, while it has a `CodeBlockTemplate`, `ImageTemplate` or `LinkTemplate`, on every render
of the page, since a template can read anything of it.

A tree changed in place outside `OnParsed` - the nodes of `Document`, say - shows with the next of those changes rather
than with the page's next render.

### `BitImage`, `BitLink`, `BitButton`, `BitActionButton` and `BitPersona` bind an event only where something answers it ([#15525](https://github.com/bitfoundation/bitplatform/issues/15525))

A plain link, an image or a button of no handler of its own carried a click handler that did nothing, and every avatar
a load handler, each a round trip and a render on a Server app. Now an element is handed the event only where something
answers it:

- `BitImage`: its click, keydown and keyup while it has an `OnClick` and is not disabled.
- `BitLink`: its click with an `OnClick`, an in-page `Href` (`#...`), `PreventDefault` or `StopPropagation` - Blazor
  applies the last two only while a click handler is bound - and always in a subclass, which may override `HandleClick`.
- `BitButton`: its click with an `OnClick`, `AutoLoading`, `StopPropagation`, or a default it suppresses (a disabled
  button kept focusable, a loading one). `BitActionButton` the same, and always in a subclass overriding `HandleOnClick`.
- `BitPersona`: its picture's load with `ShowInitialsUntilImageLoads` or an `OnImageLoad`.

Nothing changes in a browser. A bUnit test clicking one of these elements where nothing answers it now gets a
`MissingEventHandlerException`; assert that it carries no `blazor:onclick` instead. A persona that turns
`ShowInitialsUntilImageLoads` on after its picture has loaded keeps its initials, behind the picture.

### More components bind an event only where something answers it ([#15525](https://github.com/bitfoundation/bitplatform/issues/15525))

The same for the components below. Nothing changes in a browser; a bUnit test raising one of these events where nothing
answers it gets a `MissingEventHandlerException`.

- `BitTextField`, `BitNumberField`, `BitSearchBox`: `onclick`, `onkeyup`, `onfocus` and `onblur` with their own callback
  only (`BitSearchBox` keeps its blur). The focus is followed through `onfocusin` and `onfocusout`, which a browser always
  raises along with the other two: a test focusing a field calls `FocusIn()` rather than `Focus()`. `BitTextField` hears
  `onkeydown` with an `OnKeyDown`, `OnEnter` or `OnEscape`, or a `ClearOnEscape` that can clear.
- `BitCheckbox`, `BitToggle`: the four focus events, each with its callback. The fields of the pickers: `onfocus`.
- `BitDateRangePicker`'s days: the pointer while a range has a start and no end. The time inputs of `BitTimePicker` and
  the dial of `BitCircularTimePicker`: the wheel while they hold the focus. The spin buttons of the pickers,
  `BitCalendar` and `BitNumberField`: `onpointerleave` instead of `onpointerout`.
- `BitOtpInput`: the focus with a `Focused` class or style, a focus callback, or `Sequential`. `BitRating`: the hover
  while it can be changed and has a preview or an `OnHoverChange`. `BitTagsInput`: a drop with `AllowReorder`, a drag passing
  over while a tag is dragged. `BitPivotItem`: a drag passing over while the tabs can be reordered.
- `BitModal`: `onkeydown` with an `OnEscapeKeyDown` (the script dismisses it). `BitPanel`, `BitCallout`: `onkeydown` while
  open and answering Escape. `BitCallout`, `BitDropMenu`: the hover with `OpenOnHover`. `BitTooltip`: nothing while `Shown` is
  bound one way, and `onkeydown` with `ShowOnClick` or while it is shown.
- `BitPhoneInput`: the click, the focus, the blur and the keys of its number with their own callback.
- `BitCommandPalette`'s rows: `onmouseenter` unless `DisablePointerSelection`, `oncontextmenu` where the row has actions.
- `BitSwiper`: the hover and the focus with `AutoPlay` and the `PauseOn...` that reads them, the keys unless `NoKeyboard` or
  `Disabled`. `BitSnackBar`: the hover with `PauseOnHover`.

### A closed picker or menu leaves its popup's content out of the page ([#15525](https://github.com/bitfoundation/bitplatform/issues/15525))

A closed `BitDatePicker`, `BitDateRangePicker`, `BitTimePicker` and `BitCircularTimePicker` used to keep everything of
their callout in the page while it was hidden - every day and month cell, the time inputs, the numbers of the dial - and
a closed `BitMenuButton` of the `Items` API every item and submenu, all of it rendered again whenever the page around
them rendered. Now the callout (and the menu) is in the page with its id, but its content is added as it opens and taken
out after it closes: the pickers' grids, time inputs and actions, the toolbar, numbers and hand of the circular picker's
dial (the dial itself stays), and the menu's items. A standalone picker is never closed and keeps all of it, and so does a
menu of the `Options` API or of `ChildContent`, whose options register themselves from it. The header and footer
templates of the pickers stay as well.

What reads that content while the component is closed finds nothing: a script or a test that queries a day cell, a
time input or a menu item of a closed component, an `@ref` into it. Open the component first (`IsOpen`), or read it
from a standalone picker. The content is taken out at the first render a moment (a second) after the close, so a
closing transition still has it.

A closed `BitDropdown` of the `Items` API leaves its items out the same way, and so do the components built on one:
`BitThemeSwitcher` drawn as a dropdown, and the choices of the AI package's `BitAiModelSelector`, `BitAiArtifactView` and
`BitAiForm`. The search box, the header, the footer and the live region of the dropdown stay, and so does everything of a
dropdown of the `Options` API. As it opens, a list of more than 100 items shows with the first 100 (or up to the
selected one) and adds the rest right after, so a test that counts or picks an item further down waits for it.

A `BitPopConfirm` leaves its question and its two buttons out of the page until it is first opened, and a
`BitNotificationCenter` its panel; both keep them from then on. `BitCallout`, `BitDropMenu` and `BitTooltip`, whose content
is the app's own, still render it up front unless `LazyRender` says otherwise.

### `BitDataGrid` reads its columns with its own parameters only ([#15525](https://github.com/bitfoundation/bitplatform/issues/15525))

The `Columns` (or `ChildContent`) of a `BitDataGrid` used to run again with every render of the grid, a sort or a
selection included. It now runs when the page hands the grid its parameters, which every render of the page does. A
column whose title or format reads a field of the page follows it with the page's next render, as any component does; a
change followed by nothing but the grid's own `RefreshAsync()` no longer shows - call `StateHasChanged()` in the page.

### `BitKanban` searches once the typing pauses ([#15525](https://github.com/bitfoundation/bitplatform/issues/15525))

The search box of a `BitKanban` filters its cards, and raises `SearchTextChanged`, 150 milliseconds after the last key
rather than at every one. A test typing into it waits for the cards (`WaitForAssertion`).

### `_BitFcDroppableArea` is gone ([#15525](https://github.com/bitfoundation/bitplatform/issues/15525))

`_BitFcDroppableArea`, an internal part of `BitFullCalendar` that none of its views rendered any more, is removed, and the
calendar's stylesheet no longer styles the `drag-over` class only it wrote. Dragging an event is unchanged.

### `_BitNavChild.Key` is gone ([#15525](https://github.com/bitfoundation/bitplatform/issues/15525))

`_BitNavChild`, the internal part a `BitNav` renders an item with, no longer takes a `Key`: the nav keys its items itself.
Nothing outside the package sets it, and the `Key` of a `BitNavItem` or a `BitNavOption` is unchanged.

### `BitCallout` opens in one script call and closes in one ([#15525](https://github.com/bitfoundation/bitplatform/issues/15525))

A `BitCallout` opened by a click on its anchor used to make up to five calls into its script one after another -
hand the keyboard over, show and place the callout, hold the page, move the focus, mark the trigger as expanded - and its
close up to six; on Blazor Server each was a round trip the next one waited for. Each is now one call. Three things
happen at another moment than they did:

- The trigger a click left unfocused (WebKit's) is focused in the call that opens the callout, before `OnToggle` and
  `OnOpen` run rather than after them. A focus an `OnOpen` handler moves into the callout is no longer taken back to the
  trigger.
- Whether the focus is the callout's to hand back is read as the callout is hidden, after `OnToggle` and `OnDismiss`
  ran, rather than before them. A focus an `OnDismiss` handler moves out of the callout stays where it moved it.
- A close made inside a key press - a field of the callout that closes it on Enter, which WebAssembly runs within the
  press - hands the focus back once the press is over, so the keypress of the same Enter does not activate the trigger
  and open the callout again.

### `BitResourceTimeline` shortens long names and spaces its hour labels by their width ([#15989](https://github.com/bitfoundation/bitplatform/issues/15989))

A resource name wider than its column ends in an ellipsis instead of being cut in the middle of a letter, and the labels
of the time axis are moved in from its edges, shortened or left out rather than cut there.

- The HTML renderer keeps the whole name as the text of its element. With the SVG renderer the `<text>` of a shortened
  name holds the shortened one, and its `<title>` the whole of it: a test that reads the name off the `<text>` should
  look for the `<title>`.
- The hour ticks, and the grid lines under them, are as far apart as the widest hour label needs. With `Hour12` they
  thin out a little earlier as the timeline is zoomed out; the 24-hour labels are spaced as before.
- A `ResourceLabelFont`, `ResourceGroupFont`, `DateLabelFont`, `HourLabelFont`, `BarLabelFont` or `ResourceChevronFont`
  written with a `var()`, or sized in `em` or `%`, is resolved on the root of the component for every renderer. The
  canvas renderer used to ignore the first and to count the others from 10px.
- The labels no longer take the `letter-spacing`, `word-spacing`, `text-transform` and `text-indent` of the page around
  the timeline.

### `BitResourceTimeline`'s `AlwaysShowBarTexts` stacks the bars for their texts ([#15949](https://github.com/bitfoundation/bitplatform/issues/15949))

With `AlwaysShowBarTexts` on, the texts of bars narrower than `MinBarWidthForLabels` were drawn but not counted when the
bars were stacked: they were moved to whatever room was left around them, away from their bar, or printed over each
other. They count at every zoom level now. Every text stays at its own bar, those of a narrow bar side by side, and bars
whose texts would collide go to separate lanes, so **a row grows as the timeline is zoomed out**, to several times its
`ResourceHeight` on a busy one. A section's text that does not fit is cut off at the edges of its section instead of left
out, and an icon in its way gives way to it.

An app that leaves the option off has nothing to change. To keep the rows low with it on, cap the lanes with
`MaxStackLanes`, or set `StackOnLabelCollision = false` to stack by time alone, where the texts of different bars may
overlap.

### `BitButtonGroup`, `BitCheckbox`, `BitChoiceGroup`, `BitEmptyState`, `BitRichTextEditor` and `BitPivotItem` lay out a few details differently ([#15997](https://github.com/bitfoundation/bitplatform/issues/15997))

No name changes, and most apps have nothing to do. What an app's own CSS or tests may notice:

- **`BitButtonGroup`**: the buttons of a `FullWidth` group share the whole row equally instead of what their texts leave of
  it. A button whose text needs more than its share keeps the text whole and takes the room it needs; `Justified` still makes
  every button the same width whatever its text. A vertical, a wrapping and a scrolling group lay their buttons out as before.
  For the widths of before, set `Styles="@(new() { Button = "flex-basis: auto" })"`.
- **`BitCheckbox`**: beside a `Label` that wraps, the box stands on its first line instead of in the middle of the lines. A
  label of one line, a label above or below the box, a `LabelTemplate` and a custom face (`ChildContent`) stay where they
  were. The box and the text of a `Label` are now in a `.bit-chb-fln` element inside `.bit-chb-lbl`, which a selector with
  a child combinator (`.bit-chb-lbl > .bit-chb-box`) has to name. For the centered box of before, set
  `Styles="@(new() { Box = "align-self: center" })"`.
- **`BitChoiceGroup`**: beside a text that wraps, or one with a description under it, the circle stands on the first line
  instead of in the middle of the lines. An item of one line, one with an image or a template, and a label above or below
  the circle stay where they were. The parts of an item with neither an image nor a template are now in a `.bit-chg-ifl`
  element inside `.bit-chg-itl`, which a selector with a child combinator (`.bit-chg-itl > .bit-chg-rad`) has to name. For
  the centered circle of before, set `Styles="@(new() { ItemRadioButton = "align-self: center" })"`.
- **Text set in another size** through `Styles.Label` of a `BitCheckbox` or `Styles.ItemText` of a `BitChoiceGroup` shares its
  baseline with the size the box or the circle is lined up for, which leaves the two a few pixels off center. Set the size
  through `--bit-Checkbox-font-size` / `--bit-ChoiceGroup-font-size` (or `Size`), which both follow.
- **`BitEmptyState`** (and `BitAiEmptyState`) is `align-self: stretch`, so it fills the width of a `BitStack` or any flex
  column that does not stretch its items. In a row it keeps the width of its text and takes the height of the row. Its parts
  stand in the middle of an empty state taller than they are; for the top of it, set `Style="justify-content: flex-start"`.
- **`BitRichTextEditor`**: the divider between two groups of the toolbar is the `::before` of the second one rather than
  the border at the end of the first. CSS that hid or recolored it through the border of `.bit-rte-grp` sets
  `--bit-RichTextEditor-divider-color` or styles `.bit-rte-grp::before` instead.
- **`BitPivotItem`** writes its `ItemCount` with the thousands separator and the digits (`NumberFormat.NativeDigits`) of the
  current culture: `(12,345)` in English, `(۱۲٬۳۴۵)` in Persian.

### `BitIcon` and `BitActionButton` draw their icon in the role's text color ([#15998](https://github.com/bitfoundation/bitplatform/issues/15998))

An explicit `Color` painted the glyph of a Text or an Outline `BitIcon`, and the icon and the spinner of a
`BitActionButton`, in the role's main color. That color is picked to fill a surface: a secondary or a warning icon was
around 2:1 on a white page, under the 3:1 an icon needs (WCAG 1.4.11). They take the role's text color now
(`--bit-clr-<role>-fg`), as the unfilled variants of the buttons do, so **a colored icon is darker in a light theme and
lighter in a dark one**, and it keeps its contrast under the pointer and while pressed. The Primary and the foreground
roles look the same as before, and so do an icon with no `Color`, a Fill icon and the border of an Outline one.

A **background or border role** has no text color of its own, so its icon is drawn in the page's text color
(`--bit-clr-fg-pri`) rather than in the background's or the border's. An app that used one to put a light icon on a dark
surface (`Color="BitColor.PrimaryBackground"`) leaves `Color` unset and sets the color itself:
`Style="--bit-Icon-color: var(--bit-clr-bg-pri)"`. The same brings the main color back where it is wanted:
`--bit-Icon-color: var(--bit-clr-sec)`. A clickable icon derives its hover and press shades from that variable.

A `BitActionButton` does not: `--bit-ActionButton-icon-color` is its icon at rest only, and with `Color` unset the rest
falls back to the primary role. Set the states along with it, or the icon turns blue under the pointer:

```razor
<BitActionButton IconName="@BitIconName.Edit"
                 Style="--bit-ActionButton-icon-color: var(--bit-clr-bg-pri);
                        --bit-ActionButton-hover-color: var(--bit-clr-bg-pri);
                        --bit-ActionButton-active-color: var(--bit-clr-bg-pri);" />
```

The hover and active variables color the label too. Where they matter, set `--bit-ActionButton-focus-color` for the
focus ring and `--bit-ActionButton-disabled-color` for the disabled icon and label as well.

The text color is picked for the page, so a **colored icon inside a filled control or on any other colored surface** can
lose contrast: in the light theme, a Warning icon on a primary fill went from 2.4:1 to 1.04:1, and a Secondary one from
1.9:1 to 1.25:1. That includes an Outline or a Text button, which is filled under the pointer. Leave `Color` unset there
and let the icon follow the text around it, with `--bit-Icon-color: currentColor` on the icon or on any element around it.

### `OnEnter` of `BitTextField` and `BitPhoneInput` is raised after the typed text is committed ([#16001](https://github.com/bitfoundation/bitplatform/issues/16001))

Without `Immediate`, or with a debounce or a throttle still running, `OnEnter` was raised before the text just typed
reached the bound value, which it got from the change event the browser raises after the key. A field with an `OnEnter`
now commits that text first, as `BitNumberField` does, so **`ValueChanged` and `OnChange`** (and the
`NumberChanged`, `CountryChanged` and `OnCountryChange` of `BitPhoneInput`) **are raised before `OnEnter`** instead of
after it, and `OnEnter` waits for their handlers to complete. The change event that follows does not report the same edit
again.

- In a `Multiline` field, an Enter kept from breaking the line by `PreventEnter` commits, too, though the browser raises
  no change event for it. One that breaks the line (without `PreventEnter`, or with Shift held) goes on with the edit: it
  raises `OnEnter` but commits nothing, as before.
- The commit starts before `OnKeyDown` is raised for the Enter, so a value an `OnKeyDown` handler sets replaces the typed
  text rather than being replaced by it.
- `OnEnter` runs after the render of the commit, no longer in the same pass as the key press: a unit test awaits the key
  (`KeyDownAsync`), and the submit of a form the field is in may run before it.
- With `Immediate` and `Trim`, Enter trims the value before `OnEnter` as well.
- With `Immediate`, `OnEnter` waits for the handlers of the latest text committed as it was typed, too, where they are
  asynchronous and still running.

A field without an `OnEnter` has nothing to change, nor has one with `Immediate`, no debounce or throttle, no `Trim` and
synchronous handlers.

### `BitAccordion`'s expander keeps its distance on its wrapper ([#16002](https://github.com/bitfoundation/bitplatform/issues/16002))

The expander stood closer to the text than the icon at the other end does: its icon, and the spinner of a busy header,
had a margin of 5px on both sides, and an `ExpanderTemplate` had none. The room is now a margin of the wrapper around
all three (`bit-acd-eiw`, the `ExpanderIconWrapper` class-style part): 8px on the side of the text and 5px on the side
of the header's edge. The same goes for the items of a `BitAccordionList`, whose parts are `ItemExpanderIconWrapper`,
`ItemExpanderIcon` and so on.

An app that sets no spacing or paint of its own on these parts has nothing to change. One that does:

| What the app sets | What happens now | What to write |
| --- | --- | --- |
| a margin on `ExpanderIcon`, `ExpandedIcon` or `Spinner`, or on `.bit-acd-eic` / `.bit-acd-spn` | it adds to the wrapper's margin instead of replacing the default, so `margin: 0` does nothing | the same margin on `ExpanderIconWrapper` |
| a margin on `ExpanderIconWrapper`, or on `.bit-acd-eiw` | it is the whole distance, where it used to add to the icon's own 5px | 5px more on each side it sets |
| spacing inside an `ExpanderTemplate` | it adds to the wrapper's margin | `margin: 0` on `ExpanderIconWrapper` |
| a background, a border or a radius on `ExpanderIconWrapper` | it is drawn tight around the icon, since the 5px is outside the box | `margin-inline: 0; padding-inline: 5px` on `ExpanderIconWrapper` |

### Every callout keeps 8px from the edges of the screen ([#15994](https://github.com/bitfoundation/bitplatform/issues/15994))

The popup of `BitCallout` and of every component that opens one (`BitPopConfirm`, `BitMenuButton`, `BitDropMenu`,
`BitDropdown`, the pickers, ...) used to lie flat against the left edge of the screen, and 3px from the right one. It
keeps 8px from each edge now: `BitCallout`'s `CollisionPadding` is **8 by default instead of 0**, and the other
components keep the same distance. A popup whose trigger is closer to the edge than that no longer lines up with it to the
pixel, and one with just enough room on a side can open on the other. One too big for the padding gives up as much of it
as it takes to stay whole and off its trigger, and a responsive panel or sheet still runs to the edges.

To bring the old placement of a `BitCallout` back, set `CollisionPadding="0"` on it, or on all of them (the one in a
`BitPopConfirm` included) with a `BitCalloutParams { CollisionPadding = 0 }` in a `BitParams` around them. An explicit
`CollisionPadding` is the same on both sides as well: the right one had 3px more than it asked for. Only one below 3px
still differs: the callout never comes closer than 3px to the right edge, so with a padding of zero it lies flat against
the left edge and 3px from the right one, as it used to.

### The fields of `BitDataGrid` have a border color of their own ([#15982](https://github.com/bitfoundation/bitplatform/issues/15982))

The search box, the filter fields, the cell editors and the page size list took their border from
`--bit-DataGrid-border-color`, the color of the lines between the rows, which is hardly visible as the edge of a field.
They now read the new `--bit-DataGrid-input-border-color`, which defaults to `--bit-clr-brd-pri`, the border of
`BitTextField`. An app that sets `--bit-DataGrid-border-color` and wants the fields to follow it sets both variables.

### `BitMessage` keeps its actions beside a text that leaves them the room ([#15987](https://github.com/bitfoundation/bitplatform/issues/15987))

The `Actions` of a `Multiline` message, and of an `AutoMultiline` one that wrapped, always took a row of their own. They
now sit at the end of the row the text is on, and move below it only where the two do not fit side by side: a text too
long for one line still has the actions below it. On a single-line message, a `Title` is no longer held to 60% of the
line where the content leaves it more; only where both are too long do they split it 60 to 40.

- To keep the actions of a multiline message on a row of their own, set `flex-basis: 100%` on them, through
  `Styles="@(new() { Actions = "flex-basis: 100%;" })"` or a class in `Classes.Actions`.
- The actions (`bit-msg-act`) and the content (`bit-msg-con`) are now the children of a new `bit-msg-bdy` element inside
  `bit-msg-rct`, in either layout. A selector or a test locator that reached them as direct children
  (`.bit-msg > .bit-msg-act`, `.bit-msg-rct > .bit-msg-con`) goes through it, or uses a descendant.
- The focus reaches the actions of a multiline message before its expander and dismiss buttons, as on a single line,
  rather than after them, and a row of actions below the text ends where the text does, ahead of those buttons.
- The content container of a multiline message (`Classes.Container` / `Styles.Container`) grows to the room beside the
  actions, so a `width` set on it is only where it starts from. Set `flex-grow: 0` with it to hold it to that width.
- The title and the content of a single-line message are laid out on a grid rather than in a flex row. A
  `flex-direction` set on their wrapper (`Classes.ContentWrapper` / `Styles.ContentWrapper`), or a `flex` on either of
  them, needs a `display: flex` on the wrapper to go with it.
- Several actions keep 8px between them, in either layout, and those of a single-line message are centered on its line, or
  on the height of its expander and dismiss buttons where it has them, instead of sitting at its top
  ([#16155](https://github.com/bitfoundation/bitplatform/issues/16155)). An app that spaced them with margins of its own
  drops those, or sets `gap: 0` on them through `Classes.Actions` / `Styles.Actions`.
- Actions of different heights keep their own height and share a middle, in either layout, instead of being stretched to
  the tallest one. To stretch them again, set `align-items: stretch` through `Classes.Actions` / `Styles.Actions`.
- The room below the actions of a multiline message follows its `Size`, as the text's does: 4px on a small one and 16px on
  a large one, instead of 8px on every one.

### `BitPivot`'s More button is marked the way the selected tab is ([#15983](https://github.com/bitfoundation/bitplatform/issues/15983))

With `OverflowBehavior="BitPivotOverflowBehavior.Menu"`, the button of the overflow menu only turned the pivot's color
while the selected tab was folded away. It is drawn as the selected tab would be now: the indicator in `Link`, the fill in
`Tab`, the open frame in `Outline`. **Its icon takes the color of the selected tab's text** instead of the accent. For the
accent of before, style `.bit-pvt-mor-sel`; its class is unchanged.

### `BitTimeZonePicker` lines up with the other fields ([#15986](https://github.com/bitfoundation/bitplatform/issues/15986))

No name changes, and most apps have nothing to do. What an app's own CSS or tests may notice:

- **The padding of the field** is 8px on both sides at every `Size`, as in `BitTextField` and `BitDropdown`, instead of the
  padding of a button. `Size` no longer sets it, so `--bit-TimeZonePicker-padding` applies to a picker with an explicit
  `Size` as well. For the padding of a medium field as it was, set `--bit-TimeZonePicker-padding: 0 16px` (`0 12px` under
  the Fluent 2 preset).
- **The caret** (`bit-tzp-car`, the `Caret` class-style part) is the chevron icon of `BitDropdown`, an `<i>`, instead of a
  `<span>` drawn as a triangle with its borders. CSS that recolored it through `border-top-color` sets
  `--bit-TimeZonePicker-caret-color` or `color`, and one that resized it through `border-width` sets `font-size`. The new
  `CaretDownIcon` and `CaretDownIconName` replace the icon. The default icon is a right-pointing chevron turned down by a
  `transform`, which a `transform` of the app's own replaces: CSS that turned the caret over while the list is open with
  `transform: rotate(180deg)` sets `rotate: 180deg` instead, which adds to it.
- **The offset, the place and the country of a row** share a baseline and are in a `.bit-tzp-itc` element inside
  `.bit-tzp-itm`, which a selector with a child combinator (`.bit-tzp-itm > .bit-tzp-inm`) has to name. That element
  inherits the `gap`, `flex-flow` and `justify-content` of the row, so the ones set through the `Item` class-style part
  work as before; an `align-items` or a `display` (a grid, for example) meant for the three of them is set on
  `.bit-tzp-itc`. A row with an `ItemTemplate` renders as before.

### The panel, dialog or modal opened last is on top ([#16063](https://github.com/bitfoundation/bitplatform/issues/16063))

A `BitDialog` or a `BitModal` opened from a `BitPanel` it was not declared inside came up behind the panel, whose layer
is above theirs, and two of the same kind were layered by where they are in the page. The one opened last now covers the
ones already open. It keeps the layer it had, and the ones it covers are lowered under it while it is open, by
`--bit-zin-modal`, `--bit-zin-overlay` and `--bit-zin-callout` written on the root of each. A `BitMarkdownEditor`, a
`BitRichTextEditor`, a `BitImageViewer` and a `BitAiArtifactView` take part while they are full screen.

- **A workaround is no longer needed**: a `ZIndex` that lifts a panel over another one, a `--bit-Dialog-z-index` or a
  `--bit-Modal-z-index` that lifts the dialogs over the panels, or a `--bit-Panel-z-index` that puts the panels under
  them, can be removed. One that is kept is still followed, so a dialog still comes up behind a panel given a layer
  above it.
- **A panel put under the dialogs by a lower layer** (a `ZIndex` or a `--bit-Panel-z-index` under theirs) now covers a
  dialog that is already open when the panel is opened over it.
- **An element of the app stacked between 1000 and 1300** may paint over a panel, a dialog or a modal while another one is
  open over it: the lowered ones are right under the lowest layer of what covers them, 1091 to 1093 under a dialog.
- **A panel, dialog or modal declared inside an element with a stacking context of its own** - a pinned `BitHeader`, the
  header, the footer or the sticky nav panel of a `BitLayout`, a box with a `transform` - is still layered by that
  element, so it still comes up behind a panel. Declare it outside of that element.
- **A panel with `AbsolutePosition`** is one layer above `--bit-zin-base` (1001) instead of on `--bit-zin-modal` (1100), so
  what is open over the page stays over it. An element of the app between the two in the same box may now cover it.
- **`--bit-zin-*` tokens are declared on `:root` alone**, no longer again on each element with a `bit-theme`. An app's own
  value for one of them on `:root` now applies on a page whose `html` has a `bit-theme`, where it was ignored, and
  reaches the themed regions inside the page.

### `BitMessage`'s icon is centered on the first line of its text ([#15971](https://github.com/bitfoundation/bitplatform/issues/15971))

The icon had a margin of its own, so one of another size than the default (`--bit-Message-icon-size`, `Size`, an
`IconTemplate`) sat above or below the text. It is centered on the first line of the text now, and one that fits beside
that line no longer makes a one-line message taller than its text does: one with an icon is about 2px shorter, a `Small`
one about 5px, and one with a larger icon more. An icon too tall for the line still makes the message taller, with half
of the text's inset above and below it.

- The icon container (`bit-msg-ict`, the `IconContainer` class-style part) is a grid with no margin above and below, and
  a padding there of half the text's inset. A `margin` or a `padding` an app sets on it moves the icon off the text, so
  one that only lined the icon up is removed.

### `BitVirtualize` hides its placeholders from assistive technologies ([#15971](https://github.com/bitfoundation/bitplatform/issues/15971))

A row still loading, drawn from the `PlaceholderTemplate`, was an item with no name. It is `aria-hidden` now, with no
`role`, `aria-setsize`, `aria-posinset` or `tabindex` until its item arrives; the `aria-busy` of the list says it is
loading. The focus of a list navigated to such a row stays on the list and moves to the item once it is there. CSS or a
test locator that found a placeholder by its role uses `.bit-vir-itm[aria-busy]`, which is unchanged.

### AI components: an empty chat, JSON, the header of an artifact and the direction of a message ([#15967](https://github.com/bitfoundation/bitplatform/issues/15967))

- **`BitAiMessageList`** (and `BitAiChat`) with no messages shows its empty state from the top instead of scrolling to its
  end.
- **`BitAiJsonView`** is laid out left to right in every page, as `BitAiCodeBlockView` lays out its code: its `Dir` and the
  direction around it no longer turn the tree, its indents or its chevrons.
- **`BitAiArtifactView`** renders the version dropdown and the buttons of its header in a `.bit-aiatv-ctl` element, which goes
  below the title where the two do not fit on one row. A selector with a child combinator
  (`.bit-aiatv-hdr > .bit-aiatv-ver`) has to name it.
- **A cascaded `BitDir`** (`<CascadingValue Value="BitDir.Rtl">`) no longer sets the direction of the text of a message, of
  Markdown or of the prompt input: each reads in the direction of its own words, as under a `dir` attribute of the page. The
  `Dir` of the component itself, on its markup or through `BitParams`, still sets it.
- **`BitAiMessageActions`** renders the model, the usage and the time before the actions instead of after them.

### The quiet buttons of the AI components have colors of their own ([#15960](https://github.com/bitfoundation/bitplatform/issues/15960))

The suggestions of `BitAiEmptyState`, the follow-up prompts of `BitAiChatMessage` and the button of
`BitAiScrollToLatest` took the `--bit-Button-*` colors an app sets for its buttons, so an app that sets
`--bit-Button-fill-background` got a row of primary buttons in every empty chat. They no longer do: they keep the
neutral look they have in an app that sets none, and read their own `--bit-AiEmptyState-suggestion-*`,
`--bit-AiChatMessage-follow-up-*` and `--bit-AiScrollToLatest-*` color variables. The other `--bit-Button-*` variables
(the padding, the font, ...) still reach them.

An app that wants them in the color of its buttons sets the new ones to it, for instance
`--bit-AiEmptyState-suggestion-background` and `--bit-AiEmptyState-suggestion-color`. The hover and the pressed state keep
those two until `--bit-AiEmptyState-suggestion-hover-background` and `--bit-AiEmptyState-suggestion-active-background`
give them a shade of their own. A `--bit-Button-*` color set on the buttons themselves, through `Classes` or `Styles`
(`Suggestion`, `FollowUpButton`, `Button`), still works.

## 11.2.0

### `BitParams` cascades the params objects of the packages through its scope ([#15895](https://github.com/bitfoundation/bitplatform/issues/15895))

`BitParams` used to cascade every params object it holds as a cascading value of its type, named after it
(`BitButtonParams.ParamName`, ...), each merged with the one of the `BitParams` around it on every render. Now it
cascades a `BitParamsScope` under each of those names instead, and each component takes its own params object from it
the first time it asks: an object no component reads is never merged, and one handed in a `BitDeferredParams` is never
made.

The components of the packages take theirs as before, and so does a component of your own reading a params type of your
own (`[CascadingParameter(Name = MyParams.ParamName)] MyParams?`): a params object of a type of your own is still
cascaded as its type, merged. Which of a `BitParams` and a `CascadingValue` of your own named after a params object a
component takes it from is still decided by which of the two is nearer - except for a params object of the packages
under a name the `BitParams` starts listing only after its content has rendered: that one reaches the components
without building them again, so a `CascadingValue` of your own named after it comes first there, wherever it is. List
the name from the first render (an empty params object will do) to keep the nearer one winning. Listing, or no longer
listing, a params object of a type of your own builds the content of the `BitParams` again, as listing a new one always
did: a `CascadingValue` of its type has to be there when a component is created to reach it.

A component of your own that reads a params object of the packages through its cascading parameter
(`[CascadingParameter(Name = BitButtonParams.ParamName)] BitButtonParams?`), or one handed in a `BitDeferredParams`,
gets nothing from a `BitParams` now. Take the scope and ask it:

```csharp
[CascadingParameter] public BitParamsScope? ParamsScope { get; set; }

private BitButtonParams? ButtonParams => ParamsScope?.Get<BitButtonParams>(BitButtonParams.ParamName);
```

### `BitEmbed`'s placeholder is named by what its template says ([#15847](https://github.com/bitfoundation/bitplatform/issues/15847))

Given no `PlaceholderAriaLabel`, the click-to-load button of a `BitEmbed` with a `PlaceholderTemplate` used to carry
`aria-label="Load {Title}"`, which replaced whatever text the template showed: a "Play video" on the button was not
part of its name, so speech input saying it did not reach the button (WCAG 2.5.3, Label in Name). Now the button
carries no `aria-label` and is named by its content: the template's text, then the "Load {Title}" in a visually hidden
`<span class="bit-emb-lbl">` - `Play video Load Getting started`, or `Load Getting started` for a template that is a
picture alone. A `PlaceholderAriaLabel` still names the button by itself, as before.

A test or a script that finds the button by `[aria-label="Load ..."]` finds nothing now: find it by its role and name
(`GetByRole(AriaRole.Button, new() { Name = "Load Getting started" })` matches either name), or by `.bit-emb-plh`. A
`PlaceholderAriaLabel` you set has to hold the words your template shows.

### A component given no `Id` renders no id on its root unless it needs one, or `AutoId` asks for it ([#15783](https://github.com/bitfoundation/bitplatform/issues/15783))

Every component used to render its `UniqueId` as the id of its root element whenever no `Id` was given, so a page of
2,000 components made and carried 2,000 ids nothing read. Now the root element renders:

- the `Id` you give it, as before;
- else its `UniqueId`, where the component needs it to work (its script or its parts look the root up by id - a
  dropdown, a dialog, a callout, a tooltip, a draggable button, ...) or where the new `AutoId` parameter asks for it;
- else no id at all.

`UniqueId` itself is unchanged: it is still unique, still the same for the life of the component, and still made the
first time something reads it. Nothing changes for a component you give an `Id`.

Code that looks the root element up by the `UniqueId` it read off a component (`document.getElementById(...)`, a
`#...` selector, an `aria-*` reference to it) now finds nothing. Give that component an `Id`, or set `AutoId="true"`
on it, or bring the old behaviour back for every component at once:

```csharp
builder.Services.AddBitBlazorUIServices(options => options.AutoId = true);
```

(or `BitComponentBase.DefaultAutoId = true;` at startup). A component's `Bit*Params` object (`BitButtonParams`, ...)
cascaded through `BitParams` can set `AutoId` for the components it reaches, as it does `Dir` or `Disabled`.

### The components' own `[JSInvokable]` callbacks take arrays and records as a `JsonElement` ([#15740](https://github.com/bitfoundation/bitplatform/issues/15740))

JS interop serializes with reflection, which in an app published with Native AOT has no converter for an array of
numbers, an enum or a struct, so such a value failed only at runtime, in that app alone. The callbacks the components'
scripts call with such a value now take its JSON and read it themselves, and the one that answered with a record answers
with its JSON:

- `BitPivot.OnSetOverflowItems` takes a `JsonElement` instead of an `int[]`.
- `BitCodeEditor._OnEdits` takes its `ranges` as a `JsonElement` instead of an `int[]`.
- `BitMarkdownEditor._ApplyCommand` returns a `JsonElement` instead of a `BitMarkdownEditorEditResult`.
- `BitPdfViewer.EnsurePagesRendered` and `EnsureThumbsRendered` take a `JsonElement` instead of an `int[]`.
- `BitResourceTimeline._OnAllocationsChanging` takes its start and end times, and the previous ones, as `JsonElement`s
  instead of `long[]`s.
- `BitRichTextEditor._OnContentChanged` and `_OnFactsChanged` take the facts as a `JsonElement` instead of a
  `BitRichTextEditorContentFacts`.
- `BitVirtualize._ItemsMeasured` takes its indices and sizes as `JsonElement`s instead of an `int[]` and a `double[]`.

Only the components' scripts call them. Code that called one itself passes the JSON
(`JsonSerializer.SerializeToElement(value)`), and reads `_ApplyCommand`'s answer with `JsonSerializer.Deserialize`.

## 11.0.0

### `BitThemeSwitcher`'s `DarkSchemeIconName` and `LightSchemeIconName` are null unless set ([#15397](https://github.com/bitfoundation/bitplatform/issues/15397))

The two parameters were `string` properties holding their defaults, `"ClearNight"` and `"Sunny"`. They are now `string?`
and null unless set, and the defaults are applied at render time, so that an unset name leaves the button to the new
`DarkSchemeIconUrl` / `LightSchemeIconUrl` (and the new `DarkSchemeIcon` / `LightSchemeIcon` win over both). The buttons
show the same glyphs as before. What an app can notice:

- **Reading the property back** (through a `@ref`, or in a derived component) gives `null` rather than the glyph the
  button shows. Take `"ClearNight"` / `"Sunny"` (`BitIconName.ClearNight` / `BitIconName.Sunny`) for an unset name.
- **An empty name** (`DarkSchemeIconName=""`) used to render an empty glyph, and now renders the default one. Pass the
  glyph wanted, or hide the toggle with `NoColorScheme`.
- **The optical nudge of the sun glyph** (`.bit-ths-drk .bit-icon`) now applies to the built-in `Sunny` glyph alone
  (`.bit-ths-drk .bit-icon--Sunny`), so another built-in glyph given to `LightSchemeIconName` is no longer shifted off
  the circle's center.

### `BitFullCalendar`'s month view reports the whole grid to `OnDateChange` ([#15511](https://github.com/bitfoundation/bitplatform/issues/15511))

The month grid leads and trails with days of the neighbouring months, and those days show their events like any other.
`OnDateChange` (and `GetVisibleRange()`) reported the month alone, so an app loading the events of the reported range
left the borrowed days empty. The month view now reports every day its grid shows - from the first day of its first row
to the last day of its last, a sixth row included when `FixedWeekCount` is on - and the range is reported again when
`FixedWeekCount` or `ShowNonCurrentDates` changes. With `ShowNonCurrentDates` off the borrowed days are blank, and the
range is the month alone as before. The day, week, year and agenda views, and the timeline's month view (a column
per day of the month, nothing borrowed), report what they did.

**An app that reads `Start` / `End` as the month** (to title a page, or to key a cache by month) takes the month from
the calendar's `Date` instead, or from the day half-way through the range.

### `BitDateRangePicker` writes its field in its `TimeZone` ([#15511](https://github.com/bitfoundation/bitplatform/issues/15511))

The calendar reads the dates of a value in the picker's `TimeZone`, but the text field wrote each date in the offset the
value carried, so a value handed in with another offset could show one day in the field and another in the calendar,
and open the calendar on the month next to the one holding its start. The field and the month the calendar opens on now
read the value in the `TimeZone` too, as `BitDatePicker` always did. A value in the picker's own zone - every value the
picker produces, and every value of an app that leaves `TimeZone` at its default and hands in local dates - shows exactly
as before.

### `BitRichTextEditor`'s commands are typed: `BitRichTextEditorCommand` ([#15506](https://github.com/bitfoundation/bitplatform/issues/15506))

`ExecuteCommandAsync` has an overload taking a `BitRichTextEditorCommand`, the commands the toolbar and the shortcuts
use (`ExecuteCommandAsync(BitRichTextEditorCommand.FormatBlock, "h2")`). The string overload stays, and takes a
member's name with its first letter in lower case (`"bold"`, `"formatBlock"`). Nothing is renamed or removed. What an
app can notice in the string overload:

- **It takes the names of the enum, and no other.** The script's insertion names (`"insertHtml"`, `"insertText"`,
  `"insertImage"`, `"insertTable"`, `"insertMedia"`) are refused through `OnError` with `command-failed`, like any
  other name the editor does not have: content goes in through `InsertHtmlAsync` and `InsertTextAsync`, which sanitize
  it and hold it to `MaxLength`.
- **A command with a value goes through the toolbar control's checks.** `"createLink"` refuses an address the policy
  does not allow, and `"foreColor"`, `"backColor"`, `"fontName"` and `"fontSize"` refuse to style what the policy would
  strip (a `span` or its `style`), each through `OnError` as the toolbar does. `"formatBlock"` with no value makes a
  paragraph.

### `BitRichTextEditor` inserts content itself, and refuses a command name it does not know ([#15504](https://github.com/bitfoundation/bitplatform/issues/15504))

Paste, drop, `InsertHtmlAsync`, `InsertTextAsync`, images, tables, media, the horizontal rule, a link inserted at a
caret, the emoji picker and the input rules no longer run the browser's `document.execCommand`. The editor edits the
markup itself, so each insert leaves the same markup in every browser, and no command of the editor goes to the browser
any more. What an app can notice:

- **`ExecuteCommandAsync` refuses a name the editor does not have.** Such a name used to reach `execCommand`, so one the
  editor never offered (`"selectAll"`, `"copy"`, `"insertParagraph"`, `"delete"`) did whatever the browser made of it.
  Now it changes nothing and raises `OnError` with the `command-failed` code. The names the toolbar and the shortcuts
  use, `"undo"` and `"redo"`, and `"formatBlock"` with a tag as the value all work as before; for selecting
  everything, call `SelectAllAsync`.
- **Inserted blocks split the paragraph or heading they go into**: two pasted paragraphs in the middle of a line leave
  the text before them, the paragraphs, and the text after them as blocks side by side. Chromium and WebKit used to put a
  pasted list inside the paragraph (`<p><ul>`), which the editor repaired on the way out; that repair is gone.
- **Inserted markup keeps its own attributes.** Chromium used to bake what the page's stylesheets made the inserted
  elements look like into their `style` attributes (the page's font, `display: inline`), which the editor then took back
  out.
- **A selection across paragraphs is replaced by one paragraph**, the two halves joined around what was inserted.
- **A horizontal rule at the end of a line is followed by an empty paragraph** with the caret in it, in every browser.

### `BitRichTextEditor` writes its links, colors and fonts itself ([#15501](https://github.com/bitfoundation/bitplatform/issues/15501))

Insert link, Remove link, the text and highlight colors, the font family and the font size no longer run the browser's
`document.execCommand`. The editor edits the markup itself, so each one leaves the same markup in every browser. Nothing
is renamed. What an app can notice:

- **A link is one anchor per block** around what is selected, with the formatting inside it
  (`<a href="..."><b>alpha</b> beta</a>`), where the browsers could write one anchor per formatted piece. A link the
  selection reaches into is replaced there by the new one, and keeps its address on the text outside the selection.
- **Remove link removes every link the selection touches, whole**, not only the selected part of it.
- **A color or a font is a `<span style="...">`** around the outermost elements the selection holds all of
  (`<span style="color: rgb(255, 0, 0)"><b>alpha</b> beta</span>`), and inside a link rather than around it. A new
  value replaces the old one on the selected text, and the span is split around it. No browser writes `<font>` any more,
  and the font size is written as the CSS length the toolbar offers, never through the 1-7 scale. A value that is not
  a valid color or size for CSS changes nothing.
- **A color or a font picked at a caret** styles the text typed there next, the same way in every browser.
- **The toolbar reads the colors and fonts as they are laid out** where the selection starts. The highlight is the
  nearest background painted inside the editor.

### `BitRichTextEditor` writes its alignment itself ([#15500](https://github.com/bitfoundation/bitplatform/issues/15500))

Align left, Align center, Align right and Justify no longer run the browser's `document.execCommand`. The editor sets
the alignment on the touched blocks itself, so each button leaves the same markup in every browser. Nothing is
renamed. What an app can notice:

- **The alignment is always a `text-align` style** on the block (`<p style="text-align: center">`), a list item or a
  table cell holding the text. Markup with the presentational `align` attribute (`<p align="center">`) still shows
  aligned, and gets the style in place of the attribute once it is aligned again.
- **A block aligned the way its direction lays it out already carries no style**: Align left takes the style off a
  left-to-right block, and Align right off a right-to-left one. The other side is written out (`text-align: left` in a
  right-to-left block).
- **The toolbar reads the alignment as the block is laid out**, so a block with no style of its own shows Align left in
  a left-to-right editor and Align right in a right-to-left one.

### `BitRichTextEditor` writes its lists and indentation itself ([#15498](https://github.com/bitfoundation/bitplatform/issues/15498))

Bulleted and numbered lists, Increase indent and Decrease indent no longer run the browser's `document.execCommand`.
The editor edits the markup itself, so each command leaves the same markup in every browser. Nothing is renamed. What
an app can notice:

- **A list is never put inside a paragraph.** Chromium and WebKit used to write `<p><ul>...</ul></p>`, which the editor
  repaired on the way out. A list item holds its text directly (`<li>text</li>`), keeps the `style`, `dir` and `lang`
  of the paragraph it was made from, and a list made next to a list of the same kind joins it.
- **Turning a list item back into text splits the list around it**, so only the touched items leave the list. A
  nested item comes out of every level. The other kind of list switches the whole list it is applied in, and a
  checklist given another kind is no longer a checklist.
- **A nested list goes inside the item before it** (`<li>one<ul><li>two</li></ul></li>`). Decrease indent brings an
  item out one level, and out of the list at the top level.
- **Indentation outside a list is a margin**: each step adds 40px of `margin-left` to the block (`margin-right` in a
  right-to-left block), where the browsers used to wrap the block in a `<blockquote>` styled as an indent.
- **The toolbar reads the list from the markup**: in a checklist only the checklist button is pressed, not the bullet
  list button (`UnorderedList` is `false` in `BitRichTextEditorSelectionState` there).

### `BitRichTextEditor` writes its block formats itself ([#15496](https://github.com/bitfoundation/bitplatform/issues/15496))

Paragraph, headings, code block and quote no longer run the browser's `document.execCommand('formatBlock')`. The editor
edits the markup itself, so each format leaves the same markup in every browser. Nothing is renamed. What an app can
notice:

- **A quote wraps the paragraphs it quotes**: `<blockquote><p>text</p></blockquote>`. Chromium and WebKit used to turn
  the paragraph itself into a `<blockquote>` holding the text. A quote saved that way still reads and toggles as a
  quote.
- **Normal text takes lines out of a quote**, splitting the quote around them, and so does the toolbar's quote button
  pressed in one. A heading or a code block chosen in a quote stays in it.
- **A block keeps its `style`, `dir` and `lang`** when it is given another format, so an aligned or right-to-left
  paragraph stays that way as a heading.
- **A code block given another format keeps its lines** as line breaks (`<p>one<br>two</p>`), rather than running them
  together.
- **The format list reads the markup**: a paragraph in a quote shows as Quote (`Block` is `blockquote` in
  `BitRichTextEditorSelectionState`).

### `BitRichTextEditor` writes its inline marks itself ([#15494](https://github.com/bitfoundation/bitplatform/issues/15494))

Bold, italic, underline, strikethrough, subscript, superscript, inline code and clear formatting no longer run the
browser's `document.execCommand`. The editor edits the markup itself, so each command leaves the same markup in every
browser. The tags it writes are the ones it wrote before (`<b>`, `<i>`, `<u>`, `<strike>`, `<sub>`, `<sup>`, `<code>`),
and nothing is renamed. What an app can notice:

- **A mark is read from the markup, in every spelling.** `<strong>` counts as bold, `<em>` as italic, and `<s>` and
  `<del>` as strikethrough, for the toolbar's state and for toggling. Text that is only styled bold or italic (a
  heading, a `font-weight` style) no longer reports `Bold` or `Italic` in `BitRichTextEditorSelectionState`, and the
  toolbar's button is not shown pressed there.
- **Subscript and superscript exclude each other.** Applying one to text that has the other replaces it.
- **Clear formatting keeps links and mentions.** It unwraps the inline formatting elements (marks, `<font>`, a `<span>`
  with nothing but a style) and leaves `<a>`, a `<span>` with other attributes, and code blocks.
- **A mark turned on or off at a caret applies to the text typed there next**, as before, and is dropped once the caret
  moves. Inline code now toggles like the other marks. Before, its button removed the whole inline code element the
  selection started in, and did nothing at a caret outside one.

### `BitRichTextEditor` keeps its own undo history ([#15490](https://github.com/bitfoundation/bitplatform/issues/15490))

Undo and redo no longer go to the browser's native stack, which cannot follow the changes the editor makes to its
content itself. The editor keeps its own history, and `UndoAsync`, `RedoAsync`, Ctrl+Z, Ctrl+Y and Ctrl+Shift+Z, the
toolbar's buttons and the browser's own undo (its Edit menu, a gesture) all go to it. Nothing is renamed. What an app
can notice:

- **Typing is undone a word at a time.** A step ends at a space or punctuation, after a pause of over 600 ms, and where
  typing turns to deleting. Each command, paste, input rule or IME composition is a step of its own. An input rule
  (`**bold**`, `# `) is undone back to the text as it was typed.
- **The toolbar's Undo and Redo are disabled while there is nothing to undo or redo** (`disabled` and
  `aria-disabled="true"`, like every disabled control). A test that clicks Undo on an editor nobody has edited finds
  it disabled. `CanUndo` and `CanRedo` say the same in C#.
- **A value set from .NET before the first edit is where the history starts**, so it cannot be undone into an empty
  editor. A value set after an edit is a step that can be undone, whether or not the editor has the focus. Before,
  only a value set while the editor had the focus could be undone.
- **The history keeps 200 steps**, and drops the oldest past 25 million characters of content in all.

### `BitChart`'s tick `Callback` labels a category axis too ([#15489](https://github.com/bitfoundation/bitplatform/issues/15489))

`BitChartTickOptions.Callback` was ignored on a category axis, which always drew the chart's labels. It is now called
there as on every other axis, as Chart.js calls it: the value it is handed is the category's index into the chart's
labels, and the string it returns is the label drawn (an empty one draws none). A callback written for a value axis and
set on a category scale as well - often through options shared by both - now formats the indexes instead of drawing the
names:

| Before | After |
|---|---|
| `Callback = (v, _) => v.ToString("C")` on a category axis drew `Jan`, `Feb`, ... | it draws `$0.00`, `$1.00`, ...: leave `Callback` unset there, or return `labels[(int)v]` |

The index the callback is handed (its second argument) also no longer counts the unlabelled minor ticks of a
logarithmic axis: the decades are `0, 1, 2, ...` rather than `0, 9, 18, ...`.

A category axis that skips labels to fit keeps every n-th label from the first one and the last one, dropping the
stride label before the last when the two would crowd; with `MaxTicksLimit = 1` it draws the first label alone, where
it drew the first and the last.

### `AddBitBlazorUIExtrasServices` takes a `commandPalette` argument ([#15465](https://github.com/bitfoundation/bitplatform/issues/15465))

`AddBitBlazorUIExtrasServices` registers the services of `BitCommandPalette` (its registry, open state and history) along
with the rest of the Extras package, and takes the palette's app-wide `BitCommandPaletteOptions` through a new optional
last parameter:

```csharp
builder.Services.AddBitBlazorUIExtrasServices(commandPalette: options => options.GroupOrder.AddRange(["Navigation", "Actions"]));
```

The source of an existing call compiles as it is, but the method's signature changed: a library compiled against the
previous `Bit.BlazorUI.Extras` that calls it fails with a `MissingMethodException` until it is recompiled.

### `BitResourceTimeline`'s bar texts are one `Texts` with eight positions, and its `Texts` is `Strings` ([#15441](https://github.com/bitfoundation/bitplatform/issues/15441))

`BitResourceTimelineAllocation` labelled a bar through four strings, one per side. They are now the properties of one
`Texts` (a `BitResourceTimelineBarTexts`), which adds a text at the start and the end edge above and below the bar
(`TopStart`, `TopEnd`, `BottomStart`, `BottomEnd`). Each position is a `BitResourceTimelineBarText` with its own
`Text`, `Color`, `Font`, `OffsetX` and `OffsetY`, and a string converts to one implicitly:

| Before | After |
|---|---|
| `TextAbove = "LH441"` | `Texts = new() { TopCenter = "LH441" }` |
| `TextBelow = "Gate 5"` | `Texts = new() { BottomCenter = "Gate 5" }` |
| `TextStart = "08:00"` | `Texts = new() { Start = "08:00" }` |
| `TextEnd = "16:00"` | `Texts = new() { End = "16:00" }` |
| `bar.TextAbove` (read) | `bar.Texts?.TopCenter?.Text` |

The four texts are drawn where they were. The label a bar's default tooltip and accessible name read is the first text
of `TopCenter`, `TopStart`, `TopEnd`, `Start`, `End`, `BottomCenter`, `BottomStart` and `BottomEnd`, which is the
order the old four were read in.

So the bar texts and the words of the timeline itself are not both called texts, the component's `Texts` parameter
(and its counterpart on `BitResourceTimelineParams`) is `Strings`, and its type `BitResourceTimelineTexts` is
`BitResourceTimelineStrings`, with the same members:

| Before | After |
|---|---|
| `<BitResourceTimeline Texts="texts" />` | `<BitResourceTimeline Strings="strings" />` |
| `new BitResourceTimelineTexts { Loading = "..." }` | `new BitResourceTimelineStrings { Loading = "..." }` |

The analyzer reports a `Texts` left on the component and the four removed allocation properties (`BITBC001`), and the
old type (`BITBC002`). With it turned off, a `Texts` left in markup builds and is rendered as an HTML attribute, so the
timeline speaks English again.

### The words a component writes for itself are `Strings` everywhere ([#ISSUE](https://github.com/bitfoundation/bitplatform/issues/ISSUE))

The object holding every word a component writes for itself - the one that localizes it - is called `Strings`, as it is
on `BitDataGrid` and `BitResourceTimeline`. The components that called it `Texts` are renamed to match: the parameter
(and its counterpart on the component's `Bit*Params`) is `Strings`, and its type is `Bit*Strings`, with the same
members. The Markdown pipeline follows: `BitMarkdownPipelineBuilder.Texts`, `BitMarkdownPipeline.Texts` and
`BitMarkdownRenderer.Texts` are `Strings`, `UseTexts()` is `UseStrings()`, and `BitMarkdownTexts` is
`BitMarkdownStrings`.

| Before | After |
|---|---|
| `<BitChart Texts="texts" />`, `new BitChartTexts { ... }` | `<BitChart Strings="strings" />`, `new BitChartStrings { ... }` |
| `<BitColorPicker Texts="texts" />`, `new BitColorPickerTexts { ... }` | `<BitColorPicker Strings="strings" />`, `new BitColorPickerStrings { ... }` |
| `<BitFullCalendar Texts="texts" />`, `new BitFullCalendarTexts { ... }` | `<BitFullCalendar Strings="strings" />`, `new BitFullCalendarStrings { ... }` |
| `<BitImageViewer Texts="texts" />`, `new BitImageViewerTexts { ... }` | `<BitImageViewer Strings="strings" />`, `new BitImageViewerStrings { ... }` |
| `<BitMarkdownEditor Texts="texts" />`, `new BitMarkdownEditorTexts { ... }` | `<BitMarkdownEditor Strings="strings" />`, `new BitMarkdownEditorStrings { ... }` |
| `<BitPdfViewer Texts="texts" />`, `new BitPdfViewerTexts { ... }` | `<BitPdfViewer Strings="strings" />`, `new BitPdfViewerStrings { ... }` |
| `new BitChartParams { Texts = ... }` (and the other `Bit*Params`) | `new BitChartParams { Strings = ... }` |
| `builder.UseTexts(new BitMarkdownTexts { ... })` | `builder.UseStrings(new BitMarkdownStrings { ... })` |
| `builder.Texts.AlertNote = "..."`, `pipeline.Texts`, `renderer.Texts` | `builder.Strings.AlertNote = "..."`, `pipeline.Strings`, `renderer.Strings` |
| `new BitMarkdownRenderer(renderers, texts)` | `new BitMarkdownRenderer(renderers, strings)` (only the parameter's name changed) |

The analyzer reports a `Texts` left on any of these components, their `Bit*Params` and the Markdown pipeline types, and a
`UseTexts()` call (`BITBC001`), and the old types (`BITBC002`). With it turned off, a `Texts` left in markup builds and
is rendered as an HTML attribute, so the component speaks English again.

### `BitCard` draws on its root's `::after` ([#15380](https://github.com/bitfoundation/bitplatform/issues/15380))

The accent bar of the new `Accent` parameter and `--bit-Card-accent-color` variable is the border of a layer over the
card, the root's `::after` pseudo-element. Since the variable can draw a bar on any card, that layer is there on every
card, with or without an accent: `content: ""`, `position: absolute`, `inset: 0`, a negative `margin` the width of the
card's rule, `box-sizing: border-box`, `border-radius: inherit` and `pointer-events: none`.

**An app that decorates the `::after` of a card's root** (through `Class`, `Classes.Root` or a `.bit-crd::after` rule
of its own) now has those declarations merged into its pseudo-element, so a badge placed with `top` / `right` is
stretched over the whole card. Draw the decoration on an element of its own inside the card instead, or set each of
those properties back in the app's rule:

```css
.my-card::after {
    content: "NEW";
    position: absolute;
    inset: 4px 4px auto auto;
    margin: 0;
}
```

### `BitMenuButton` reads a `Description` and a `Match` off custom items ([#15375](https://github.com/bitfoundation/bitplatform/issues/15375))

`BitMenuButtonNameSelectors` has two new members, `Description` and `Match`. Like the other name selectors, they read
the property of the same name off a custom item class when no selector is given:

- **A `Description` property** is rendered as a second line under the item's text and announced as its description
  (`aria-describedby`). The item's accessible name then becomes its text and secondary text alone
  (`aria-label`), unless it has an `AriaLabel`.
- **A `Match` property** of type `BitNavMatch?` marks the item whose `Href` matches the current URL with
  `aria-current="page"` and the `Current` class-style part. A property named `Match` of any other type is
  ignored.

**An app whose custom item class has a `Description` property used for something else** turns the new reading off
with a selector that returns null:

```csharp
NameSelectors = new() { Description = { Selector = _ => null } };
```

### `BitFullCalendarState` is read-only, but for its filters ([#ISSUE](https://github.com/bitfoundation/bitplatform/issues/ISSUE))

`BitFullCalendar.State` is what the calendar is showing, for an app to read. The 56 members that changed it are no
longer public. Each was the plumbing between the calendar and its parts, or a second way to do what a parameter, a
`Settings` property or a method of `BitFullCalendar` already does. Several of them were undone by the calendar's next
render, which applies its parameters again. Its color and attendee filters keep their public methods (`SetColorFilter`,
`SetAttendeeFilter`, `FilterByColor`, `ClearFilter`), since nothing else sets them. What to use instead:

| Was on `State` | Use |
| --- | --- |
| `SetSelectedDate(date)` | `BitFullCalendar.GoToDate(date)`, or `DefaultDate` |
| `GoToToday()`, `NavigateNext()`, `NavigatePrevious()` | The methods of the same names on `BitFullCalendar` |
| `SetView(view)`, `SetMode(mode)` | `BitFullCalendar.ChangeView(view)`, `ChangeMode(mode)`, or `DefaultView`, `DefaultMode` |
| `SetUse24HourFormat`, `SetBadgeVariant`, `SetStartOfDayHour`, `SetSlotDurationMinutes`, `SetHiddenDays`, `SetFirstDayOfWeek`, `SetShowWeekNumbers`, `SetShowCurrentTimeIndicator`, `SetMaxEventsPerDayCell`, `SetRequireEventDescription`, `SetAllowEventOverlap`, `SetAllowRangeSelection`, `SetBusinessDays`, `SetHighlightBusinessHours`, `SetRestrictToBusinessHours`, `SetFixedWeekCount`, `SetShowNonCurrentDates`, `SetNavLinks`, `SetAgendaModeGroupBy`, `SetEventLayout`, `SetShowDayViewCalendar`, `SetWeekDayCount` | The `Settings` property of the same name |
| `SetVisibleHours(start, end)`, `SetBusinessHours(start, end)` | `Settings.VisibleStartHour` / `VisibleEndHour`, `Settings.BusinessStartHour` / `BusinessEndHour` |
| `SetEditPermissions(add, edit, delete, drag, resize)` | `Settings.AllowAdd`, `AllowEdit`, `AllowDelete`, `AllowDrag`, `AllowResize` |
| `ToggleTimeFormat()`, `ToggleShowWeekNumbers()`, `ToggleShowCurrentTimeIndicator()`, `ToggleHighlightBusinessHours()`, `ToggleShowDayViewCalendar()`, `ToggleEventLayout()` | Set the `Settings` property to the opposite of what `State` reads |
| `SetReadOnly`, `SetDateBounds`, `SetCulture`, `SetDirection`, `SyncViews` | The `ReadOnly`, `MinDate` / `MaxDate`, `Culture` / `CultureName`, `Dir` and `Views` parameters |
| `Initialize`, `SyncEvents`, `AddEvent`, `UpdateEvent`, `RemoveEvent`, `SyncResources` | The `Events` and `Resources` parameters: change the list the calendar is given |
| The constructor, `StartDrag`, `EndDrag`, `HandleDrop`, `UpdateUI`, `MarkCurrentRangeReported`, `AgendaScrollToTodayNonce` | Nothing: the calendar's own plumbing, which a `State` an app constructs is never attached to. With no public constructor, `BitFullCalendarState` can no longer be constructed or derived from. |

### Five of `BitDataGrid`'s helper types are internal ([#ISSUE](https://github.com/bitfoundation/bitplatform/issues/ISSUE))

`BitDataGridDataProcessor`, `BitDataGridQueryableProcessor`, `BitDataGridPropertyAccessor<TItem>`,
`BitDataGridColumnSlot<TItem>` and `BitDataGridExcelStyle` are the machinery `BitDataGrid` works with, and none of
its parameters, callbacks or templates hands one of them out, so they are no longer public:

- **The two processors** apply a search, filters, sorts, groups and aggregates through the grid's own column
  components, keyed by their ids, and read each column's field through a reader the column sets up only as it renders
  inside a grid. Columns built outside one are skipped, so the processors could not apply a
  `BitDataGridReadRequest` anywhere but in the grid. The grid still applies all of it to the rows it is given in
  `Items`, a list or an `IQueryable<TItem>` (which a provider such as EF Core runs at the source). An `OnRead`
  handler applies the request's `Search`, `Filters`, `Sorts`, `Skip` and `Take` to its own data source, as before.
- **`BitDataGridPropertyAccessor<TItem>`** is how a column reads and writes the field its `Field` or `Property` names.
- **`BitDataGridColumnSlot<TItem>`** is a cell position while `VirtualizeColumns` is on.
- **`BitDataGridExcelStyle`** carries the colors and fonts read off the rendered grid when `ExcelExportStyled` is set.

### `BitFullCalendarChangeNotifier`, `BitFullCalendarColorScheme` and `BitFullCalendarHelpers` are internal ([#ISSUE](https://github.com/bitfoundation/bitplatform/issues/ISSUE))

These are the machinery `BitFullCalendar` and its parts work with: the change notifier that hands a drag, a resize or
an edit to `OnChanging` and `OnChange`, the color scheme the calendar builds from `EventColorOptions`, and the date,
layout and recurrence helpers its views are drawn with. None of `BitFullCalendar`'s parameters, callbacks or templates
hands one of them out, so they are no longer public.

- The calendar's changes reach an app through `OnChanging`, `OnChange` and `OnRefused`, as before.
- An event's color is still set by `BitFullCalendarEvent.Color`, an id of `EventColorOptions`; its default is
  `"blue"`, which `BitFullCalendarColorScheme.FallbackColorId` held.
- The occurrences of the recurring events in the shown range are in `BitFullCalendar.State.ExpandedEvents`, and the
  date math of a week or a month is in .NET's own `Calendar`, `CultureInfo` and `ISOWeek`.

### `BitFullCalendar`'s `BitFc*` parts are `_BitFc*` ([#ISSUE](https://github.com/bitfoundation/bitplatform/issues/ISSUE))

The 40 `BitFc*` components are the header, views, dialogs, event blocks and other parts `BitFullCalendar` draws
itself with. Each one runs on the calendar's own state, change notifier and settings, which the calendar cascades to
it (16 of them also on a cascade the library keeps internal), so they cannot be used on their own, and they were public
only because a Razor component cannot be anything else. They now carry the leading underscore of the library's other
parts (`_BitNavBarChild`, `_BitDataGridRow`) and are hidden from IntelliSense: `BitFcX` is `_BitFcX`, for every one of

`BitFcAddEditEventDialog`, `BitFcAgendaEvents`, `BitFcBackgroundEvents`, `BitFcBody`, `BitFcDateNavigator`,
`BitFcDateTimePicker`, `BitFcDayBackgroundLabels`, `BitFcDayCell`, `BitFcDayView`, `BitFcDayViewMultiDayEventsRow`,
`BitFcDraggableEvent`, `BitFcDroppableArea`, `BitFcEventBlock`, `BitFcEventBullet`, `BitFcEventDetailsDialog`,
`BitFcEventListDialog`, `BitFcEventTemplateHost`, `BitFcFilterEvents`, `BitFcHeader`, `BitFcMiniCalendar`,
`BitFcModeTabs`, `BitFcMonthEventBadge`, `BitFcMonthView`, `BitFcNowIndicator`, `BitFcRecurrenceScopeDialog`,
`BitFcRenderGroupedEvents`, `BitFcSettings`, `BitFcTimeColumn`, `BitFcTimelineDayView`, `BitFcTimelineEventBlock`,
`BitFcTimelineLayout`, `BitFcTimelineMonthView`, `BitFcTimelineNowIndicator`, `BitFcTimelineWeekView`, `BitFcToast`,
`BitFcTodayButton`, `BitFcViewTabs`, `BitFcWeekView`, `BitFcWeekViewMultiDayEventsRow` and `BitFcYearView`.

An app that only uses `BitFullCalendar` has nothing to change, and what the calendar renders is unchanged. The
calendar's models, settings, texts and state (`BitFullCalendarEvent`, `BitFullCalendarSettings`,
`BitFullCalendar.State`, ...) keep their names. The day cell's `LastColumn` and `TabStop`, below, are parameters of
`_BitFcDayCell`.

### `BitDataGridRow`, `BitDataGridCell` and `BitDataGridCellEditor` are `_BitDataGridRow`, `_BitDataGridCell` and `_BitDataGridCellEditor` ([#ISSUE](https://github.com/bitfoundation/bitplatform/issues/ISSUE))

These are the row, the cell and the built-in cell editor `BitDataGrid` renders for itself. They take the grid itself
as a parameter and work on its own row, focus and edit state, so they cannot be used on their own, and they were
public only because a Razor component cannot be anything else. They now carry the leading underscore of the library's
other parts (`_BitNavBarChild`, `_BitDropdownItem`) and are hidden from IntelliSense.

| Before | After |
|---|---|
| `BitDataGridRow<TItem>` | `_BitDataGridRow<TItem>` |
| `BitDataGridCell<TItem>` | `_BitDataGridCell<TItem>` |
| `BitDataGridCellEditor<TItem>` | `_BitDataGridCellEditor<TItem>` |

An app that only uses `BitDataGrid` has nothing to change, and what the grid renders is unchanged. A column's own
editor is still written with its `EditTemplate`. `BitDataGridCellEventArgs` and `BitDataGridRowReorderEventArgs`, the
payloads of the grid's callbacks, keep their names.

### `IsStreaming` is `Streaming` on `BitAiCodeBlockView` and `BitAiStreamingMarkdown`, and `BitAiChatMessage`'s `IsLatest` is `Latest` ([#ISSUE](https://github.com/bitfoundation/bitplatform/issues/ISSUE))

A component's own state is spelled without an `Is`, and three parameters of `Bit.BlazorUI.AI` were still spelled with
one:

| Before | After |
|---|---|
| `<BitAiCodeBlockView Code="@code" IsStreaming="streaming" />` | `<BitAiCodeBlockView Code="@code" Streaming="streaming" />` |
| `<BitAiStreamingMarkdown Text="@text" IsStreaming="streaming" />` | `<BitAiStreamingMarkdown Text="@text" Streaming="streaming" />` |
| `<BitAiChatMessage Message="message" IsLatest="false" />` | `<BitAiChatMessage Message="message" Latest="false" />` |

What they do and their defaults (`false`, `false` and `true`) are unchanged. The models keep their `Is`, as the models
of one item do: `BitAiMessage.IsStreaming`, the parts' `IsStreaming` (`BitAiTextPart`, `IBitAiStreamablePart`, ...)
and the render contexts' (`BitAiCodeBlockContext.IsStreaming`) are as they were, so
`<BitAiStreamingMarkdown Text="@part.Text" Streaming="@part.IsStreaming" />` is the new spelling of the usual binding.

An old name left on a tag still builds and is ignored: a streaming block is highlighted and a streaming reply drawn
without its caret as if they were complete, and an older `BitAiChatMessage` marked `IsLatest="false"` offers
regeneration and follow-ups again. Search for both names when upgrading.

### `BitFcDayCell`'s `IsLastColumn` and `IsRovingCell` are `LastColumn` and `TabStop` ([#ISSUE](https://github.com/bitfoundation/bitplatform/issues/ISSUE))

`BitFcDayCell` is the day cell `BitFullCalendar`'s month view renders for itself, public only because Razor needs it to
be. A component's own setting is spelled without an `Is`: `IsLastColumn` drops its `Is`, and `IsRovingCell`, set on
the one cell that holds the month grid's roving tab stop, is named for what it does:

| Before | After |
|---|---|
| `<BitFcDayCell IsLastColumn="@last" />` | `<BitFcDayCell LastColumn="@last" />` |
| `<BitFcDayCell IsRovingCell="@roving" />` | `<BitFcDayCell TabStop="@roving" />` |

`BitFullCalendar` sets both itself, so an app that only uses `BitFullCalendar` has nothing to change. What the calendar
renders is unchanged.

### `BitNumberField`'s `IsInputReadOnly` is `InputReadOnly` ([#ISSUE](https://github.com/bitfoundation/bitplatform/issues/ISSUE))

A component's own setting is spelled without an `Is`, and the number field's switch that stops the typing but
leaves the stepping was spelled `IsInputReadOnly`. It drops the `Is` and keeps the `Input` the field's `HideInput` and
`InputMode` start with, with its counterpart on `BitNumberFieldParams`:

| Before | After |
|---|---|
| `<BitNumberField IsInputReadOnly />` | `<BitNumberField InputReadOnly />` |
| `new BitNumberFieldParams { IsInputReadOnly = true }` | `new BitNumberFieldParams { InputReadOnly = true }` |

What it does and its default (`false`) are unchanged. An `IsInputReadOnly` left on a field still builds and is
ignored, so the field can be typed into again; search for the name when upgrading.

### `IsMonthPickerVisible` is `ShowMonthPicker` on `BitDatePicker` and `BitDateRangePicker` ([#ISSUE](https://github.com/bitfoundation/bitplatform/issues/ISSUE))

A component's own setting is spelled without an `Is`, and the switch that shows or hides a part of a component is
spelled `Show...` (`ShowGoToToday`, `ShowTimePicker`, `ShowMonthPickerAsOverlay`). The two pickers' month picker
switch was spelled `IsMonthPickerVisible`; it takes the name `BitCalendar` already gives the same setting, with its
counterpart on `BitDatePickerParams` and `BitDateRangePickerParams`:

| Before | After |
|---|---|
| `<BitDatePicker IsMonthPickerVisible="false" />` | `<BitDatePicker ShowMonthPicker="false" />` |
| `<BitDateRangePicker IsMonthPickerVisible="false" />` | `<BitDateRangePicker ShowMonthPicker="false" />` |
| `new BitDatePickerParams { IsMonthPickerVisible = false }` | `new BitDatePickerParams { ShowMonthPicker = false }` |
| `new BitDateRangePickerParams { IsMonthPickerVisible = false }` | `new BitDateRangePickerParams { ShowMonthPicker = false }` |

What it does and its default (`true`) are unchanged. An `IsMonthPickerVisible="false"` left on a picker still builds
and is ignored, so the month picker shows again; search for the name when upgrading.

### `BitDialog`'s `IsDraggable` is `Draggable`, and its `IsOkButtonEnabled` and `IsCancelButtonEnabled` are `OkButtonDisabled` and `CancelButtonDisabled` ([#ISSUE](https://github.com/bitfoundation/bitplatform/issues/ISSUE))

A component's own setting is spelled without an `Is` (`Disabled`, `Blocking`, `Alert`), and three of the dialog's
were still spelled with one. `IsDraggable` is renamed, with its counterpart on `BitDialogParams`; `Draggable` is the
name `BitModal` already gives the same setting. The two button flags turn around to say what they do, the way
`Disabled` does: they are off by default and disable their button when set, so **the value you pass is inverted**:

| Before | After |
|---|---|
| `<BitDialog IsDraggable />` | `<BitDialog Draggable />` |
| `<BitDialog IsOkButtonEnabled="agreed" />` | `<BitDialog OkButtonDisabled="agreed is false" />` |
| `<BitDialog IsCancelButtonEnabled="false" />` | `<BitDialog CancelButtonDisabled />` |
| `new BitDialogParams { IsDraggable = true }` | `new BitDialogParams { Draggable = true }` |

An `IsOkButtonEnabled` or `IsCancelButtonEnabled` left on a `BitDialog` still builds and is ignored, so the button it
was disabling is enabled again; search for both names when upgrading. An HTML `draggable` attribute written on a
`BitDialog` now sets `Draggable`, as it already does on `BitModal`, instead of being rendered on the dialog's element.

### `IsAlert` is `Alert` on `BitDialog`, `BitModal` and `BitPanel` ([#ISSUE](https://github.com/bitfoundation/bitplatform/issues/ISSUE))

A component's own setting is spelled without an `Is` (`Disabled`, `Blocking`, `Modeless`), and the flag that makes
the three surfaces an `alertdialog` was still spelled with one. The `[Parameter]` is renamed on the three components,
with its counterparts on `BitModalParams` and `BitPanelParams` and on the option classes their services take,
`BitModalParameters` and `BitPanelParameters`:

| Before | After |
|---|---|
| `<BitDialog IsAlert="true" />` | `<BitDialog Alert="true" />` |
| `<BitModal IsAlert="false" />` | `<BitModal Alert="false" />` |
| `<BitPanel IsAlert />` | `<BitPanel Alert />` |
| `new BitModalParameters { IsAlert = true }` | `new BitModalParameters { Alert = true }` |
| `new BitPanelParams { IsAlert = true }` | `new BitPanelParams { Alert = true }` |

The role each of them renders is unchanged (`alertdialog` or `dialog`).

### `BitMediaQuery`'s `IsMatched` is `Matched`, and its `Matched` and `NotMatched` are `MatchedTemplate` and `NotMatchedTemplate` ([#ISSUE](https://github.com/bitfoundation/bitplatform/issues/ISSUE))

A component's own state is spelled without an `Is` (`Disabled`, `Checked`, `Expanded`), but the media query's
`Matched` was already taken by the content it renders while the query matches. The two pieces of content take the
`...Template` name, which frees `Matched` for the state; the state's uncontrolled default was already `DefaultMatched`:

| Before | After |
|---|---|
| `<BitMediaQuery @bind-IsMatched="isMd" />` | `<BitMediaQuery @bind-Matched="isMd" />` |
| `<BitMediaQuery IsMatchedChanged="OnMatchedChanged" />` | `<BitMediaQuery MatchedChanged="OnMatchedChanged" />` |
| `<Matched>wide</Matched>` | `<MatchedTemplate>wide</MatchedTemplate>` |
| `<NotMatched>narrow</NotMatched>` | `<NotMatchedTemplate>narrow</NotMatchedTemplate>` |

Code that still uses the old names builds: a `<Matched>` or `<NotMatched>` tag left inside a `BitMediaQuery` only
draws the warning RZ10012 ("Found markup element with unexpected name") and renders as an unknown HTML element, so
the content of both states shows at once. Search for the warning after upgrading. What the media query renders with
the new names is unchanged, and so are `ChildContent`, `Template`, `DefaultMatched` and `OnChange`.

### `BitAccordion`'s `IsExpanded` is `Expanded` ([#ISSUE](https://github.com/bitfoundation/bitplatform/issues/ISSUE))

A component's own state is spelled without an `Is` (`Disabled`, `Checked`, `Shown`), and the accordion's expanded
state was still spelled with one. The `[Parameter]` is renamed with its two-way binding and its uncontrolled default:

| Before | After |
|---|---|
| `<BitAccordion IsExpanded="open" />` | `<BitAccordion Expanded="open" />` |
| `<BitAccordion @bind-IsExpanded="open" />` | `<BitAccordion @bind-Expanded="open" />` |
| `<BitAccordion IsExpandedChanged="OnExpandedChanged" />` | `<BitAccordion ExpandedChanged="OnExpandedChanged" />` |
| `<BitAccordion DefaultIsExpanded />` | `<BitAccordion DefaultExpanded />` |

What the accordion renders is unchanged (`bit-acd-exp`, `aria-expanded`), and so are its `Expand`, `Collapse` and
`Toggle` methods and its `OnChange`, `OnExpand`, `OnCollapse` and `OnToggling` callbacks. The models of one item keep
their `Is` (`BitAccordionListItem.IsExpanded`, `BitNavItem.IsExpanded` and the like): the flag of one item of a parent
is spelled with one.

### `BitTooltip`'s `IsShown` is `Shown` ([#ISSUE](https://github.com/bitfoundation/bitplatform/issues/ISSUE))

A component's own state is spelled without an `Is` (`Disabled`, `Checked`, `Toggled`), and the tooltip's shown state
was still spelled with one. The `[Parameter]` is renamed with its two-way binding and its uncontrolled default:

| Before | After |
|---|---|
| `<BitTooltip IsShown="visible" />` | `<BitTooltip Shown="visible" />` |
| `<BitTooltip @bind-IsShown="visible" />` | `<BitTooltip @bind-Shown="visible" />` |
| `<BitTooltip IsShownChanged="OnShownChanged" />` | `<BitTooltip ShownChanged="OnShownChanged" />` |
| `<BitTooltip DefaultIsShown="true" />` | `<BitTooltip DefaultShown="true" />` |

What the tooltip renders is unchanged (`bit-ttp-vis`), and so are its `Show`, `Hide` and `Toggle` methods and its
`OnShow`, `OnHide` and `OnToggle` events.

### `IsToggled` is `Toggled` on `BitMenuButton` and `BitNavPanel` ([#ISSUE](https://github.com/bitfoundation/bitplatform/issues/ISSUE))

A component's own state is spelled without an `Is` (`Disabled`, `Loading`, `Checked`), and the toggled state of the
split menu button's header and of the nav panel's rail were still spelled with one. Each `[Parameter]` is renamed
with its two-way binding, and on the menu button with its uncontrolled default and its `BitMenuButtonParams`
counterpart:

| Before | After |
|---|---|
| `<BitMenuButton Split Toggle IsToggled="bold" />` | `<BitMenuButton Split Toggle Toggled="bold" />` |
| `<BitMenuButton Split Toggle @bind-IsToggled="bold" />` | `<BitMenuButton Split Toggle @bind-Toggled="bold" />` |
| `<BitMenuButton Split Toggle DefaultIsToggled="true" />` | `<BitMenuButton Split Toggle DefaultToggled="true" />` |
| `new BitMenuButtonParams { DefaultIsToggled = true }` | `new BitMenuButtonParams { DefaultToggled = true }` |
| `<BitNavPanel @bind-IsToggled="rail" />` | `<BitNavPanel @bind-Toggled="rail" />` |
| `<BitNavPanel IsToggledChanged="OnRailChanged" />` | `<BitNavPanel ToggledChanged="OnRailChanged" />` |

What the two render is unchanged (`bit-mnb-tgl`, `bit-npn-tgl`, the `Toggled` class-style part). `OnToggleChange` and
`ToggledWidth` keep their names, and so do the button group's items (`BitButtonGroupItem.IsToggled`,
`BitButtonGroupOption.IsToggled`): the flag of one item of a parent is spelled with an `Is`.

### `BitToggleButton`'s `IsChecked` is `Checked` ([#ISSUE](https://github.com/bitfoundation/bitplatform/issues/ISSUE))

A component's own state is spelled without an `Is` (`Disabled`, `Vertical`, `Loading`), and the toggle button's
checked state was the one flag of the buttons still spelled with one. The `[Parameter]`, its two-way binding and its
uncontrolled default are renamed together, and so is `BitToggleButtonParams.DefaultIsChecked`:

| Before | After |
|---|---|
| `<BitToggleButton IsChecked="on" />` | `<BitToggleButton Checked="on" />` |
| `<BitToggleButton @bind-IsChecked="on" />` | `<BitToggleButton @bind-Checked="on" />` |
| `<BitToggleButton IsCheckedChanged="OnCheckedChanged" />` | `<BitToggleButton CheckedChanged="OnCheckedChanged" />` |
| `<BitToggleButton DefaultIsChecked="true" />` | `<BitToggleButton DefaultChecked="true" />` |
| `new BitToggleButtonParams { DefaultIsChecked = true }` | `new BitToggleButtonParams { DefaultChecked = true }` |

What the toggle button renders is unchanged (`bit-tgb-chk`, `aria-pressed`, `aria-checked`). The menu button's items
keep their `Is` (`BitMenuButtonItem.IsChecked`, `BitMenuButtonOption.IsChecked`): the flag of one item of a parent is
spelled with one.

### `IsLoading` is `Loading` on every component ([#ISSUE](https://github.com/bitfoundation/bitplatform/issues/ISSUE))

The loading state had two names: `Loading` on `BitCard`, `BitCheckbox`, `BitDataGrid`, `BitBasicList`,
`BitNumberField`, `BitSearchBox`, `BitTextField` and `BitToggle`, and `IsLoading` on eleven others. A component's own
state is spelled without an `Is`, so those eleven now say `Loading` too: `BitActionButton`, `BitButton`,
`BitMenuButton`, `BitToggleButton`, `BitDropdown`, `BitOtpInput`, `BitTagsInput`, `BitDropMenu`, `BitChart`,
`BitFullCalendar` and `BitFcBody`. Their `*Params` counterparts are renamed with them, and on the four buttons the
two-way binding follows the value (`IsLoadingChanged` is `LoadingChanged`):

| Before | After |
|---|---|
| `<BitButton IsLoading="saving" />` | `<BitButton Loading="saving" />` |
| `<BitButton @bind-IsLoading="saving" AutoLoading />` | `<BitButton @bind-Loading="saving" AutoLoading />` |
| `<BitButton IsLoadingChanged="OnLoadingChanged" />` | `<BitButton LoadingChanged="OnLoadingChanged" />` |
| `new BitDropdownParams { IsLoading = true }` | `new BitDropdownParams { Loading = true }` |

What the components render is unchanged. The models of one item keep their `Is` (`BitButtonGroupItem.IsLoading`,
`BitButtonGroupOption.IsLoading`, `BitSnackBarItem.IsLoading`), and so do the read-only state that a reference exposes
(`BitInfiniteScrolling.IsLoading`, `BitAiReadAloud.IsLoading`) and `BitSearchBoxAnnouncementArgs.IsLoading`: none
of them is a parameter of a component.

### `BitSlider`'s `IsRanged` and `IsOriginFromZero` are `Ranged` and `OriginFromZero` ([#ISSUE](https://github.com/bitfoundation/bitplatform/issues/ISSUE))

The slider's last two flags spelled with an `Is` lose it, like its `Vertical` before them (a component's own state is
spelled without one). The `[Parameter]`s and their `BitSliderParams` counterparts are renamed:

| Before | After |
|---|---|
| `<BitSlider IsRanged />` | `<BitSlider Ranged />` |
| `<BitSlider IsOriginFromZero />` | `<BitSlider OriginFromZero />` |
| `new BitSliderParams { IsRanged = true, IsOriginFromZero = true }` | `new BitSliderParams { Ranged = true, OriginFromZero = true }` |

What the slider renders is unchanged (`bit-sld-rgd`, the `OriginFromZero` class-style part of the zero tick).

### `BitSlider`'s `IsVertical` is `Vertical` ([#ISSUE](https://github.com/bitfoundation/bitplatform/issues/ISSUE))

A component's own state is spelled without an `Is` (`Disabled`, `Vertical`, `Loading`), and the eleven other
components that stand upright already call it `Vertical`; `BitSlider` was the one `IsVertical`. The `[Parameter]` and
its `BitSliderParams` counterpart are renamed:

| Before | After |
|---|---|
| `<BitSlider IsVertical />` | `<BitSlider Vertical />` |
| `new BitSliderParams { IsVertical = true }` | `new BitSliderParams { Vertical = true }` |

What the slider renders is unchanged (`bit-sld-vrt`, `aria-orientation="vertical"`).

### A grouped `BitDataGrid` with `Virtualize` is virtualized ([#ISSUE](https://github.com/bitfoundation/bitplatform/issues/ISSUE))

`Virtualize` used to be turned off while the rows were grouped, so every row of every open group was in the DOM: 10,000
grouped rows took 130,000 elements and seconds to render. A grouped view is now virtualized like a flat one, as one
list of group rows and data rows, which changes what a grouped grid with `Virtualize` renders:

- **Only a window of the rows is in the DOM**, with the spacers `Virtualize` keeps around it. A script or a test that
  read every row of a grouped grid off the page reads the rows in view; scroll a row into view first, or call
  `RevealItemAsync`, which scrolls to its place.
- **A group row is exactly `RowHeight` tall**, like every other row of a virtualized grid, and keeps its toggle, title,
  count and aggregates on one line: a title or aggregates that used to wrap end in an ellipsis. A group row carries
  the class `bit-dtg-group-row-fix` there.
- **The body has no `rowgroup` role**, as the body of a flat virtualized grid has none: the spacers sit among its rows.

A grouped grid without `Virtualize` renders as it did.

### Three Extras surfaces stack on the layer scale rather than above it ([#ISSUE](https://github.com/bitfoundation/bitplatform/issues/ISSUE))

Three surfaces of `Bit.BlazorUI.Extras` were stacked with a literal z-index far above the library's layer scale (the
`--bit-zin-*` tokens, 1000 to 1400 by default), so moving the scale with `BitThemeZIndices` left them where they were.
They now read the scale:

| Surface | Before | After |
|---|---|---|
| The bars over the device's insets of `BitAppShell` | `999999` | one above the snackbar's layer, `calc(var(--bit-zin-snackbar) + 1)` (1401 by default) |
| The pointer catcher of a `BitDataGrid` column resize | `9999` | one above the snackbar's layer, `calc(var(--bit-zin-snackbar) + 1)` (1401 by default) |
| The tooltip of `BitResourceTimeline` | `2147483647` | the callout layer, `var(--bit-zin-callout)` (1300 by default), like `BitTooltip` |

The inset bars and the resize catcher still sit above everything the library renders; the tooltip now shares its
layer with every other tooltip and popup. An element of an app stacked between the old and the new value (a z-index
of 2000, say) now paints over them: give it a value under the scale, or move the scale above it with
`BitThemeZIndices`.

### Every component has a root class of its own ([#15137](https://github.com/bitfoundation/bitplatform/issues/15137))

Two components that shared a root class shared every rule written for it, so each restyled the other wherever both
were on a page: a `BitNavPanel` lost its width and the top of its list to the `BitStepper` rules that matched the
`BitSwipeTrap` inside it. The newer component of each pair - or the Legacy twin, which keeps its own prefix beside the
component it predates - takes a class prefix of its own; no public API is renamed, but an app's stylesheets, scripts
and tests written against the old classes move to the new ones:

| Component | Before | After |
|---|---|---|
| `BitStepper` | `bit-stp`, `bit-stp-*` (shared with `BitSwipeTrap`) | `bit-str`, `bit-str-*`, and the `data-bit-str-opt` attribute |
| `BitMarkdownEditorLegacy` | `bit-mde`, `bit-mde-txa` (shared with `BitMarkdownEditor`) | `bit-mel`, `bit-mel-txa` |
| `BitMarkdownViewerLegacy` | `bit-mdv bit-mdv-lgc` (shared with `BitMarkdownViewer`) | `bit-mvl` |
| `BitRichTextEditorLegacy` | `bit-rte bit-rte-lgc`, `bit-rte-tlb`, `bit-rte-edt`, `bit-rte-rvs` (shared with `BitRichTextEditor`) | `bit-rel`, `bit-rel-tlb`, `bit-rel-edt`, `bit-rel-rvs` |
| The popups of `BitCallout`, `BitDropMenu`, `BitMenuButton` and `BitSearchBox` | `bit-cal-ent` for the frame their entry starts from (under `BitCalendar`'s prefix) | `bit--entry` |

The Legacy rules also weigh less than they did: `.bit-mdv.bit-mdv-lgc` (two classes) is now `.bit-mvl` (one), and
`.bit-rte.bit-rte-lgc ...` is now `.bit-rel ...`. A rule of an app with a single class, on a `BitMarkdownViewerLegacy`
or `BitRichTextEditorLegacy` or inside one, that used to lose to the component's rule now ties with it, and wins
when the app's stylesheet loads after the Legacy bundle (`.my-viewer { width: 50% }` on a `BitMarkdownViewerLegacy`
now applies). Remove or narrow such a rule where the component's own look is the one wanted.
### What axe-core found inside the components is fixed, and the markup it changed ([#14891](https://github.com/bitfoundation/bitplatform/issues/14891))

No public API is renamed or removed, but an app's stylesheets, scripts and tests written against the markup below
see a difference:

| Component | Before | After |
|---|---|---|
| `BitSwiper` | The root was the tab stop (`tabindex`, `TabIndex`, the focus ring) | The box the items scroll in (`.bit-swp-cnt`, `Classes.Container`) is: `TabIndex` lands there, and `NoKeyboard` / `Disabled` give it `tabindex="-1"`. The root keeps its region role and its keyboard handling |
| `BitInfiniteScrolling` | No tab index unless `TabIndex` was set | A list whose own content overflows it is given `tabindex="0"` by its script, and loses it once the content fits again - unless `TabIndex` or a plain `tabindex` attribute says otherwise (not in `Feed` mode, nor with a `ScrollerSelector`). A list of no height, which the page scrolls, gets none |
| `BitPhoneInput` | The country selector was named `Country: United States` | It ends with the dial code it shows: `Country: United States, +1` (unless `NoDialCode`); a `DropdownTemplate` makes it `aria-labelledby` the country (`Country: Portugal`, visually hidden) and the template's own content |
| `BitCalendar`, `BitDatePicker`, `BitDateRangePicker` | A month cell had `aria-label="January"` | It is named by the text it shows (`Jan`, or what a `MonthCellTemplate` shows), the full month staying its `title` |
| `BitCalendar`, `BitDatePicker`, `BitDateRangePicker` | The corner above the week numbers was empty | It shows `#`, still named by `WeekNumbersHeaderTitle` |
| `BitCalendar`, `BitDatePicker`, `BitDateRangePicker` | The days grid had `aria-label` | It is `aria-labelledby` the month title above it, when that title is not the month picker's toggle; the pickers' grid is also `aria-disabled="true"` while disabled, as the calendar's already was |
| `BitRating` | A read-only rating carried its value in an `<input type="number">` | In an `<input type="hidden">` |
| The callouts (`BitDropdown`, `BitDatePicker`, `BitMenuButton`, every popup moved to the body) | The copies of the ancestors a popup leaves behind kept the tag of a `main`, `dt`, `dd` or `caption` | They are `div`s, since none of those tags permits the `role="none"` a copy takes to stay out of the accessibility tree: a page selector naming one of them as an ancestor (`main .menu`, `dd > .x`) no longer reaches the popup - one naming a class of that ancestor still does |
| `BitMarkdownEditor` | The status bar was a plain `div` | It is a `role="group"`, `aria-disabled="true"` while the editor is disabled |
| `BitText`, `BitTextShimmer` | A disabled one carried `bit-dis` only | It writes `aria-disabled="true"` too, whatever its tag |
| `BitSwiper` | A disabled swiper's box still scrolled under a touch, a trackpad or a wheel | It stops scrolling (`overflow: hidden`) while disabled |
| `BitFullCalendar` | A week number link was named `Go to week 27`, a week view column header `Go to Monday, January 5, 2026` | Each is named by the text it shows first: `W27, Go to week 27`, `Mon 5, Go to Monday, January 5, 2026` (the link's text now has a space between the day and its number, and a day or week view event block one between its title and its time) |
| `BitFullCalendar` | An event drawn by a `MonthEventTemplate`, `WeekEventTemplate`, `DayEventTemplate` or `TimelineEventTemplate` was named `Planning, 09:00 - 10:00, 7/16/2025`, the template's content sitting straight in the badge or block | The event carries an `id` and is `aria-labelledby` itself (its own content, the template's) and then a `hidden` span of those details: `Pin: Planning Planning, 09:00 - 10:00, 7/16/2025` |
| `BitCalendar` | A `Required` calendar's days grid had `aria-required="true"` | The grid takes no `aria-required`; it is `aria-describedby` a `hidden` span reading `BitStrings.Current.Required` ("Required") instead, except while the calendar is disabled or read-only |
| `BitFullCalendar` | A month badge of a timed event spanning days was named `Title, 7/16/2025 22:00 - 7/17/2025 23:59` (`d` dates, an end at midnight read as 23:59 of the day before) | It is named the way the other views name it: `Title, Jul 16, 2025 22:00 - Jul 18, 2025 00:00`; a badge of a single day keeps `Title, 09:00 - 10:00, 7/16/2025` |

A test that located a month cell by the name `January`, a swiper by focusing its root, a phone selector, a FullCalendar
nav link or a templated FullCalendar event by its old name moves to the new one, as does one reading `aria-required`
off the calendar's grid (it reads its accessible description instead).

### The empty and no-results slots have one name each ([#15029](https://github.com/bitfoundation/bitplatform/issues/15029))

What a component shows when it has nothing to show was spelled five ways. It now has two names, one per meaning:
`EmptyTemplate` / `EmptyText` (and the `Empty` class-style part) for a component with **no items at all**, and
`NoResultsTemplate` / `NoResultsText` (and the `NoResults` part) for a search or filter that **matched none** of the
items it has. The outliers are renamed to them; each row applies to the `[Parameter]` and to its `BitXxxParams`
counterpart:

| Component | Before | After |
|---|---|---|
| `BitBasicList` | `EmptyContent` | `EmptyTemplate` |
| `BitAccordionList` | `EmptyContent` | `EmptyTemplate` |
| `BitChart` | `NoDataTemplate`, `NoDataText`, `BitChartClassStyles.NoData` | `EmptyTemplate`, `EmptyText`, `Empty` |
| `BitInfiniteScrolling` | `EmptyMessage` | `EmptyText` |
| `BitDropdown` | `BitDropdownClassStyles.EmptyContent` | `Empty` |
| `BitNavPanel` | `EmptyListTemplate`, `EmptyListMessage`, `BitNavPanelClassStyles.EmptyListMessage` | `NoResultsTemplate`, `NoResultsText`, `NoResults` |
| `BitCountryPicker`, `BitPhoneInput`, `BitTimeZonePicker` | `NoResultsMessage` | `NoResultsText` |

`BitNavPanel`'s are no-results names, not empty ones: its slot was always the message of a search that matched no item.

**Search the markup for the old names**: an old name written as an attribute (`NoDataText="…"`) still compiles,
without a warning, and is rendered as an attribute of the root rather than applied, so the component silently falls
back to its default content. An old template written as a child element fails to compile in a `BitBasicList`
(`RZ9996`), but in a `BitAccordionList`, which takes child content, it compiles with only a `RZ10012` warning and is
taken for markup of that content. Leave `EmptyContent` alone on the framework's own `Virtualize`, which is not one of
these.

### Every empty list and fruitless search says so, in the same words ([#15032](https://github.com/bitfoundation/bitplatform/issues/15032))

What a component shows when it has nothing to show now works the same way on all of them: the template wins, then
the text, and with neither the component says the default of `BitStrings.Current` - `NoItemsFound` ("No items
found") for no items at all and `NoResultsFound` ("No results found") for a search or filter that matched none.
Translate them once through a `BitStrings` subclass (`AddBitBlazorUIServices(o => o.Strings = …)`) instead of on
every component.

**Components that showed nothing now show the default.** Pass an `EmptyTemplate` that renders nothing to keep the
old look:

| Component | Before | Now |
|---|---|---|
| `BitBasicList`, `BitAccordionList`, `BitVirtualize` | an empty list without an `EmptyTemplate` rendered nothing | renders `EmptyText` (new), else "No items found", in a part of its own (`bit-bsl-emp`, `bit-acl-emp`, `bit-vir-emp`) styled through the `Empty` class-style part (new on the first two); `BitBasicList` and `BitAccordionList` also read the new `--bit-BasicList-empty-*` / `--bit-AccordionList-empty-*` variables |
| `BitSearchBox` | a search that found no suggestion kept the callout closed unless `NoResultsText` or `NoResultsTemplate` was given | opens the callout and says "No results found" (and announces it) |

**The default words changed** where a component had words of its own:

| Component | Before | Now |
|---|---|---|
| `BitChart.EmptyText` | "No data to display" | "No items found" |
| `BitInfiniteScrolling.EmptyText` | "There is no item" | "No items found" |
| `BitNotificationCenter.EmptyText` | "No notifications" | "No items found" |
| `BitDataGridStrings.EmptyText` | "No records to display." | "No items found" |
| `BitDataGridStrings.NoMatchesText` | "No records match the current filters." | "No results found" |
| `BitNavPanel.NoResultsText` | "Nothing found!" | "No results found" |
| `BitSearchBox`'s announcement of a fruitless search | "No suggestion found." | "No results found" |

`BitChart.EmptyText` and `BitInfiniteScrolling.EmptyText` are `null` by default now, as every other `EmptyText` is,
instead of holding their English text: code that reads them gets `null` until a text is set. The two texts of
`BitDataGridStrings` above read `BitStrings.Current` each time they are shown until a text of their own is set.

**`BitDropdown` keeps its two states apart.** A search that matches none of the items renders `NoResultsTemplate`,
else `NoResultsText`, else "No results found", in its own `bit-drp-nor` element styled through the new
`BitDropdownClassStyles.NoResults` part. `EmptyTemplate` and `EmptyText` are only for a dropdown with no items at
all, searched or not; before, they were shown for a fruitless search too when no `NoResultsText` was given. Move
a no-results message written in `EmptyText` or `EmptyTemplate` to `NoResultsText` or `NoResultsTemplate`.

**CSS names:**

| Before | After |
|---|---|
| `.bit-cht-nodata` | `.bit-cht-emp` |
| `.bit-srb-nrs` | `.bit-srb-nor` |
| `--bit-Chart-no-data-color` | `--bit-Chart-empty-color` |

`BitNotificationCenter` also takes an `EmptyTemplate` now, which wins over its `EmptyText` and cascades through
`BitNotificationCenterParams`.
### `BitAiEmptyState` is a `BitEmptyState` and takes its names ([#ISSUE](https://github.com/bitfoundation/bitplatform/issues/ISSUE))

The empty state of a conversation is now drawn by the core `BitEmptyState`, with the words of a conversation, a sparkle
for its icon and the suggestions for its actions. It takes the names of the core one, with no old name kept beside them:

| Before | After |
|---|---|
| `BitAiEmptyState.Body` (and `BitAiEmptyStateParams.Body`) | `Description` |
| `BitAiEmptyState.ChildContent` | `DescriptionTemplate` |
| `BitAiEmptyStateClassStyles.Body` | `Description` |
| `BitAiChat.EmptyBody` (and `BitAiChatParams.EmptyBody`) | `EmptyDescription` |
| `BitAiStrings.EmptyBody` | `EmptyDescription` |
| `--bit-AiEmptyState-color` | `--bit-AiEmptyState-description-color` |

Markup written as the child content of a `BitAiEmptyState` no longer compiles (`RZ9996`): wrap it in
`<DescriptionTemplate>`. A `Body="…"` or `EmptyBody="…"` attribute still compiles, without a warning, and lands on the
root as an HTML attribute, so the line falls back to the string table: search the markup for them. A `BitAiStrings`
subclass that overrides `EmptyBody` fails to compile until it overrides `EmptyDescription`.

**The markup changed.** The root keeps its `bit-aiems` class, and a `BitEmptyState` inside it holds the parts:

| Before | After |
|---|---|
| `.bit-aiems-ico` (a `BitIcon`, `.bit-ico`) | `.bit-ems-ico` (an `<i>`, or a `<div>` holding the `IconTemplate`) |
| `.bit-aiems-ttl` | `.bit-ems-ttl` |
| `.bit-aiems-bdy` | `.bit-ems-dsc` |
| `.bit-aiems-sgs` | `.bit-ems-con` |

The layout (gap, padding, centering) is on the inner `.bit-ems`, not on the root; the `--bit-AiEmptyState-*` variables
still restyle it, and the line now takes its color and size from `--bit-AiEmptyState-description-color` and the new
`--bit-AiEmptyState-description-font-size` (default `--bit-tpg-fs-md`) rather than from the color of the root. The
`Classes` and `Styles` parts reach the same elements as before.

It also gains the `TitleTemplate` and `HeadingLevel` of the core one.
### `BitNavPanel` renders the content of its drawer the first time it opens ([#14866](https://github.com/bitfoundation/bitplatform/issues/14866))

Below its `DrawerBreakpoint` the panel is an off-canvas drawer, and the content of a drawer that has never been opened
(the header, the search box, the `BitNav` and the footer) is now left out until it first opens. It keeps the content from
then on. Leaving it out takes knowing the shape of the panel before its first render, which only a WebAssembly app can ask
the browser synchronously (from the start with the bundled scripts, once the media query script is loaded with the lazy
ones): on Server, Hybrid and the first page of a lazy-scripts app the content is rendered as before. A prerender and a
static SSR page still render the content, so the links stay in the HTML. On a wide screen the panel is a column and
renders as before.

What reads the nav still finds it: an app listening to the selection the automatic `NavMode` takes from the URL
(`SelectedItemChanged`, `@bind-SelectedItem`, `OnSelectItem`) gets the content at once, and the methods that act on the
nav (`SelectItem`, `ExpandItem`, `CollapseItem`, `ToggleItem`, `ExpandAll`, `CollapseAll`, `FocusItem`,
`IsItemExpanded`) render it as they are called. **An app that reads something else of the nav before the drawer has been
opened**, such as a template's side effects, sets `NoLazyDrawer` (or `BitNavPanelParams.NoLazyDrawer`) to `true` to
render the content at once, as before.

`BitMediaQuery` asks the browser the same way before its own first render: in a WebAssembly app whose script is in the
page it renders the matching content right away, and `DefaultMatched` only applies where the browser cannot answer yet.

### `BitCountries`' countries and `All` are properties ([#14867](https://github.com/bitfoundation/bitplatform/issues/14867))

Every country of `BitCountries` (`BitCountries.UnitedStates`, ...) and `BitCountries.All` were `static readonly` fields and
are now static properties of the same names and types, handing out the same instances. The fields made naming a single
country (a `DefaultCountry` set up as a WebAssembly app starts) run a static constructor creating all of them, one very
large method the interpreter has to transform before it runs; the properties build the table the first time any of it
is read.

Code reading them compiles unchanged. **A library or app compiled against an earlier version** is recompiled, since the
fields it loads are gone (`MissingFieldException`). **Code passing one by `ref` or `out`**, or reading the fields
through reflection (`typeof(BitCountries).GetFields()`), reads it into a local or uses `GetProperties()` instead.

### Seekable PDF sources defer forms and tagged structure ([#13702](https://github.com/bitfoundation/bitplatform/issues/13702))

For a `BitPdfViewer` loaded with `BitPdfSource.FromStreamFactory`, `FormFields` and `StructureTree` now return empty
collections until `LoadDocumentDetailsAsync()` completes. **An app that reads them from `OnDocumentLoaded`** awaits
that method before using them. This avoids reading the whole document when opening a seekable stream. Buffered
sources, including the snapshot produced by `FromStreamAsync`, keep their eager behavior.

### The packages target .NET 10 and .NET 11 only

The packages no longer ship `net8.0` and `net9.0` builds. **An app on .NET 8 or .NET 9** moves to .NET 10 or later
before it updates, or stays on 10.x of the packages.

### `BitCarousel`'s go-left and go-right buttons are its next and previous buttons ([#14560](https://github.com/bitfoundation/bitplatform/issues/14560))

The buttons were named after the way the slides move, not the edge they sit at or what they do: the go-left button sat
at the right edge and went to the next slide of a left-to-right carousel, but to the previous one of a right-to-left
carousel. They are now the next and the previous button, each keeping its label, its icon and its parts in either
direction, while the direction moves it to the other edge (the next button sits at the left edge of a right-to-left
carousel). Each row applies to the `[Parameter]` and to its `BitCarouselParams` counterpart:

| Before | After |
|---|---|
| `GoLeftAriaLabel`, `GoLeftIcon`, `GoLeftIconName` | `NextAriaLabel`, `NextIcon`, `NextIconName` |
| `GoRightAriaLabel`, `GoRightIcon`, `GoRightIconName` | `PrevAriaLabel`, `PrevIcon`, `PrevIconName` |
| `BitCarouselClassStyles.GoLeftButton`, `GoLeftButtonIcon` | `NextButton`, `NextButtonIcon` |
| `BitCarouselClassStyles.GoRightButton`, `GoRightButtonIcon` | `PrevButton`, `PrevButtonIcon` |
| the `bit-csl-lbt` class (the right edge) | `bit-csl-nbt` (the next button, at either edge) |
| the `bit-csl-rbt` class (the left edge) | `bit-csl-pbt` (the previous button, at either edge) |

**Go-left is next, not previous**: rename by what the button does, never by the word. **An app with a right-to-left
carousel** that set `GoLeft*` was setting the previous button there, so those values go to `Prev*` (and `GoRight*` to
`Next*`). **Search the markup for `GoLeft` and `GoRight`**: an old name written on the component still compiles, and
is rendered as an attribute of its root rather than applied, so the button silently falls back to its default label
and icon. A custom next/prev icon is now given for a left-to-right carousel and mirrored with its button in a
right-to-left one, as the default chevrons are; **an app that picked the glyph for a right-to-left carousel itself**
gives it the left-to-right glyph. **A stylesheet or a test locator** that read the edge off `bit-csl-lbt` /
`bit-csl-rbt` reads the button off the new classes, and the direction off the `bit-csl-rtl` class of the root, which a
carousel laid out right to left carries whether its `Dir` says so or it inherits the direction.

### An error message template is announced in place of the message it hides ([#14563](https://github.com/bitfoundation/bitplatform/issues/14563))

`BitTextField`, `BitSearchBox`, `BitNumberField`, `BitDatePicker`, `BitTimePicker`, `BitDropdown` and `BitToggle`
announce their error message through a live region. Given both an `ErrorMessage` and an `ErrorMessageTemplate`, they
announced the plain `ErrorMessage`, which the template replaces on screen, and given a template alone all but
`BitNumberField` announced nothing, leaving a rejected value sounding accepted. The live region now announces what is
on screen: a template as a bare "Invalid input", or as the text of the new `ErrorMessageAriaLabel` parameter (also in
their `Bit*Params`), which the field is described by on every later focus too. `ErrorMessageAriaLabel` also makes the
forced `Invalid` state announce it. **An app that set the plain message next to a template to have it announced**,
as the docs of `BitToggle` advised, moves that text to `ErrorMessageAriaLabel`:

```razor
@* before: the hidden message was announced *@
<BitToggle Label="Public profile" ErrorMessage="This conflicts with your privacy settings.">
    <ErrorMessageTemplate>This conflicts with your <a href="/privacy">privacy settings</a>.</ErrorMessageTemplate>
</BitToggle>

@* after *@
<BitToggle Label="Public profile" ErrorMessageAriaLabel="This conflicts with your privacy settings.">
    <ErrorMessageTemplate>This conflicts with your <a href="/privacy">privacy settings</a>.</ErrorMessageTemplate>
</BitToggle>
```

### A `BitDropdown` or `BitChoiceGroup` of options of another `TValue` throws ([#14383](https://github.com/bitfoundation/bitplatform/issues/14383))

An option finds its `BitDropdown` or `BitChoiceGroup` through a cascade typed by its own `TValue`, so the options of
another one (the `BitDropdownOption<Guid>` children of a `BitDropdown<BitDropdownOption<Guid>, Guid?>`) never reached it
and the component rendered without a single one of them. It now throws an `InvalidOperationException` naming the type
to use as it initializes, whatever its `NameSelectors`. **An app with such a component** gives its options the
`TValue` of the component: `BitDropdownOption<Guid?>`. The built-in items are not affected: a
`BitDropdownItem<Guid>` in a dropdown of `Guid?` is read as the `BitDropdownItem<Guid?>` it stands for.

### `BitDataGrid` leaves the clicks on a control in a cell to the control ([#14316](https://github.com/bitfoundation/bitplatform/issues/14316))

A click on a control in a cell - a button, a link or a field of a cell's template, an ARIA widget, an element in the
tab sequence, the grid's own checkbox and toggles, anything in a dialog or in a grid rendered in a cell - also reached
the cell and the row, which selected the row, toggled its detail (`ExpandDetailOnRowClick`), opened the cell's editor
on a double-click and raised `OnRowClick`, `OnRowDoubleClick`, `OnCellClick`, `OnCellDoubleClick` and
`OnCellContextMenu` on top of what the control did. The grid now leaves such a click to the control: none of that
happens, and a right-click on the control keeps the browser's own menu where `OnCellContextMenu` suppressed it. The
double-clicks on the grid's own control cells are no longer the row's either. **An app that read the clicked row from
the selection or from one of these events** in the handler of a control of its template (an Edit button reading
`SelectedItems`) takes the item from the template's context instead. **A control whose click should still reach the
row** carries `data-bit-interactive="false"`, and an element of a template the grid does not take for a control (an
icon with an `@onclick`) carries `data-bit-interactive` to keep its clicks from the row.

The drag of a draggable `BitDialog` / `BitModal` goes by the same definition of a control: it no longer starts on an
element marked `data-bit-interactive`, an `a` without an `href`, an element in the tab sequence or an ARIA widget it
did not know (`menuitemcheckbox`, `menuitemradio`, `treeitem`, `searchbox`, a media player's controls), and now does
start on a `label` without a control and on a `summary` that is not the first of a `details` element.

### A `BitDataGrid` none of whose cells takes the focus is a table

The grid role promises the keyboard of the ARIA grid pattern: a cell takes the focus and the arrow keys move it. A
`BitDataGrid` that does not provide that keyboard is now announced as a table: its root is `role="table"` and every
cell that heads nothing is `role="cell"`, with no `aria-multiselectable`. That is a grid without `CellNavigation`,
without `Single` selection or `Cell` editing (which turn it on), that is not a tree. The rest is unchanged: rows,
column and row headers, the counts and
indexes, `aria-sort`, `aria-selected` and the accessible name. No C# API changes. **An app's test that finds such a grid
or its cells by role** (`GetByRole(AriaRole.Grid)`, `[role=grid]`, `[role=gridcell]`) looks for `table` and `cell`
instead, or turns `CellNavigation` on if the grid should be navigable cell by cell.

### An input in an `EditForm` carries the framework's field classes

The framework's inputs (`InputText`, `InputSelect`, ...) carry the classes their `EditContext` gives their field:
`valid` or `invalid`, and `modified` once the field has changed - or the names of the app's `FieldCssClassProvider`
(`EditContext.SetFieldCssClassProvider`) instead. The inputs built on `BitInputBase` now carry them too, on their root
beside `bit-inv`: `BitTextField`, `BitDropdown`, `BitDatePicker` and the rest of the core inputs, and the Extras'
`BitPhoneInput`, `BitCountryPicker`, `BitTimeZonePicker` and `BitMarkdownEditor`, whenever one is bound to a field of a
form and not `NoValidate`. No C# API changes. **An app whose stylesheet styles these classes** - the Blazor templates'
`app.css` has `.invalid { outline: 1px solid red; }` and `.valid.modified:not([type=checkbox]) { outline: 1px solid
#26b050; }` - now draws that around the whole input, its label and its messages included. Scope such a rule to the
native controls (`:is(input, select, textarea).invalid`) to keep it on the framework's inputs, which leaves the bit
inputs to their own invalid look (`bit-inv`), or remove it. **A test that compares the whole `class` attribute** of an
input's root in a form expects the new classes.

## 10.7.0 (first shipped in 10.7.0-pre-01)

### `BitFullCalendarChangeNotifier` passes on whether to show the refusal notice ([#13827](https://github.com/bitfoundation/bitplatform/issues/13827))

`BitFullCalendarChangeNotifier.RefusalReporter` is now an `Action<BitFullCalendarChangeRefusal, bool>`, whose second
argument says whether the calendar shows its own notice for the refusal: a dialog that already shows the reason
inline turns it off. `ReportRefusal` takes it as an optional `showNotice`, `true` by default, so a call to it compiles
as before, and an assembly compiled against the earlier one has to be compiled again. **An app that sets
`RefusalReporter` itself** takes the second argument: `(refusal, showNotice) => ...`.

### A published WebAssembly app gets the scripts and stylesheets of the components it uses ([#13876](https://github.com/bitfoundation/bitplatform/issues/13876))

The packages' bundles (`bit.blazorui.js`, `bit.blazorui.css` and its Fluent variants, the Extras' and the Legacy
package's) are put back together at publish from only the pieces an app can use - the components ILLink kept, the
scripts they call - and the vendored libraries nothing loads (pdf.js, quill, chart.js, marked, Leaflet, OpenLayers, the
flags) are left out of the publish. A standalone Blazor WebAssembly app gets this by default; a build, `dotnet run` and
`dotnet watch` are unchanged. **An app that renders a component the code never names** (by reflection, through a
`DynamicComponent` built from a type name), **uses a component's classes in markup of its own without the component**,
**or calls `BitBlazorUI.*` from JavaScript the publish cannot read** (loaded from a CDN, built outside the app's
projects - the `.js` and `.html` files of those are read) can lose what it needs in production only: name it with
`<BitBlazorUIComponent Include="..." />` or `<BitBlazorUIAsset Include="..." />` in the csproj, or turn the trimming off
with `<BitBlazorUITrimAssets>false</BitBlazorUITrimAssets>`. A Blazor Web App or Blazor Server app is unchanged until it
turns the trimming on - or publishes with `PublishTrimmed`, which turns it on the way it does in a WebAssembly app (a
server hosting a WebAssembly client excepted, whose trimmer knows the server alone).

The packages no longer ship source maps (`.css.map`): they pointed at stylesheet sources the packages do not carry.

### A trimmed app without the modules of the lazy scripts leaves out their map ([#14005](https://github.com/bitfoundation/bitplatform/issues/14005))

Each package's assembly embeds `bit-lazy-scripts.json`, the map the library imports the modules of the lazy scripts by.
A trimmed publish of an app that publishes none of the modules - an app in bundle mode, unless
`BitBlazorUIIncludeScriptModules` is `true` - now leaves it out, since nothing of the app can import them. **An app that
turns the lazy scripts on at runtime** (`BitBlazorUIScripts.UseLazyScripts`, `AddBitBlazorUIServices(o => o.LazyScripts =
true)`) without `BitBlazorUILazyScripts` - one importing the modules from a `ContentPath` elsewhere too - sets
`<BitBlazorUIIncludeScriptModules>true</BitBlazorUIIncludeScriptModules>` in the csproj: without the map, its calls into
the scripts find no module to import.

### The item type of the item-based components keeps its public properties in a trimmed app

`BitDropdown`, `BitChoiceGroup`, `BitButtonGroup`, `BitMenuButton`, `BitNav`, `BitNavBar`, `BitNavPanel`,
`BitBreadcrumb`, `BitTimeline`, `BitAccordionList` and `BitDataGrid` (with `BitDataGridColumn`) read an app's own item
type by the names of its properties - the `NameSelectors` names, a column's `Field`. A trimmed app could lose a
property it never read in code of its own, and the component then showed nothing for it. Their `TItem` now carries
`[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)]`, so the type's public properties are
kept wherever it is handed to one of them. Nothing changes for an app that names its item type (`BitDropdown<MyItem,
string>`). **A generic component or method of an app's own that passes its type parameter on as one of these
`TItem`s** gets the trim analysis warning IL2091 when it runs the trim analyzers; give its type parameter the same
attribute. A `BitDataGridColumn.Field` path that reaches a nested type ("Address.City") still depends on the app
reading that nested property somewhere itself; `Property="x => x.Address.City"` names every member and keeps them all.

### Rate limiters run their callback on the caller's context

`BitDebouncer.Do` and `BitThrottler.Do` used to run the callback through `Task.Run`, on the thread pool. They
now wait out the delay and run it on the context `Do` was called from - the component's renderer when a component
calls it - so a callback that calls `StateHasChanged` or changes the component's state works without
`InvokeAsync`. This matters to Blazor Server and Hybrid apps; on single-threaded WebAssembly the callback already
ran on the one thread there is. **A callback that does blocking or CPU-heavy work and relied on running off the
renderer** now holds the renderer (on Blazor Server, the circuit) for as long as it runs; it offloads that work
itself:

```csharp
await _debouncer.Do(300, async () =>
{
    _results = await Task.Run(() => Search(_term)); // the heavy part, off the renderer
    StateHasChanged();
});
```

`BitThrottler` also opens again after a callback that throws: it used to stay shut, dropping every later `Do`
call for the life of the instance. An exception the callback throws, other than a cancellation, reaches the
awaiter of the `Do` call that ran it, as before; a caller that does not await `Do` does not observe it.

### `BitRichTextEditor` waits for the sanitizer in its parameter pass

An updated `Value` is sanitized through the editor's script and pushed into the editor as part of the parameter
pass, which now awaits both; they used to be started there and finish after it, so the render that followed a
`Value` change could run before the sanitized value was in place. That render now sees the sanitized value, and
the cleaned HTML written back to `@bind-Value` is written in the same pass. An interop call that fails there (a
circuit that has gone away, a script that is not available) ends the sync and leaves the editor's content as it
was, rather than failing the parameter pass. Nothing changes in an app's code.

### One Escape does one thing: a component that acts on the key takes it from the surface around it ([#13545](https://github.com/bitfoundation/bitplatform/issues/13545))

An Escape pressed in a component inside a surface that closes on Escape - `BitDialog`, `BitModal`, `BitPanel`, a
callout (`BitCallout` and the popups of the dropdowns, pickers and menus), a shown `BitTooltip`, a `BitMessage`
that dismisses on it - used to reach both: a `BitTextField` with `ClearOnEscape` emptied itself and the dialog
around it closed on the same press. Now whoever acts on the key takes it by preventing its default, every surface
leaves an Escape whose default is prevented alone, and the surface closes on the next press:

- A field that clears on Escape takes the key only while it has something to clear (`BitTextField` with
  `ClearOnEscape`, `BitSearchBox`, `BitNumberField`, `BitTagsInput`), and a component whose popup is open (a
  dropdown's list, a picker's calendar, a nested callout) closes that popup alone. The components of
  `Bit.BlazorUI.Extras` that act on the key themselves (`BitDataGrid`, `BitRichTextEditor`, `BitMarkdownEditor`,
  `BitNavPanel`, `BitFullCalendar`'s dialogs, ...) take it the same way.
- An Escape with Shift, Ctrl, Alt or Meta held is left to the surface: a field no longer clears on it. A
  `BitTextField` bound one way (a `Value` with neither `ValueChanged` nor `OnChange`) no longer clears on
  Escape at all.
- An Escape pressed to cancel an IME composition reaches no .NET keydown handler any more, an app's own included:
  it is stopped on the document element ahead of Blazor's event delegation, in every browser.

**An app's own control inside one of these surfaces that acts on Escape in a Blazor `@onkeydown`** - and should
keep the surface open while it does - says so in its markup, with `data-bit-esc="claim"` on the element its
handler listens on, rendered while the press does something (or `"text"`: only while that input holds text). A
script of the app's own calls `preventDefault()` on the keydown instead. An app's own listener that closes
something on Escape checks `event.defaultPrevented` to follow the same rule; and one that prevents the default of
an Escape for a reason of its own now keeps the library's surfaces open on that press. A test or a flow that
pressed Escape once to clear a field and close the dialog around it presses it twice.

```razor
@* OnFilterKeyDown empties the filter on Escape; "text" takes the key only while the input holds text *@
<input @bind="_filter" @onkeydown="OnFilterKeyDown" data-bit-esc="text" />
```

The date, date range, time and circular time pickers and `BitPhoneInput` also close their popup when the focus
moves on from both the field and the popup (a Tab out of the field), rather than leaving it open behind its
overlay.

### Dialogs, modals, panels and callouts no longer stop the keys pressed inside them ([#13565](https://github.com/bitfoundation/bitplatform/issues/13565))

`BitDialog`, `BitModal`, `BitPanel` (one that closed on Escape) and `BitCallout` stopped the keydown events
pressed inside them at their root (`@onkeydown:stopPropagation`), so a Blazor `@onkeydown` an app wrote on an
element around one never heard a key pressed inside it. They now let every key through, so the page's own
keyboard shortcuts around them (Ctrl+S) keep working while one is open; a nested surface's Escape is told from
the outer one's own in script instead, so one press still closes only the innermost surface. **An app's handler
around one of these components that relied on not hearing the keys typed inside it** - a page shortcut on a
letter, Enter or Delete that would now fire while the user types into a field of the dialog - checks where the
key came from, or whether the surface is open, itself. A `@onkeydown:stopPropagation` of the app's own around the
surface's content is not the way: `BitModal`, `BitPanel` and `BitCallout` listen on their root, above that
content, for the Escape they close on.

### Components no longer run past the side of a narrow container ([#13834](https://github.com/bitfoundation/bitplatform/issues/13834))

A component in a horizontally scrolling box, or on a phone, widened the page around it: the visually hidden text it
keeps for screen readers is absolutely positioned, and with nothing of the component positioned it was placed
against whatever positioned ancestor the page had, outside the box that scrolls. The element each such text is
rendered in now declares `position: relative`:

- the root of `BitButton`, `BitChart`, `BitCheckbox`, `BitCountryPicker`, `BitFileInput`, `BitFileUpload`,
  `BitLink`, `BitLoading`, `BitMarkdownViewer`, `BitNumberField`, `BitOtpInput`, `BitPhoneInput`, `BitRating`,
  `BitSlider`, `BitTag`, `BitTimeZonePicker` and `BitToggle`;
- a part of `BitBreadcrumb` (an item), `BitDropdown` (a chip, the text of the field), `BitFullCalendar` (a week
  number cell), `BitMap` (a column header of the marker list), `BitMessage` (the content wrapper), `BitNav` (the
  suffix of an item), `BitNavPanel` (its content), `BitPdfViewer` (a toolbar group), `BitPhoneInput` (the country
  button) and `BitTimeZonePicker` (an option's text).

An element of your own that is absolutely positioned inside the content of one of them (a corner marker in a
button's child content, in a tag, in a message) is now placed against that element rather than against an ancestor
further out. To keep it where it was, position the element you meant it to follow.

A few components also give up width they used to hold, so they fit the container they are given:

- **`BitOtpInput`**: the root is never wider than its container, and its boxes narrow evenly when the row would be.
- **`BitNumberField`**: a label longer than its line wraps, as `BitTextField`'s does, rather than holding one line.
- **`BitSearchBox`**: the input gives up the width of its `size` attribute, so the field shrinks in a flex row.
- **`BitPhoneInput`**: the root is never wider than its container.
- **`BitTimeline`**: a `--bit-Timeline-content-gap` wider than half the dot no longer pushes the items past the side.
- **`BitMap`**: the on-screen marker list scrolls sideways in its own box.

### `BitColorPicker`, `BitFileInput` and `BitFileUpload` are form inputs ([#1530](https://github.com/bitfoundation/bitplatform/issues/1530))

The three were the last inputs that did not derive from `BitInputBase<TValue>`, so none of them took part in an
`EditForm`: a `[Required]` on the property they were bound to was only checked on submit, they never turned red,
and a `ValidationMessage` beside them never updated as the user picked. All three now derive from
`BitInputBase<string?>`, which gives them `Value` / `ValueChanged` / `ValueExpression` (`@bind-Value`),
`DefaultValue`, `DisplayName`, `Name`, `Required`, `ReadOnly`, `NoValidate`, `InputHtmlAttributes` and the base
`OnChange`, exactly as on every other input. Their `Bit*Params` derive from `BitInputBaseParams<string?>`, so
`ReadOnly` and `Required` cascade through `BitParams` too.

What a form reads from each:

- **`BitColorPicker`**: the color, as the CSS string it has always been written in. A bound null stays null (the
  picker shows white) until a color is picked, so a required picker starts invalid.
- **`BitFileInput`**: the names of the valid files of the list joined with commas (`report.pdf,photo.png`), or
  null while there is none. A file the component's own validations rejected is not part of it.
- **`BitFileUpload`**: the names of the files that are part of the selection, joined the same way: a preloaded
  file and one still waiting to upload count; one that was rejected, failed, was canceled or removed does not.

A browser cannot be handed files from code, so the value of the two file components is theirs to write: setting
it to null or empty from outside clears the selection (a form reset, a model cleared after a save - the preloaded
files of a `BitFileUpload` stay, and its value names them again), and any other value is left until the selection
next changes.

The `EditContext` hears of what the user did - a pick, a removal, an upload outcome - and not of what only brings
the value in step with the app: preloaded files, an emptied value, `Reset()` (and so an `AutoReset` browse) or a
picker's `Format` changed at runtime write the value without marking the field modified or validating it. The base
`OnChange` of `BitFileUpload` is not invoked for a failed upload, which is the server's answer rather than an edit.

#### Renamed and removed parameters

| Before | After |
|---|---|
| `BitColorPicker.Color` / `ColorChanged` (`@bind-Color`) | `Value` / `ValueChanged` (`@bind-Value`) |
| `BitColorPicker.OnChange` (`EventCallback<BitColorChangeEventArgs>`) | `OnColorChange`; the base `OnChange` is now an `EventCallback<string?>` carrying the value |
| `BitColorPicker.ReadOnly` | inherited from `BitInputBase`, same behaviour |
| `BitColorPickerParams.ReadOnly` | inherited from `BitInputBaseParams`, same behaviour |
| `BitFileInput.OnChange` (`EventCallback<BitFileInputInfo[]>`) | `OnFilesChange`; the base `OnChange` carries the value |
| `BitFileUpload.OnChange` (`EventCallback<BitFileInfo[]>`) | `OnFilesChange`; the base `OnChange` carries the value |

`BitColorPicker.OnChangeEnd` keeps its name and its `BitColorChangeEventArgs`. `BitColorPicker.FocusAsync` is now
an override of the base one; `BitFileInput` and `BitFileUpload` gain `FocusAsync`, which focuses the browse button.

```razor
@* before *@
<BitColorPicker @bind-Color="model.Color" OnChange="HandleColorChange" />
<BitFileInput OnChange="HandleFilesChange" />
<BitFileUpload OnChange="HandleFilesChange" UploadUrl="/upload" />

@* after *@
<BitColorPicker @bind-Value="model.Color" OnColorChange="HandleColorChange" />
<BitFileInput OnFilesChange="HandleFilesChange" />
<BitFileUpload OnFilesChange="HandleFilesChange" UploadUrl="/upload" />
```

An `OnChange` handler left in place either fails to compile (its parameter is not a `string`) or, for a handler
of no parameters, silently moves to the base callback - which for the picker fires on the value only, and for the
file components only when the value moves rather than on every status change. Rename it.

#### Behaviour that changes without a rename

- `BitFileInput` and `BitFileUpload` now have a `ReadOnly`: a read-only one opens no file dialog, takes no drop or
  paste, and refuses its remove button (and, for the upload, its upload, pause, cancel, retry and batch buttons),
  which stay focusable and carry `aria-disabled="true"`. `Browse()` does nothing on it either.
- A read-only `BitFileInput` or `BitFileUpload` also renders its native file input `disabled`, so a `<label
  for="@fileInput.InputId">` of the app's own opens no dialog on it.
- `BitFileInput.Reset()` and `BitFileUpload.Reset()` still invoke none of the change callbacks, but a bound
  `Value` follows the cleared list through `ValueChanged`, without the `EditContext` being told.
- Each of the three renders one more element, a visually hidden `<input class="bit-input-hidden">` at the end of
  its root that carries the value in a form: `Name` and `InputHtmlAttributes` land on it. `Required` does not: the
  native attribute on a control nobody can see would make the browser block the submit of the `EditForm` over a
  message it cannot show, so a required value is left to the model's validation, as on `BitToggle`. A selector or
  test locator that took "the last input" of the component picks it up now.
- A failed validation adds `bit-inv` to the root, as on every input: the picker's borders and focus ring and the
  browse button of the file components turn to the error color (`--bit-ColorPicker-invalid-color`,
  `--bit-FileInput-invalid-color`, `--bit-FileUpload-invalid-color`), and the browse button carries
  `aria-invalid="true"`. A required picker with a label draws the asterisk after it
  (`--bit-ColorPicker-required-color`).

#### Known consumers in this repo that break

The Boilerplate template (`src/Templates/Boilerplate` then, now `src/Boilerplate` in [bitfoundation/bitfabric](https://github.com/bitfoundation/bitfabric)) is outside the BlazorUI edit boundary and was
**not** updated:

| File | Line | Use |
|---|---|---|
| `Boilerplate.Client.Core/Components/Pages/Categories/AddOrEditCategoryModal.razor` | 69 | `@bind-Color="category.Color"` -> `@bind-Value="category.Color"` (the `ValidationMessage` beside it then updates as the user picks) |
| `Boilerplate.Client.Core/Components/Layout/AppAiChatPanel.razor` | 235 | `OnChange="HandleOnAttachmentChange"` -> `OnFilesChange="HandleOnAttachmentChange"` |

(Paths are relative to `src/Templates/Boilerplate/Bit.Boilerplate/src/Client/`, now `src/Boilerplate/Bit.Boilerplate/src/Client/` in bitfoundation/bitfabric.)

### A modal container of an app's own reads its modals through `ModalReferences` ([#13558](https://github.com/bitfoundation/bitplatform/issues/13558))

The list of modals `BitModalContainerBase<TReference, TParameters>` kept is no longer a `protected` field:
`_modalRefs` is now the read-only `ModalReferences`, since a container that changed the list itself left the
container's own record of each modal (its exit animation, its merged parameters) out of step with it.
**A container that derived from the base and read `_modalRefs`** reads `ModalReferences` instead. One that
rendered its modals by cascading the reference and the parameters itself renders them through
`RenderModals()` - or `RenderModals(template)` to put markup of its own around each modal - which is the only
way a closed modal plays its exit animation; a container for a `BitModalService` is simplest derived from
`BitModalContainer`, which already names the service, merges the parameters and honours `CloseOnNavigation`:

```razor
@inherits BitModalContainer

@(RenderModals(item => @<div class="modal-frame">@item.Modal</div>))
```

The modals a container renders also render only when something of their own changes - their parameters
(`Update`, `Refresh`, the container's `ModalParameters`) or their closing - rather than whenever any modal is
shown or closed. Content that reads its `BitModalReference` is still handed it again on each of those changes,
so it follows the reference's `Parameters` and `IsClosed`; content that relied on being rendered again because
another modal came or went calls `StateHasChanged` itself.

### A disabled native control now carries `aria-disabled="true"` beside `disabled` ([#13549](https://github.com/bitfoundation/bitplatform/issues/13549))

Components marked a disabled control in different ways: some wrote the native `disabled` attribute alone, some
`aria-disabled="true"` alone, some both - the date picker's calendar buttons wrote both while the identical ones
of the date range picker wrote `disabled` only - so no one selector or test locator found a disabled control. Every
native control a component renders disabled (`button`, `input`, `select`, `textarea`, `option`, ...) now writes
both, so `:disabled` and `[aria-disabled="true"]` each find it, and a control kept focusable while unavailable (a
loading button, `AllowDisabledFocus`, a link) goes on writing `aria-disabled="true"` alone. The root of every
disabled component carries the `bit-dis` class, as it already did, which is the hook for a disabled component as a
whole.

What changes in the markup: about three hundred controls across the inputs, pickers, navs, lists, surfaces and the
`Bit.BlazorUI.Extras` components (`BitDataGrid`, `BitRichTextEditor`, `BitPdfViewer`, `BitMarkdownEditor`,
`BitPhoneInput`, `BitFullCalendar`, ...) and the paginator of the `Bit.BlazorUI.Legacy` data grid gain
`aria-disabled="true"` while disabled; and a few that wrote `aria-disabled` for another state only (loading,
read-only, nothing to act on) now also write it while disabled - the Ok button of `BitDialog`, the batch actions of
`BitFileUpload`, the time buttons of `BitCalendar`, the eye dropper and presets of `BitColorPicker`, the button of
`BitDropMenu` and of `BitTag`. **A rule or locator meant for the controls
that are only `aria-disabled`** - the focusable ones - now matches the natively disabled ones too: add
`:not(:disabled)` to it. One that expected no `aria-disabled` on a disabled control checks `disabled` instead.

A boolean written into an input's `InputHtmlAttributes` for an attribute the input also writes itself
(`aria-disabled`, `aria-invalid`, `aria-label`, `spellcheck`, ...) is now rendered the way Blazor renders any
splatted boolean - with no value while it is `true`, left out while it is `false` - rather than as the text `True`
or `False`. Write the string (`["aria-disabled"] = "true"`) for a value of its own.

### A duration an app sets on a component follows reduced motion like the theme's own ([#13552](https://github.com/bitfoundation/bitplatform/issues/13552))

Under `prefers-reduced-motion: reduce` the theme's `--bit-mot-duration*` tokens collapse, and the app restores them
by withdrawing that at `:root` or by `ForceAnimation` (the `bit-fam` class) on a component or an element around it.
A duration the page set on a component through a parameter did not follow them: `BitCarousel`'s and `BitSwiper`'s
`AnimationDuration`, `BitCollapse`'s `Duration` / `Delay` / `ExpandDuration` / `CollapseDuration`,
`BitAccordion`'s and `BitSnackBar`'s `TransitionDuration` each collapsed through a reduced-motion query of the
component's own that only `ForceAnimation` undid, and `BitChart` took its entry animations out the same way. Every
duration the page sets - those parameters, the chart's animation options and the public
`--bit-<Component>-*-duration` variables alike - is now scaled by the new `--bit-mot-duration-factor` token, 1
normally and 0 under the preference, so it collapses (to 0.01ms, and a delay to nothing) exactly where the theme's
durations do and comes back wherever they are restored. **An app that restores the motion tokens at `:root`, to
animate regardless of the preference, now gets these animations back as well**; one that wants them to stay
collapsed there sets `--bit-mot-duration-factor: 0` itself. To scale every duration the page sets on components,
an app sets `--bit-mot-duration-factor-full` in CSS, which the preference still collapses;
`BitThemeMotion.DurationFactor` writes the effective token, which outranks the preference, so it is left unset
unless the app answers the preference itself.

Two reduced-motion rules that ignored `ForceAnimation` now honour it: `BitPivot` keeps the smooth scrolling of its
headers, and a `BitDialog` whose dismissal is refused shakes rather than showing the ring drawn in place of the
shake.

### A disabled component no longer runs the activation handlers written on it ([#13547](https://github.com/bitfoundation/bitplatform/issues/13547))

An HTML event handler written straight on a component (`<BitToggle Disabled="true" @onclick="...">`) lands on
its root element, and it used to run while the component was disabled: a screen reader's click ignores the
`pointer-events: none` of the disabled state, a click or key of an enabled control inside the component bubbles
up to its root, and several components do not turn the pointer off at all. A disabled component now drops the
handlers of the events an element is activated through - `onclick`, `ondblclick`, `onauxclick`,
`oncontextmenu`, `onmousedown` / `onmouseup`, `onpointerdown` / `onpointerup`, `ontouchstart` / `ontouchend`,
`onkeydown` / `onkeyup` / `onkeypress` - the way `BitElement` already did and a disabled form control does.
Hover and focus handlers are kept, and every handler is back as soon as the component is enabled again.

This applies to the buttons (`BitActionButton`, `BitButton`, `BitButtonGroup`, `BitMenuButton`,
`BitToggleButton`), every input, `BitTimeline`, the navs (`BitBreadcrumb`, `BitDropMenu`, `BitNav`,
`BitNavBar`, `BitPagination`, and `BitPivotItem` - disabled on its own or by its `BitPivot`), `BitPersona`,
`BitTag`, `BitCard`, `BitIcon`, `BitImage`, `BitLink`, and in `Bit.BlazorUI.Extras` to `BitFlag`,
`BitPhoneInput`, `BitThemeSwitcher`, `BitAccentColorSwitcher`, `BitRichTextEditor`, `BitMarkdownEditor`,
`BitDataGrid`, `BitChart` and `BitPdfViewer`. A component whose `Disabled` only switches one behaviour off
while the content it hosts stays live keeps running them: `BitBadge`, `BitTooltip`, `BitCallout`,
`BitAccordion` and `BitAccordionList` (their panels), `BitCarousel` and `BitSwiper` (their slides), `BitPivot`
(the panel of its open tab), `BitMap` (its overlay), `BitMessageBox`, `BitNavPanel`, and the other panels,
dialogs and layouts. **An app that relied on a handler of a disabled component running** - to explain why it is
disabled, say - puts it on an element of its own around the component.

`BitButtonGroup` also turns an item's click away for the group's own `Disabled`, not only for the item's
`IsDisabled`: with `DisabledInteractive`, a disabled group used to still run `OnItemClick`, the item's
`OnClick` and its toggle on a key press. The link items of a disabled group are out of the tab order.

### A nested component no longer inherits what an outer one's parameters set ([#13535](https://github.com/bitfoundation/bitplatform/issues/13535))

A component hands what its parameters ask for to its stylesheet as private custom properties
(`--bit-<prefix>-*`), set by a class or an inline style on its root, and custom properties inherit: an instance
rendered in the content of another one of its kind read the outer one's values wherever it set none of its own -
a `BitDialog` in a dialog given a `Width`, a `BitGrid` in a grid given a `MinItemWidth`, a `BitStack` in a stack
given a direction or a gap, a `BitPanel` in a panel. Every component's root now resets every private property its
parameters publish (to `initial`), so an inner instance goes by its own parameters and its defaults alone;
`BitCard` also registers the ones only its root reads (its shadows and border width) as non-inheriting, so an
ancestor cannot reach them at all. The private properties were never public API: **an app that set one on an
ancestor to restyle the components under it** sets the component's public `--bit-<Component>-*` variable instead,
which inherits as before - one set on an instance's `Style` reaches the instances nested in it too; to restyle one
instance alone, set its parameter, or the property itself through `Style` / `Styles` / `Classes`.

### An app's class keeps painting a part while it is hovered, pressed or focused ([#13542](https://github.com/bitfoundation/bitplatform/issues/13542))

The hover, pressed and focus states of the components used to paint their parts' `color`, `background`,
`border-color`, `fill` and `stroke` themselves, in rules more specific than the single class an app hands a
part through `Class` or `Classes`. So a `Class="brand-btn"` with `.brand-btn { background: purple }` painted the
button at rest and lost to the library's hover color as soon as the pointer was over it. Those states now
change a private variable that the rule at rest paints from, so a part an app paints keeps that paint in
every state it keeps it at rest. This applies to every component in `Bit.BlazorUI` and `Bit.BlazorUI.Extras`.

Nothing changes for an app that restyles through the public `--bit-<Component>-*-hover-*` / `-active-*`
variables, or one that does not paint a part through its own class. **An app that paints a part through its
own class and relied on the library's hover, pressed or focus color showing over it now keeps its own color in
those states.** To bring back state feedback, style the state in the app's own rule:

```css
.brand-btn { background: purple; }
.brand-btn:hover { background: rebeccapurple; }
```

Disabled states, `forced-colors` mode, the browser's scrollbar parts and the Leaflet / OpenLayers controls
of `BitMap` still paint directly, as before. One side effect in `forced-colors` mode: a part that is drawn
in system colors at rest (today or the selected day of a calendar, a checked or toggled button, an active
toolbar button) now keeps those colors under the pointer, where a library hover rule used to paint theme
colors over them.

### A parameter set on a component wins over the public CSS variable that restyles it ([#13483](https://github.com/bitfoundation/bitplatform/issues/13483))

The public `--bit-<Component>-*` variables were read ahead of the value a parameter published
(`color: var(--bit-Button-color, var(--bit-btn-clr-txt))`), so a variable set on `:root` or an ancestor to restyle
the buttons of an app also repainted, resized or reshaped every button that asked for something else with its
`Color`, `Size` or `Rounded`. The variables now restyle the default only: every read ranks the parameter first, then
the variable, then the default the unset parameter stands for, so `:root { --bit-Badge-background: gray }` leaves
`<BitBadge Color="BitColor.Error">` red while it repaints every badge that left `Color` unset. This holds for the
`Color`, `Size`, `Shape` / `Rounded` and the value parameters (`Height`, `Gap`, ...) of every component of
`Bit.BlazorUI` and `Bit.BlazorUI.Extras` that has public variables for what they set; a value cascaded from a
`BitParams` ancestor counts as set. What a parameter does not paint stays the variable's: an Outline badge's
transparent background is its `Variant`'s, so `--bit-Badge-background` still fills it under an explicit `Color`.
Each component's demo page says which parameter wins over which variable. **An app that sets these parameters
explicitly and also restyles the components through their variables** loses the variable on those instances:
drop the parameter where the variable should decide, or restyle the role itself through the theme's color tokens
(`--bit-clr-pri`, ...).

What changes in the markup: a `Color`, `Size` or `Shape` left unset no longer renders the class of its default - a
`<BitButton>` used to carry `bit-btn-pri bit-btn-md` and now carries neither, a `<BitTag>` drops
`bit-tag-pri bit-tag-md bit-tag-rnd`, and the same goes for the default classes of the other buttons, the inputs,
the navs, `BitBadge`, `BitCard`, `BitIcon`, `BitLink`, `BitMessage`, `BitPersona`, `BitProgress`, `BitSnackBar`,
`BitTimeline` and the rest. **A rule or test locator written against a default class** (`.bit-btn-pri`) now matches
only the components that set the parameter: target the root class (`.bit-btn`), or set the parameter.

`BitSnackBarService.Show` takes its `color` as `BitColor?`, defaulting to none rather than `BitColor.Info`: a snack
bar shown without a color is still drawn as Info, unless the `--bit-SnackBar-*` color variables say otherwise, while
`Info(...)` and a color passed in win over them. A call compiled against the earlier signature keeps working. The
buttons of `BitMessageBox` no longer pass their neutral default as `Color`, so an app's `--bit-Button-*` variables
now restyle them too.

### Every anchor resolves a new tab's rel the same way ([#13475](https://github.com/bitfoundation/bitplatform/issues/13475))

The components that render an anchor from a `Target` (`BitLink`, `BitTag`, `BitButton`, `BitActionButton`,
`BitButtonGroup`, `BitBadge`, `BitPersona`, `BitCard`, and the items of `BitNav`, `BitNavBar`,
`BitBreadcrumb` and `BitMenuButton`) used to each have their own rule for the rel a new tab gets. They now
share one: a `Target` of `_blank`, matched case-insensitively as the browser does, adds `noopener` to
whatever `Rel` says, unless `Rel` already says what the opener relationship should be (`NoOpener`,
`NoReferrer` or `Opener`); no other target gets a rel, and `noreferrer` is never added on its own. The
items of the four navigation components gain the `Rel` they were missing (`BitNavItem.Rel`,
`BitNavOption.Rel`, `BitNavNameSelectors.Rel` and the same on the navbar, breadcrumb and menu button), and
the four components announce a new-tab item the way `BitLink` does, worded by their new `NewTabHint` and
taken off by `NoNewTabHint` (both also in their `Bit*Params`). Most links render as they did. These do
not:

| Component | Before | After |
|---|---|---|
| `BitButton`, `BitActionButton`, `BitCard` with `Rel="BitLinkRels.Opener"` and `Target="_blank"` | `rel="opener noopener"`: the opened page could not reach the opener | `rel="opener"`: **the opened page can reach `window.opener`** |
| `BitBadge`, `BitPersona`, `BitTag` with a `Rel` that does not mention the opener (`NoFollow`, `External`, ...) and `Target="_blank"` | `rel="nofollow"`: no `noopener` | `rel="nofollow noopener"` |
| `BitButton` with a `rel` passed through `@attributes` and `Target="_blank"` | `rel="noopener"`: the passed rel was dropped | the passed rel plus `noopener`, e.g. `rel="nofollow sponsored noopener"` |
| `BitNav`, `BitNavBar` item with an external url and `Target="_blank"` | `rel="noopener noreferrer"` | `rel="noopener"`: **the page the link opens now receives the Referer header** |
| `BitNav`, `BitNavBar` item with an in-app url and `Target="_blank"` | no rel | `rel="noopener"` |
| `BitNav`, `BitNavBar` item with an external url and any other target (`_self`, `_top`, a frame name) | `rel="noopener noreferrer"` | no rel: the referrer is sent, as from any other link |
| `BitBreadcrumb`, `BitMenuButton` item with `Target="_blank"` | `rel="noopener noreferrer"` | `rel="noopener"`: **the page the link opens now receives the Referer header** |
| `BitNav`, `BitNavBar`, `BitBreadcrumb`, `BitMenuButton` item with `Target="_blank"` | not announced | announced: "(opens in a new tab)" is read after its name |
| `Target="_BLANK"` (any casing) on `BitLink`, `BitButton`, `BitActionButton`, `BitBadge`, `BitPersona` and the `BitButtonGroup`, `BitMenuButton` and `BitBreadcrumb` items (`BitTag` and `BitCard` already matched it) | not treated as a new tab | treated as a new tab: hardened, and announced by `BitLink` |

`Opener` is the one way to ask for the opener back, so it is now honored everywhere. Modern browsers
already apply `noopener` to `_blank` on their own, so `Opener` exists only to give that up. **If an app
sets `Rel` to `Opener` on a `BitButton`, `BitActionButton` or `BitCard`, directly or through a `BitParams`
cascade, its new tabs can now reach and navigate the page that opened them.** Check that this is intended,
and remove `Opener` wherever it is not:

```razor
@* before: the Opener was overridden *@
<BitCard Href="https://example.com" Target="_blank" Rel="BitLinkRels.Opener | BitLinkRels.NoFollow" />

@* after: keep the hardening by not asking for the opener *@
<BitCard Href="https://example.com" Target="_blank" Rel="BitLinkRels.NoFollow" />
```

`noreferrer` is a privacy choice rather than a security one - it hides which page a link was followed from,
and with it the app from the analytics of the site it links to - so it is the app's to make. The
navigation components used to make it for every new-tab link they rendered; **an app that relied on
that has to ask for it now**, on the item:

```csharp
// before: noopener noreferrer came on its own
new BitNavItem { Text = "Partner", Url = "https://partner.example", Target = "_blank" }

// after: ask for noreferrer where the destination must not learn where the reader came from
new BitNavItem { Text = "Partner", Url = "https://partner.example", Target = "_blank", Rel = BitLinkRels.NoReferrer }
```

An app whose own text already says that an item opens a new tab sets `NoNewTabHint` on the component,
so the announcement is not made twice.

### Core components draw their own spinner and skeleton instead of rendering other components ([#13476](https://github.com/bitfoundation/bitplatform/issues/13476))

A component of `Bit.BlazorUI` no longer renders another public component of the library inside it, so a restyle
of one - its `--bit-<Component>-*` variables, a `BitParams` cascade, an app's rule for its classes - no longer
carries into another. Two components did, and now draw the part themselves:

| Component | Before | After |
|---|---|---|
| `BitTextField` while `Loading`, with no `LoadingTemplate` | a `BitSpinnerLoading` | `<div class="bit-tfl-spn" aria-hidden="true">`, restyled through `Classes.Spinner` / `Styles.Spinner` and `--bit-TextField-spinner-size` / `-color` / `-track-color` |
| `BitCard` while loading, with no `LoadingTemplate` | three `BitShimmer`s in `.bit-crd-skl` | three `<div class="bit-crd-skb">` bars in `.bit-crd-skl` (now `aria-hidden="true"`), restyled through `Classes.Skeleton` / `Styles.Skeleton`, `Classes.SkeletonBar` / `Styles.SkeletonBar` and `--bit-Card-skeleton-background` / `-color` |

**An app that restyled these parts through the inner component** - a `BitSpinnerLoading` or `BitShimmer` rule, its
variables or its `BitParams` reaching into the field or the card - restyles them through the members and variables
above instead. A test that found the inner component in the rendered markup looks for the new elements.

Every inline spinner of the library (the buttons, `BitCheckbox`, `BitToggle`, `BitDropdown`, `BitSearchBox`,
`BitTagsInput`, `BitFileUpload`, `BitDropMenu`, `BitAccordion`, `BitDialog`, `BitSnackBar`, `BitBasicList` and, in
`Bit.BlazorUI.Extras`, `BitChart`, `BitDataGrid`, `BitInfiniteScrolling` and `BitMap`) now turns on the shared
`bit-spin` keyframes: each component's own (`bit-btn-spinner-animation`, `bit-srb-spin`, ...) is gone, so an app's
CSS that named one of them names `bit-spin`.

### The enabled state is a flag: `IsEnabled` is now `Disabled` / `IsDisabled` ([#5527](https://github.com/bitfoundation/bitplatform/issues/5527))

The enabled state of every component, item, option and name selector used to be `IsEnabled`, which
defaults to `true` and so had to be written as `IsEnabled="false"`. It is renamed to its opposite and its
meaning is inverted along with its name: it now defaults to `false`, so it is switched on by writing its
name alone (`<BitButton Disabled>`). Other boolean parameters are not affected by this change; those that
default to `true` (`AllowDisabledFocus`, `ShowValue`, `AutoClose`, ...) keep their names and defaults.

The renames follow one scheme:

| Kind of parameter | New name |
|---|---|
| The enabled state of a component | `Disabled` |
| The enabled state of an item, an option or a name selector | `IsDisabled`, beside the other `Is*` members (`IsHidden`, `IsExpanded`, ...) |

#### `IsEnabled` -> `Disabled` / `IsDisabled`

| Before | After |
|---|---|
| `BitComponentBase.IsEnabled` (every component) | `BitComponentBase.Disabled` |
| `BitComponentBaseParams.IsEnabled` (every `Bit*Params`) | `BitComponentBaseParams.Disabled` |
| `BitModalParameters.IsEnabled` | `BitModalParameters.Disabled` |
| `BitDataGridFilterContext.IsEnabled` | `BitDataGridFilterContext.Disabled` |
| `IsEnabled` of the items: `BitAccordionListItem`, `BitBreadcrumbItem`, `BitButtonGroupItem`, `BitChoiceGroupItem`, `BitDropdownItem`, `BitMenuButtonItem`, `BitNavItem`, `BitNavBarItem`, `BitTimelineItem`, `BitThemeSwitcherItem`, `BitDateRangePickerPreset` | `IsDisabled` |
| `IsEnabled` of the options: `BitAccordionListOption`, `BitBreadcrumbOption`, `BitButtonGroupOption`, `BitChoiceGroupOption`, `BitDropdownOption`, `BitMenuButtonOption`, `BitNavOption`, `BitNavBarOption`, `BitTimelineOption` | `IsDisabled` |
| `IsEnabled` of the name selectors: `BitAccordionListNameSelectors`, `BitBreadcrumbNameSelectors`, `BitButtonGroupNameSelectors`, `BitChoiceGroupNameSelectors`, `BitDropdownNameSelectors`, `BitMenuButtonNameSelectors`, `BitNavNameSelectors`, `BitNavBarNameSelectors`, `BitTimelineNameSelectors` | `IsDisabled` |

Markup:

```razor
@* before *@
<BitButton IsEnabled="false">Save</BitButton>
<BitButton IsEnabled="isValid">Save</BitButton>
<BitDropdownOption Text="Apple" Value="1" IsEnabled="false" />

@* after *@
<BitButton Disabled>Save</BitButton>
<BitButton Disabled="isValid is false">Save</BitButton>
<BitDropdownOption Text="Apple" Value="1" IsDisabled />
```

`IsEnabled="true"` is the default it always was; remove it.

An `IsEnabled` left on a component still compiles, since a component passes any attribute it does not
take through to its element, but it no longer disables anything: the component renders enabled. Search
the markup for `IsEnabled` before upgrading.

The option components (`BitDropdownOption`, `BitNavOption`, ...) take `IsDisabled`, like the items they
stand for, not the components' `Disabled`. They capture no unmatched attributes, so `Disabled` (or a
lowercase `disabled`) written on an option compiles but throws at runtime, as any unknown parameter would.

C#:

```csharp
// before
new BitDropdownItem<string> { Text = "Apple", Value = "1", IsEnabled = false };
new BitButtonParams { IsEnabled = false };
if (button.IsEnabled) { ... }

// after
new BitDropdownItem<string> { Text = "Apple", Value = "1", IsDisabled = true };
new BitButtonParams { Disabled = true };
if (button.Disabled is false) { ... }
```

**Custom item classes.** The name selector now reads a *disabled* flag, so its default property name is
`IsDisabled`, and a selector must return `true` for an item that is disabled:

```csharp
// before
NameSelectors = new() { IsEnabled = { Selector = c => c.Enabled } };
NameSelectors = new() { IsEnabled = { Name = nameof(MyItem.Enabled) } };

// after
NameSelectors = new() { IsDisabled = { Selector = c => c.Enabled is false } };
NameSelectors = new() { IsDisabled = { Name = nameof(MyItem.Disabled) } };   // a property that is true when disabled
```

A custom class with an `IsEnabled` property and no name selector was read through the default name
before; rename that property to `IsDisabled` and invert its values, or point a selector at it as above.
Its `IsEnabled` is no longer read, so left as it is, every item it marks off is selectable.

**A lowercase `disabled` attribute written in markup is now the parameter.** The Razor compiler matches
the attributes written on a component to its parameters regardless of case, so `disabled` written on a
bit component used to be passed through to the element as an HTML attribute and now sets `Disabled`,
disabling the component (class, `aria-disabled`, tab order and events). A `disabled` key that only
arrives at runtime - in an `@attributes` dictionary or a `DynamicComponent`'s `Parameters` - is matched
by its exact name, so it is still passed through to the element as a plain HTML attribute, without any of
that. To disable a component, use `Disabled` itself.

### `BitComponentBase.OnVisibilityChanged` is removed

The protected virtual `OnVisibilityChanged(BitVisibility)` hook of `BitComponentBase` was never called: an override
of it never ran, whatever `Visibility` was set to. It is removed. **A component of an app's own deriving from a bit
component that overrides it** no longer compiles (CS0115); act on the change where the parameter arrives instead,
comparing `Visibility` with the value it had in `OnParametersSet`, or read `Visibility` while rendering.

### Unified position, placement, shape, line-style and selection enums ([#13041](https://github.com/bitfoundation/bitplatform/issues/13041))

Branch `13041-blazorui-position-enums-unification` (#13041) retires the per-component enums that each
described "where", "what outline", "what stroke" or "how many selected" in its own words, and replaces
them with a small set of library-wide enums. Most parameters typed with one of the retired enums were
also renamed from `...Position` / `...Location` to `...Placement`, so both the type and the parameter
name change at every call site.

Everything listed here is a compile-time break unless it is marked **behavior** or **CSS**.

#### The new shared enums

| Enum | Values | Replaces |
|---|---|---|
| `BitPlacement` | `Top`, `Bottom`, `Start`, `End`, `Left`, `Right`, `Center`, `TopAndBottom`, `StartAndEnd` | every one-axis position/side/alignment enum below |
| `BitPosition` (existing, values unchanged) | the 3x3 grid: `TopLeft` ... `BottomEnd` | `BitDialogPosition`, `BitSnackBarPosition` |
| `BitShape` | `Rounded`, `Square`, `Pill`, `Circle` | `BitBadgeShape`, `BitPersonaShape`, `BitTagShape`, `BitShimmerShape` |
| `BitLineStyle` | `Solid`, `Dashed`, `Dotted`, `Double` | `BitSeparatorLineStyle`, `BitTimelineLineVariant` |
| `BitSelectionMode` | `None`, `Single`, `Multiple` | `BitButtonGroupSelectionMode`, `BitDataGridSelectionMode` |

Existing enums that now also absorb retired ones: `BitTextAlign` (DataGrid column and Markdown table
alignment), `BitScrollAlignment` (BitVirtualize), `BitScrollSnapAlign` (BitSwiper).

`Start` / `End` are logical (follow the reading direction); `Left` / `Right` are physical (stay put in
RTL). Not every parameter honours every `BitPlacement` / `BitShape` value; an unsupported value falls
back to that parameter's default.

**Numeric values changed.** The member order of the new enums differs from the retired ones (for
example `BitCarouselDotsPosition.Bottom` was `0`, `BitPlacement.Top` is `0`; `BitSwipeDirection.Right`
was `0`). Code that casts these enums to or from `int`, or persists them numerically, must be updated.

#### Removed types

##### Bit.BlazorUI

| Removed | Use instead |
|---|---|
| `BitIconPosition` | `BitPlacement` (`Start`, `End`) |
| `BitLabelPosition` | `BitPlacement` (`Top`, `Bottom`, `Start`, `End`) |
| `BitPanelPosition` | `BitPlacement` (`Start`, `End`, `Top`, `Bottom`; now also `Left`, `Right`) |
| `BitIconLocation` | `BitPlacement` (`Left` -> `Start`, `Right` -> `End`) |
| `BitButtonGroupSelectionMode` | `BitSelectionMode` |
| `BitCarouselDotsPosition` | `BitPlacement` |
| `BitSwiperSnap` | `BitScrollSnapAlign` |
| `BitTimelineDotAlignment` | `BitPlacement` |
| `BitTimelineLinePosition` | `BitPlacement` |
| `BitTimelineLineVariant` | `BitLineStyle` |
| `BitPivotPosition` | `BitPlacement` |
| `BitBadgeShape` | `BitShape` (`Circular` -> `Pill`) |
| `BitPersonaShape` | `BitShape` (`Circular` -> `Pill`) |
| `BitTagShape` | `BitShape` (`Circular` -> `Pill`) |
| `BitShimmerShape` | `BitShape` (same value names) |
| `BitSnackBarPosition` | `BitPosition` (same value names) |
| `BitProgressGapPosition` | `BitPlacement` |
| `BitCalloutAlignment` | `BitPlacement` |
| `BitCalloutSide` | `BitPlacement` |
| `BitDialogPosition` | `BitPosition` (same value names) |
| `BitTooltipPosition` | `BitPlacement` for `Placement` + `BitPlacement` for the new `Alignment` (see BitTooltip) |
| `BitSeparatorAlignContent` | `BitPlacement` |
| `BitSeparatorLineStyle` | `BitLineStyle` |
| `BitStickyPosition` | `BitPlacement` (same value names) |
| `BitSwipeDirection` | `BitPlacement` (`Top`, `Bottom`, `Left`, `Right`) |

##### Bit.BlazorUI.Extras

| Removed | Use instead |
|---|---|
| `BitChartAlign` | `BitPlacement` |
| `BitChartPosition` | `BitPlacement` (the reserved `Chart` value is gone) |
| `BitDataGridColumnAlign` | `BitTextAlign` (see BitDataGrid - `Right` maps to `End`) |
| `BitDataGridPagerPosition` | `BitPlacement` (`Bottom`, `Top`, `TopAndBottom`) |
| `BitDataGridSelectionMode` | `BitSelectionMode` |
| `BitMapTooltipDirection` | `BitPlacement?` (`Auto` -> `null`) |
| `BitNavPanelPosition` | `BitPlacement` |
| `BitVirtualizeScrollAlignment` | `BitScrollAlignment` (`Auto` -> `Nearest`) |
| `BitMarkdownColumnAlignment` | `BitTextAlign?` (`None` -> `null`) |

#### Renamed and retyped parameters

Each row applies to the component's `[Parameter]` **and** to its `Bit<Component>Params` cascading
counterpart (as nullable), unless noted.

##### Bit.BlazorUI

| Component | Before | After |
|---|---|---|
| BitAccordion | `ExpanderIconPosition` (`BitIconPosition?`) | `ExpanderIconPlacement` (`BitPlacement?`) |
| BitActionButton | `IconPosition` (`BitIconPosition?`) | `IconPlacement` (`BitPlacement?`) |
| BitButton | `IconPosition` (`BitIconPosition?`) | `IconPlacement` (`BitPlacement?`) |
| BitButton | `LoadingLabelPosition` (`BitLabelPosition`) | `LoadingLabelPlacement` (`BitPlacement`, default `End`) |
| BitToggleButton | `IconPosition` (`BitIconPosition?`) | `IconPlacement` (`BitPlacement?`) |
| BitToggleButton | `LoadingLabelPosition` (`BitLabelPosition`) | `LoadingLabelPlacement` (`BitPlacement`, default `End`) |
| BitButtonGroup | `SelectionMode` (`BitButtonGroupSelectionMode?`) | `SelectionMode` (`BitSelectionMode?`) - type only |
| BitCheckbox | `LabelPosition` (`BitLabelPosition?`) | `LabelPlacement` (`BitPlacement?`) |
| BitChoiceGroup | `LabelPosition` (`BitLabelPosition?`) | `LabelPlacement` (`BitPlacement?`) |
| BitNumberField | `LabelPosition` (`BitLabelPosition?`) | `LabelPlacement` (`BitPlacement?`) |
| BitRating | `LabelPosition` (`BitLabelPosition?`) | `LabelPlacement` (`BitPlacement?`) |
| BitTextField | `LabelPosition` (`BitLabelPosition?`) | `LabelPlacement` (`BitPlacement?`) |
| BitTextField | `IconPosition` (`BitIconPosition?`) | `IconPlacement` (`BitPlacement?`) |
| BitToggle | `LabelPosition` (`BitLabelPosition?`) | `LabelPlacement` (`BitPlacement?`) |
| BitLoading* (all loaders, via `BitLoadingBase` / `BitLoadingParams`) | `LabelPosition` (`BitLabelPosition?`) | `LabelPlacement` (`BitPlacement?`) |
| BitCircularTimePicker | `IconLocation` (`BitIconLocation`, default `Right`) | `IconPlacement` (`BitPlacement`, default `End`) |
| BitDatePicker | `IconLocation` (`BitIconLocation`, default `Right`) | `IconPlacement` (`BitPlacement`, default `End`) |
| BitDateRangePicker | `IconLocation` (`BitIconLocation`, default `Right`) | `IconPlacement` (`BitPlacement`, default `End`) |
| BitTimePicker | `IconLocation` (`BitIconLocation`, default `Right`) | `IconPlacement` (`BitPlacement`, default `End`) |
| BitFileUpload | `LabelIconPosition` (`BitIconPosition?`) | `LabelIconPlacement` (`BitPlacement?`) |
| BitCarousel | `DotsPosition` (`BitCarouselDotsPosition?`) | `DotsPlacement` (`BitPlacement?`) |
| BitSwiper | `Snap` (`BitSwiperSnap?`) | `SnapAlign` (`BitScrollSnapAlign?`) |
| BitTimeline | `DotAlignment` (`BitTimelineDotAlignment?`) | `DotAlignment` (`BitPlacement?`) - type only |
| BitTimeline | `LinePosition` (`BitTimelineLinePosition?`) | `LinePlacement` (`BitPlacement?`) |
| BitTimeline | `LineVariant` (`BitTimelineLineVariant?`) | `LineStyle` (`BitLineStyle?`) |
| BitTimelineItem / BitTimelineOption | `LineVariant` (`BitTimelineLineVariant?`) | `LineStyle` (`BitLineStyle?`) |
| BitTimelineNameSelectors | `LineVariant` | `LineStyle` (`BitNameSelectorPair<TItem, BitLineStyle?>`) |
| BitBreadcrumb | `IconPosition` (`BitIconPosition?`) | `IconPlacement` (`BitPlacement?`) |
| BitBreadcrumbItem / BitBreadcrumbOption | `IconPosition` (`BitIconPosition?`) | `IconPlacement` (`BitPlacement?`) |
| BitBreadcrumbNameSelectors | `IconPosition` | `IconPlacement` (`BitNameSelectorPair<TItem, BitPlacement?>`) |
| BitDropMenu | `Side` (`BitCalloutSide?`) | `Placement` (`BitPlacement?`) |
| BitDropMenu | `Alignment` (`BitCalloutAlignment?`) | `Alignment` (`BitPlacement?`) - type only |
| BitDropMenu | `PanelPosition` (`BitPanelPosition?`) | `PanelPlacement` (`BitPlacement?`) |
| BitCallout | `Side` (`BitCalloutSide?`) | `Placement` (`BitPlacement?`) |
| BitCallout | `Alignment` (`BitCalloutAlignment?`) | `Alignment` (`BitPlacement?`) - type only |
| BitCallout | `PanelPosition` (`BitPanelPosition?`) | `PanelPlacement` (`BitPlacement?`) |
| BitPivot | `Position` (`BitPivotPosition?`) | `Placement` (`BitPlacement?`) |
| BitBadge | `Shape` (`BitBadgeShape?`) | `Shape` (`BitShape?`) - type only |
| BitPersona | `Shape` (`BitPersonaShape?`) | `Shape` (`BitShape?`) - type only |
| BitTag | `Shape` (`BitTagShape?`) | `Shape` (`BitShape?`) - type only |
| BitShimmer | `Shape` (`BitShimmerShape?`) | `Shape` (`BitShape?`) - type only |
| BitSnackBar | `Position` (`BitSnackBarPosition?`) | `Position` (`BitPosition?`) - type only |
| BitProgress | `GapPosition` (`BitProgressGapPosition`) | `GapPlacement` (`BitPlacement`, default `Bottom`) |
| BitDialog | `Position` (`BitDialogPosition`) | `Position` (`BitPosition`, default `Center`) - type only |
| BitPanel | `Position` (`BitPanelPosition?`) | `Placement` (`BitPlacement?`) |
| BitTooltip | `Position` (`BitTooltipPosition`) | `Placement` (`BitPlacement`, default `Top`) + new `Alignment` (`BitPlacement`, default `Center`) |
| BitTooltip | `MirrorInRtl` (`bool`) | **removed** - use the logical `Start` / `End` values instead |
| BitLink | `IconPosition` (`BitIconPosition?`) | `IconPlacement` (`BitPlacement?`) |
| BitSeparator | `AlignContent` (`BitSeparatorAlignContent?`) | `AlignContent` (`BitPlacement?`) - type only |
| BitSeparator | `LineStyle` (`BitSeparatorLineStyle?`) | `LineStyle` (`BitLineStyle?`) - type only |
| BitSticky | `Position` (`BitStickyPosition?`) | `Placement` (`BitPlacement?`) |
| BitSwipeTrapTriggerArgs | `Direction` (`BitSwipeDirection`) | `Direction` (`BitPlacement`) - type only |

##### Bit.BlazorUI.Extras

| Component / model | Before | After |
|---|---|---|
| BitAccordionList | `ExpanderIconPosition` (`BitIconPosition?`) | `ExpanderIconPlacement` (`BitPlacement?`) |
| BitDataGrid | `SelectionMode` (`BitDataGridSelectionMode`) | `SelectionMode` (`BitSelectionMode`) - type only |
| BitDataGrid | `PagerPosition` (`BitDataGridPagerPosition`) | `PagerPlacement` (`BitPlacement`, default `Bottom`) |
| BitDataGridColumn | `Align` (`BitDataGridColumnAlign`, default `Left`) | `Align` (`BitTextAlign`, default `Start`) |
| BitMapMarker | `TooltipDirection` (`BitMapTooltipDirection`, default `Auto`) | `TooltipPlacement` (`BitPlacement?`, `null` = auto) |
| BitNavPanel | `Position` (`BitNavPanelPosition`, non-nullable) | `Placement` (`BitPlacement?`) |
| BitVirtualize | `ScrollToIndexAsync(int, BitVirtualizeScrollAlignment, bool)` | `ScrollToIndexAsync(int, BitScrollAlignment, bool)` |
| BitChartLegendOptions | `Position` (`BitChartPosition`), `Align` (`BitChartAlign`) | `Placement` (`BitPlacement`), `Align` (`BitPlacement`) |
| BitChartTitleOptions | `Position` (`BitChartPosition`), `Align` (`BitChartAlign`) | `Placement` (`BitPlacement`), `Align` (`BitPlacement`) |
| BitChartScaleOptions | `Position` (`BitChartPosition?`) | `Placement` (`BitPlacement?`) |
| BitChartTickOptions | `Align` (`BitChartAlign`) | `Align` (`BitPlacement`) - type only |
| BitChartDataLabelOptions | `Anchor`, `Align` (`BitChartAlign`) | `Anchor`, `Align` (`BitPlacement`) - type only |
| BitChartTooltipOptions | `TitleAlign`, `BodyAlign` (`BitChartAlign`) | `TitleAlign`, `BodyAlign` (`BitPlacement`) - type only |
| BitChartLegendModel / BitChartTitleModel | `Position`, `Align` | `Placement`, `Align` (`BitPlacement`) |
| BitMarkdownTableNode | `Alignments` (`List<BitMarkdownColumnAlignment>`) | `Alignments` (`List<BitTextAlign?>`) |

#### Value mappings that are not one-to-one

- **Shapes**: `Circular` (Badge, Persona, Tag) is now `BitShape.Pill`. BitTag also renders `Circle` as
  a pill. BitPersona's default without `Squared` is `Pill`, and `Squared` still means `Rounded`.
- **Date/time picker icons**: `BitIconLocation.Left` -> `BitPlacement.Start`,
  `BitIconLocation.Right` -> `BitPlacement.End`.
- **BitDataGridColumn.Align** (**behavior**): the old `Left` / `Right` were already drawn logically
  (`flex-end` / `text-align: end`), so they map to `BitTextAlign.Start` / `BitTextAlign.End`.
  `BitTextAlign.Left` / `Right` are now **physical** and stay put in RTL - a column migrated as
  `Right` -> `Right` instead of `Right` -> `End` will no longer flip in RTL.
- **BitMapMarker**: `BitMapTooltipDirection.Auto` -> leave `TooltipPlacement` `null`. Any
  `BitPlacement` value other than `Top`, `Bottom`, `Left`, `Right` or `Center` also means auto.
- **BitVirtualize**: `BitVirtualizeScrollAlignment.Auto` -> `BitScrollAlignment.Nearest`.
- **BitMarkdown**: `BitMarkdownColumnAlignment.None` -> `null`.
- **BitChart**: `BitChartPosition.Chart` (reserved, never placed anything) is gone. Titles and legends
  placed `Left` / `Right` are now physical and keep their side in an RTL chart (**behavior**); the new
  `Start` / `End` placements put them beside the plot on the reading start / end, which is what the old
  `Left` / `Right` did, so migrate those as `Left` -> `Start` and `Right` -> `End` to keep a chart
  following the reading direction ([#13714](https://github.com/bitfoundation/bitplatform/issues/13714)).
- **BitTooltip** (**behavior**): the twelve corner values are now a side (`Placement`) plus an alignment
  along that side (`Alignment`). The new alignment lines the tooltip's edge up with the **same** edge of
  the anchor and lets it grow away from it, whereas the old corner values let the tooltip overhang the
  anchor past the named corner, so the closest equivalents are:

  | Old `Position` | `Placement` | `Alignment` |
  |---|---|---|
  | `Top` / `Bottom` / `Left` / `Right` | same name | `Center` (default) |
  | `TopLeft` / `BottomLeft` | `Top` / `Bottom` | `Right` |
  | `TopRight` / `BottomRight` | `Top` / `Bottom` | `Left` |
  | `RightTop` / `LeftTop` | `Right` / `Left` | `Bottom` |
  | `RightBottom` / `LeftBottom` | `Right` / `Left` | `Top` |

  `MirrorInRtl="true"` is replaced by using `Start` / `End` for the `Placement` and/or `Alignment`, which
  follow the reading direction.
- **BitSwipeTrap**: `BitSwipeTrapTriggerArgs.Direction` reports `BitPlacement.Top/Bottom/Left/Right`;
  code comparing against `BitSwipeDirection.*` or its numeric values must switch.

#### New values that are now accepted (not breaking, listed for completeness)

- BitPanel, BitCallout / BitDropMenu panel mode: `Left` / `Right` (physical) besides `Start` / `End`.
- BitSnackBar: the full `BitPosition` grid (`TopLeft`, `TopRight`, `Center*`, `BottomLeft`,
  `BottomRight`), not only the six `Top*` / `Bottom*` start/center/end values.
- BitTooltip: logical `Start` / `End` sides and alignments.
- BitDataGridColumn: physical `Left` / `Right` besides logical `Start` / `End`.

#### CSS (for apps that style the generated class names)

- **BitTooltip**: the corner classes `bit-ttp-tlf`, `bit-ttp-trg`, `bit-ttp-rtp`, `bit-ttp-rbm`,
  `bit-ttp-brg`, `bit-ttp-blf`, `bit-ttp-lbm`, `bit-ttp-ltp` are gone. The root now carries one side class
  (`bit-ttp-top`, `-btm`, `-lft`, `-rgt`, `-sta`, `-end`) plus one alignment class (`bit-ttp-ahc`, `-ast`,
  `-aen`, `-alf`, `-arg` for top/bottom; `bit-ttp-avc`, `-atp`, `-abm` for left/right/start/end).
- **BitDataGrid**: the end-aligned cell class `bit-dtg-right` was renamed `bit-dtg-end`; `bit-dtg-right`
  (and new `bit-dtg-left`) now mean physical alignment.
- New classes, no removals: BitPanel `bit-pnl-left` / `bit-pnl-right`, BitCallout `bit-clo-lft` /
  `bit-clo-rgt`, BitDropMenu `bit-drm-lft` / `bit-drm-rgt`, BitSnackBar `bit-snb-tlf`, `-trg`, `-blf`,
  `-brg`, `-cst`, `-cen`, `-clf`, `-crg`, `-ctr`, and BitChart's side classes of a title, subtitle or legend
  beside the plot, `bit-cht-lft` / `bit-cht-rgt` / `bit-cht-sta` / `bit-cht-end` (the 11.0 previews' `bit-cht-ttl-l`
  is gone again: `bit-cht-lft` says the same).

#### Internal-but-public members

- `BitSwipeTrap._OnKeyTrigger` (a `[JSInvokable]` callback) now takes a `string` instead of
  `BitSwipeDirection`. It is called only by the library's own script.

#### Known consumers in this repo that break

The Boilerplate template (`src/Templates/Boilerplate` then, now `src/Boilerplate` in [bitfoundation/bitfabric](https://github.com/bitfoundation/bitfabric)) is outside the BlazorUI edit boundary and was
**not** updated. These lines will fail to compile against this branch:

| File | Line | Use |
|---|---|---|
| `Boilerplate.Client.Core/Components/Layout/AppConsentBanner.razor` | 12 | `Position="BitPanelPosition.Bottom"` -> `Placement="BitPlacement.Bottom"` |
| `Boilerplate.Client.Core/Components/Layout/AppSnackBar.razor` | 7 | `BitSnackBarPosition.TopCenter` -> `BitPosition.TopCenter` |
| `Boilerplate.Client.Core/Components/Pages/Categories/CategoriesPage.razor` | 58 | `BitDataGridColumnAlign.Center` -> `BitTextAlign.Center` |
| `Boilerplate.Client.Core/Components/Pages/Dashboard/ProductsPercentageWidget.razor.cs` | 19 | `Position = BitChartPosition.Right` -> `Placement = BitPlacement.End` (keeps the pie legend on the reading end in Persian and Arabic) |
| `Boilerplate.Client.Core/Components/Pages/Management/OperationsPage.razor` | 217 | `BitTagShape.Circular` -> `BitShape.Pill` |
| `Boilerplate.Client.Core/Components/Pages/Products/ProductsPage.razor` | 60 | `BitDataGridColumnAlign.Right` -> `BitTextAlign.End` |
| `Boilerplate.Client.Core/Components/Pages/Products/ProductsPage.razor` | 67 | `BitDataGridColumnAlign.Center` -> `BitTextAlign.Center` |
| `Boilerplate.Client.Core/Components/Pages/Tenants/ManageAllTenantsPage.razor` | 49 | `BitDataGridColumnAlign.Center` -> `BitTextAlign.Center` |

(Paths are relative to `src/Templates/Boilerplate/Bit.Boilerplate/src/Client/`, now `src/Boilerplate/Bit.Boilerplate/src/Client/` in bitfoundation/bitfabric.)
