# Phase 5 - Bit.BlazorUI.Extras

The Extras components that handle large data, frequent updates or long documents. They gain from phases 1-3 like
everything else, but each also has structural problems of its own.

The draft covered only DataGrid, Chart, FullCalendar, InfiniteScrolling and seven smaller ones. This version adds the
six components added since (Kanban, Dashboard, TileLayout, BlockEditor, CodeEditor, DiffViewer) and the ones the draft
never read (VirtualKeyboard, RichTextEditor, MarkdownEditor, PdfViewer, Map, ImageViewer, ContextMenu, PhoneInput,
NotificationCenter, AppShell, TextRotator, Sortable). Reviewed and found clean: TextShimmer, ThemeSwitcher,
AccentColorSwitcher, AvatarGroup, MessageBox, CopyButton, ErrorBoundary, Flag, PopConfirm, and `Services/Markdown`
(every grammar regex is `[GeneratedRegex]`, emphasis uses the openers-bottom cache).

Paths are relative to `src/BlazorUI/Bit.BlazorUI.Extras/Components/`. Line numbers are from `e1d44412a4`. Impact:
**H** high, **M** medium, **L** low.

**Precedents in this package**: `Dashboard/_BitDashboardWidgetGate.cs` (render gate, a bare `IComponent`, key bumped per
parameter pass; tested with `RenderCount` in `BitDashboardTests.cs:179`); `ResourceTimeline/_BitResourceTimelineRenderGate.cs`;
`Sortable/_BitSortableItem.cs` (item isolation with a version) and `BitSortable`'s `IHandleEvent` (`BitSortable.razor.cs:22, 514`);
`Chart/Rendering/BitChartCategoryWidths.cs` and `DataGrid/Infrastructure/BitDataGridSortCache.cs` (memo by reference);
`FullCalendar/Views/YearView/_BitFcYearView.razor:74-88` (day buckets); `Virtualize/BitVirtualizePrefixSumTree.cs:44-75`
(O(n) build); `ImageViewer/BitImageViewer.ts:70-90` (zoom reports coalesced, one in flight).

**Measured already**: `BitDataGridPerf` (100k rows: render, sort, filter, scroll to end, group - `Tests/Performance/.../BitDataGridBrowserTests.cs`),
`BitFullCalendarPerf` (month and timeline-month render, next month), and the E2E budgets of the new components (Kanban
1,000 cards: a keyboard move under 150 ms, a search under 500 ms; Dashboard 50 widgets; TileLayout 100 tiles). What is
not measured is listed per section.

---

## X1. DataGrid

| # | Item | Where | Problem | Fix | Impact |
|---|---|---|---|---|---|
| X1.1 | Rows and cells render only when they changed | `DataGrid/_BitDataGridRow.razor:13, 74-95, 130-131, 181-279`; `_BitDataGridCell.razor:30-45` | rows and cells take `Grid` and `Item` (references) and the cell a new `ChildContent` fragment; no `ShouldRender`. Any grid render (selection, focus, a key, a resize move) re-renders rows × columns, each with `CellClass`, `CellTitle` (a second `GetFormattedValue`), `FrozenStyle`, `AppendStyle` chains, about 5 string concatenations per cell (`:88-89, 262-271`), `RowClass`/`RowStyle` per row (`RowHeightStyle`, `BitDataGrid.razor.cs:6137`, interpolated per row even under Virtualize). Every row binds `@ondrop` even with reorder off (`:13`) | a grid render version (data, columns, settings) plus per-row primitives (selected, editing, expanded, focused column) and a `ShouldRender` on row and cell; the cell builds its content from primitives; the per-column constant class/style parts precomputed per column version; `@ondrop` only with reorder. (The cell's focus check is already synchronous and allocation-free, `:63-72`.) | H |
| X1.2 | Cell and row handlers | `_BitDataGridCell.razor:21-25, 75-82`; `_BitDataGridRow.razor:4, 11` | every cell binds click, dblclick, contextmenu, focusin and keydown; click and contextmenu only forward; focusin acts only when `CellNavigationActive`; the row's keydown is inert unless `RowKeyboardToggle` | click only with `OnCellClick`, contextmenu only with `OnCellContextMenu`, dblclick only with its delegate or `IsCellEditMode`, focusin/keydown only when `CellNavigationActive` (`HasCellEvents` exists, `BitDataGrid.razor.cs:4599`); row keydown only with `RowKeyboardToggle` (check the reorder keys). Keep `ClickOnCellControl` semantics | H |
| X1.3 | Column resize in JS | `BitDataGrid.razor:551-559`; `.razor.cs:4195-4206` | `@onpointermove` → `OnResizeMove` → `StateHasChanged()` per pointer event, also when the width is clamped or unchanged; each move also re-runs `@Columns` (X1.6) | drag in `BitDataGrid.ts` on `--bit-dtg-template`, send the width on pointerup; failing that, one call per rAF and skip when `newWidth == ResizedWidth` | H |
| X1.4 | Client pipeline only when inputs changed | `BitDataGrid.razor.cs:1289-1302, 1803-1846, 1393, 2601-2604` | `inputsChanged` is always true in client mode (deliberate, `:1289-1295`), so every parent render runs search, filter, sort (keys read even on a cache hit, `Infrastructure/BitDataGridSortCache.cs:39`), aggregate, group (aggregating per group), `RebuildRowIndexMap` (a new dictionary of n), `ReconcileEditState`, `PruneStaleRowStateAsync` (a `HashSet` of every key) and, with `OnViewChange`, an O(n) export plus compare | skip when the `Items` reference and count, search, filters, sorts, groups and column version are unchanged; document `RefreshAsync()` for in-place edits (or an opt-out parameter); cache search text per item (`ConditionalWeakTable`, invalidated on edit). **Behaviour change**: an in-place mutation keeping the count no longer shows without a refresh - `BreakingChanges.md`, or opt-in | H for large `Items` |
| X1.5 | Quick search and filter boxes | `BitDataGrid.razor:49`; `.razor.cs:3085-3130, 3208-3225`; `Infrastructure/BitDataGridDebouncer.cs:18-43` | the typed box's callback has the grid as receiver, so `DebouncedSearchAsync` renders the whole grid twice per keystroke (at the debounce yield and when the superseded wait completes); the per-column filter boxes do the same | `RendersAfterEvents => false` (F1) or a receiver that does not render; render where `SearchAsync` applies the term (it does already) | M-H |
| X1.6 | `@Columns` re-runs on every grid render | `BitDataGrid.razor:7-10`; `BitDataGridColumn.cs:441-480` | every grid render re-invokes the `Columns` fragment: each column gets a parameter pass, `ResolvePath` walks the expression and joins a path string, and the app's `Property="r => r.X"` expression trees are rebuilt | render `ChildContent`/`Columns` behind a gate keyed on a counter bumped in the grid's `OnParametersSet` (the widget-gate pattern). Risk: a `Columns` fragment reading state changed without a parent render updates at the next parent pass | M |
| X1.7 | Per-cell O(columns) helpers | `.razor.cs:849-853, 4272-4278, 4607, 4635-4665, 4900-4913, 4978, 5560-5578, 5614-5618, 6246-6282` | `CellTabIndex` → `FocusedColumnRendered` → `ColumnVirtualizationActive`, and when grouped `NavigableRows` → `CurrentGroupedLayout` → `HeaderRowCount` per cell; `HeaderRowCount` (`HasFilterRow` = `VisibleColumns.Any(...)` with a delegate per call, `HasColumnGroups`) per row via `AriaRowIndex`; `FrozenOffset`/`FrozenEndOffset`/`FrozenStyle` walk the columns and build a string per frozen cell per row; `ResolveColSpan` is a linear `IndexOf`; `ParseInitialWidth` re-parses per call | compute per render, or cache beside `_columnSlotsCache` and invalidate in `InvalidateVisibleColumns` (`:935-939`) and on `ShowHeader`/`Filterable` changes | M |
| X1.8 | Property getter is a compiled `Expression` | `Infrastructure/BitDataGridPropertyAccessor.cs:261, 282` | `Compile()` runs System.Linq.Expressions' interpreter under Native AOT (allocating per call) and a `DynamicMethod` the Mono interpreter runs on WASM; it is the read behind cell text, tooltip, search, filter, sort keys, aggregate and group | when `!RuntimeFeature.IsDynamicCodeCompiled`, read through `PropertyInfo` getter delegates (chained for nested paths, same null guard), or offer a typed value selector. **Measure first** on WASM and Native AOT | M (H on AOT?) |
| X1.9 | Selection label | `_BitDataGridRow.razor:58-69, 170-179` | built only with a select column (done); left: `VisibleColumns.FirstOrDefault(c => c.RowHeader)` + `GetFormattedValue` + `string.Format` per row | cache the header column per column version | L-M |
| X1.10 | Filter operands | `Infrastructure/BitDataGridDataProcessor.cs:334-372, 416, 507-536` | `TryCoerceToValueType` re-parses the operand per row; a malformed programmatic operand throws and catches per row; `In`/`NotIn` allocate a list per row and a descriptor per member; `TryToDecimal` throws per non-convertible value in Sum/Average | pre-coerce once per filter per column type; no exceptions on the row path | L-M |
| X1.11 | Infinite batches | `.razor.cs:2270-2278`; `BitDataGrid.razor:426-429` | each batch re-aggregates every accumulated row and rebuilds the row map; without Virtualize all loaded rows re-render | `TryAdd` from the old count; incremental Sum/Count/Min/Max (Average from both). `_view` keeps its reference, which the focus cache keys on (`:4619-4632`) | L-M |

**Not measured.** A parent re-render with the same `Items` (X1.4); typing in the quick search (X1.5); a selection click
and an arrow key (X1.1, X1.2); a column-resize drag (X1.3); a non-virtualized page of 100 rows × 20 columns with frozen
columns (X1.7); an In-filter (X1.10); infinite batches (X1.11); a Native AOT / WASM-AOT run (X1.8).

**X1.1, X1.2, X1.4, X1.5 status (2026-12-20): implemented in the working tree, not merged** (see PROGRESS.md).
- X1.2 as written: a cell binds click with `OnCellClick`, contextmenu with `OnCellContextMenu`, dblclick with
  `OnCellDoubleClick` or the Cell edit mode, focusin and keydown with cell navigation (keydown also while its row is
  edited, for the Escape that cancels it); a row binds keydown as the keyboard toggle of its detail and drop with
  reorder. The callbacks are made once per cell or row. A grid of 100 x 8 binds 240 handlers instead of 4,440.
- X1.5 through F1's `SkipEventRender`: a keystroke in the search or a filter box, and a wait a later keystroke
  superseded, renders nothing; `SearchAsync` / `SetFilterAsync` render when the term or the filter applies.
- X1.1 without the per-column precomputed strings: the grid keeps a version of everything its rows and cells read
  (`RowsRenderVersion`: settings, columns and their layout, the data view and a data version `RefreshAsync` and a
  committed edit move, the edit under way, the culture), moved also by any parameter pass while a template or a
  selector draws part of a row (the Dropdown rule). A row renders when it moved or its own state did (selection,
  edit and its state, detail and tree node, position, tab stop, a focus request); a cell likewise. The state a
  component rendered with is noted as its markup is drawn, not when `ShouldRender` is asked (that is when a render is
  queued). A selection click renders 1 row instead of all, an arrow key 2 rows and 2 cells.
- X1.4 with the in-place-edit rule (maintainer, 2026-12-20, as for BitDropdown): a client grid works its view out
  again for another `Items` reference or count, another parameter the view is made with, or another culture; an item
  edited in place shows after `RefreshAsync()`. Entry in `BreakingChanges.md`. The per-item search-text cache was not
  done. A no-op parent render of 100 x 8 costs 37.5 KB and 3 components instead of 1,386 KB and 903.

**X1.3, X1.6-X1.11 status (2026-12-22): done in the working tree or dropped, not merged** (see PROGRESS.md, whose lines give the reason of each drop).

---

## X2. Chart

| # | Item | Where | Problem | Fix | Impact |
|---|---|---|---|---|---|
| X2.1 | Rebuild the scene only when inputs changed | `Chart/BitChart.razor.cs:219-238, 568-574, 600-632, 686, 776` | `OnParametersSet` calls `Recompute()` (`new BitChartRenderer(...).Render()`) unconditionally; all nodes are new, so every primitive re-renders. Sharpest case: `NotifyHover` invokes `OnElementHover`, the parent re-renders and the scene is rebuilt per hover; with `OnZoomChange` bound, `AfterZoom` rebuilds twice per wheel notch | an input signature taken **before** the rebuild: `Config`/`Data`/`Options` references, `Type`, each dataset's data reference and count, labels reference and count, the hidden state, the measured size, `AxisRanges`, culture/strings. `Refresh()`'s docs already require it for in-place data (`:470-475`), so gating matches the documented contract | H |
| X2.2 | Hover without a full re-render | `BitChart.razor:97-128, 387-396`; `BitChartSvgPrimitive.razor:64-65`; `.razor.cs:708-744, 790+, 1345` | enter/leave on every element and hit band re-renders the whole SVG with 3-4 new lambdas per element; moving between adjacent elements renders twice and flashes no hover; `RepresentativeOf` is a linear `FirstOrDefault`, `BuildHover` a LINQ `Where` over all elements; legend handlers always bound. Past 1,000 indexes no hit bands are drawn (`Rendering/BitChartRenderer.Cartesian.cs:324`), so on a long series only the point markers react, each with its own handlers (baseline: 60 marker hovers over a 10k-point line, 90.6 MB on Server, 295 s on WebAssembly) | `BitChartSvgPrimitive.ShouldRender` false for the same `Node` reference (pays off once X2.1 stops rebuilding nodes); the hover overlay and tooltip in a child component; best: hit-test in JS and send one throttled index; band index → element precomputed in the scene; legend handlers only with `HighlightOnHover` | H for dense charts |
| X2.3 | Pan, zoom, pinch, drag box in JS | `Chart/BitChart.ts:104, 147, 163, 170`; `.razor.cs:317-359, 416-429, 568-574` | each pointermove or wheel invokes `OnWheelZoom`/`OnPinchZoom`/`OnDragMove`/`OnPan` with no rAF; `AfterZoom` runs a full `Recompute()`; `OnDragMove` re-renders the chart to move the drag box | accumulate deltas in JS, one call per rAF with one in flight; draw the drag rectangle in JS | H |
| X2.4 | Path strings | `Chart/Rendering/BitChartSvg.cs:8-12`; `BitChartRenderer.Series.cs:376-378, 433-446, 649-656, 927-974, 1013-1021`; `BitChartRenderer.Circular.cs:361-400` | `N()` allocates a string per coordinate (the interpolated `Append` itself does not); the Circular `M/L/Q/A` helpers return a full string each | `AppendN(StringBuilder, double)` through `ISpanFormattable.TryFormat` into a stack buffer, invariant culture, same rounding | M |
| X2.5 | Primitive attribute strings | `BitChartSvgPrimitive.razor:6-94` (every numeric attribute through `N()` per render); `:76-77` (`PolyPoints`: `string.Join` + LINQ per render); `Rendering/BitChartSvgPolygon.cs:5` (`Points` a public mutable field) | precompute the attribute strings on the nodes in the renderer; store the points string in an internal field set by the renderer (Radar builds it at `BitChartRenderer.Radar.cs:139`) | L-M |
| X2.6 | Tooltip payload per element | `Rendering/BitChartTooltipInfo.cs:7-14`; built at `BitChartRenderer.Series.cs:269, 804`, `Circular.cs:126, 238`; `BitChartDataElement.cs:26` | 4 lists and a hover shape allocated per element per `Recompute`; `BeforeBody`/`AfterBody`/`Footer` are only filled on the combined tooltip | lazy `??=` getters. (Side issue, not perf: `BuildHover`'s `combined.Items[i].Color = lc` mutates the scene's own items, since `AddRange` shares them) | L-M |

**X2.1, X2.2, X2.3 status (2026-12-21): implemented in the working tree, not merged** (see PROGRESS.md). X2.1 as written:
the scene is built again only when a parameters pass hands in another reference or count of what it is drawn from, or a
dataset's `Hidden` changes; a change in place needs `Refresh()`, which `BreakingChanges.md` says. X2.2 in part: a
primitive draws again only for another node, the handlers of every element and hit band are made once per scene (a
lambda in the markup was a new handler to the renderer on every render: every hover re-registered and sent all of
them), and the legend renders only when its highlight changes (F1). The hover overlay as a child component and the
hit-test in JS are not done: a hover still renders the chart's markup, its thousands of element wrappers diffed to
nothing. X2.3 in part: the pan, the pinch and the wheel's notches reach .NET once a frame, one call in flight
(`OnWheelZoomSteps`, the notches summed), and the drag box is drawn by the script on a rect the chart renders hidden for
it; a zoom still rebuilds the scene, about 2.6 s for 10k points on the WebAssembly interpreter. 10k points, a render of
the page once the chart has settled: 0.9 KB instead of 2.9 MB over Server, 0.87 s instead of 5.0 s on WebAssembly; 20
marker hovers: 88 KB instead of 26-32 MB, 16.9 s instead of 92.6 s; 10 wheel notches over Server: 6.3 MB instead of
21.5 MB.

The tooltip transition of `left`/`top` is S1.11 in `07-css.md`.

**Not measured.** No Chart page exists in `Tests/Performance`. Add a dense chart (10k points): render, a hover sweep,
wheel zoom, a pan, and a parent re-render with the same data.

**X2.4-X2.6 status (2026-12-22): done in the working tree or dropped, not merged** (see PROGRESS.md, whose lines give the reason of each drop).

---

## X3. FullCalendar

| # | Item | Where | Problem | Fix | Impact |
|---|---|---|---|---|---|
| X3.1 | Week/day slots don't re-render the view on hover | `FullCalendar/Views/DayWeekView/_BitFcWeekView.razor:112-135`; `.razor.cs:48-49, 91-109, 192-216, 356-364, 383-391`; `_BitFcDayView.razor:57-69` | about 672 slots with 9 handlers each; `mouseenter` re-renders the whole view on every boundary even when not selecting (a no-op that still renders); per slot two `ToString("F4")`, `SlotElementId`, `SlotTabIndex` (`IsSlotInGrid` with `Array.IndexOf` and a column loop), `OffHoursClass`, `HourSlotAriaLabel` - which calls `State.DescribeBackground`, a LINQ scan of the background events (`Services/BitFullCalendarState.cs:1071-1078`), so O(slots × background events) | mouseenter only while `_selectionAnchor != null` (mouseup stays while `CanSelectRange`); cache per-slot strings (the top/height percentages are constant per slot index); describe the background once per day; best: track the selection in JS | H |
| X3.2 | Bucket events by day once per state change | `Views/MonthView/_BitFcMonthView.razor:5-7`; `_BitFcDayCell.razor:6`; `Services/BitFullCalendarHelpers.cs:1479-1575`; `BitFullCalendarState.cs:1454-1461` | each render concatenates, sorts and positions all events; each of 42 cells filters the full list; non-recurring events are never narrowed to the visible range (`ExpandForCurrentRange` returns `_allEvents`) | a `Dictionary<DateOnly, List<...>>` per state change, each cell given its own list; positions cached on (state version, month, settings); pre-filter to the visible range. Precedent: the year view | H for big event lists |
| X3.3 | Week/day grouping | `_BitFcWeekView.razor:97-99`; `_BitFcDayView.razor:6-11` | `SingleDayEvents.Where(...).ToList()` 7 times plus `GroupEvents` per day per render | bucket once, cache the grouped layout | M |
| X3.4 | Parameter passes | `BitFullCalendar.razor.cs:524`; `BitFullCalendarState.cs:1224-1242, 1478+`; `_BitFcBody.razor.cs:46-60` | a new color scheme every pass; `NormalizeEventIds` + `ApplyFilters` (re-checking recurrence, allocating lists) even when the events match; the body rebuilds three lists (one a pure copy) on every state change, drag start and end included | gate on an events version (reference + count), reuse the scheme when `EventColorOptions` is the same, stop copying `_timelineEvents` | M |
| X3.5 | Drag handlers | `Views/MonthView/_BitFcDayCell.razor:30` (`.razor.cs:142`); timeline views `_BitFcTimelineDayView.razor:145`, `_BitFcTimelineWeekView.razor:209`, `_BitFcTimelineMonthView.razor:94, 139` | the month cell binds `@ondragover` to an **empty** method: dragover fires about every 50 ms, each a round trip and a cell render (with `GetMonthCellEvents` over all events); the timeline views re-render the whole timeline per cell crossed in a drag | delete the month handler, keep `@ondragover:preventDefault="true"` (as the week view, `:128`); timeline `dragenter` only while `State.IsDragging` (check that a drag start re-renders them). `DragDrop/_BitFcDroppableArea` is used nowhere - delete it | H on Server while dragging |
| X3.6 | Every state change re-renders the whole calendar | `BitFullCalendar.razor.cs:428-440, 933-952`; `_BitFcBody.razor.cs:46-50` | `HandleStateChanged` → `StateHasChanged`, and the 10 unfixed cascades (R6.2) re-render every consumer - event blocks, day cells, badges - on drag start/end and every change | fixed cascades plus targeted notifications, or version gates on cells and blocks | M (structural; consumers rely on the cascade re-render) |
| X3.7 | Event resize | `FullCalendar/BitFullCalendar.ts:159-175, 293` | `OnResizeMove` once per frame even when the minute delta is unchanged, no in-flight guard | send only on a change, one in flight | L-M |
| X3.8 | Timeline month | `Views/TimelineMode/_BitFcTimelineMonthView.razor:28-29, 84-99`; `.razor.cs:242, 245-250`; `Helpers.cs:1314-1352` | `GroupEventsByResourceForMonth` (sorting per resource) every render; 5 lambdas per cell over ~50 × 31 cells; `DescribeBackground` per cell; `OnDragEnter` renders on every dragenter, child elements and external drags included | cache per (events version, month, resources); skip when (row, day) is unchanged or no drag is active | M |
| X3.9 | Day view clock | `_BitFcDayView.razor.cs:204-214` | a one-minute timer re-renders the whole day view | render only when the "now" line moved to a new slot or the happening-now set changed | L |

**X3.1, X3.2 status (2026-12-21): implemented in the working tree, not merged** (see PROGRESS.md). X3.1: the slots of
the week and day views, and the grid's own release and exit, hear the pointer only while a range is being picked (a
callback with neither a receiver nor a delegate is left out of the markup - a null delegate is not); each slot's
handlers are made once, not with every render; the slots' top and height are written once per render. The per-slot
labels and `DescribeBackground` are left: with the hover gone, they are paid on real renders only. X3.2: the month works
its cells' events out once per change of its lists, month and settings (`GetMonthCellEventsByDay`, each day's list what
`GetMonthCellEvents` answers for it), hands each cell its own (`_BitFcDayCell.CellEvents`), and lays out only the events
on its grid. 5k events: 48 slots swept send nothing instead of 4.78 MB over Server, no long task instead of 5.4 s on
WebAssembly; a month renders in 143 ms instead of 197 ms on the server and 0.69 s instead of 1.49 s on WebAssembly, the
next month in 38-43 ms instead of 84 ms and 0.80 s instead of 2.27 s.

**X3.5 status (2026-12-21): the handlers done in the working tree, not merged** (see PROGRESS.md). The month cell keeps
`@ondragover:preventDefault` alone, and the timeline cells hear `dragenter` only while one of the calendar's events
is dragged (a callback with neither a receiver nor a delegate when not). 20 `dragover` events over a month cell sent
40 frames over Server and send none. `_BitFcDroppableArea`, used nowhere, is deleted (2026-12-22), with the `drag-over`
style only it used and its entry in `BreakingChanges.md`.

**Not measured.** Week/day view render and a pointer sweep over the slots (X3.1); a parent re-render with the same
events (X3.4); a drag across month cells and timeline cells (X3.5, X3.8).

**X3.3, X3.4, X3.6-X3.9 status (2026-12-22): done in the working tree or dropped, not merged** (see PROGRESS.md, whose lines give the reason of each drop).

---

## X4. InfiniteScrolling (M-H for long feeds)

- **Where.** `InfiniteScrolling/BitInfiniteScrolling.razor:40-47, 52-67`; renders at `.razor.cs:449, 484, 519, 554`.
- **Problem.** Every accumulated item re-renders twice per page load (`_isLoading` on and off), with no virtualization:
  after 50 pages of 20, each load renders 1,000 templates twice.
- **Fix.** Render each loaded page as a child gate keyed by page, `ShouldRender` false once rendered (the
  `_BitResourceTimelineRenderGate` / `_BitSortableItem` pattern); offer a virtualized mode on `BitVirtualize`; at the
  least, document `MaxItems` (`:316`).

**X4 status (2026-12-22): done in the working tree or dropped, not merged** (see PROGRESS.md, whose lines give the reason of each drop). Each item renders behind a gate of its own, in the keyed, the feed and the plain mode alike; `MaxItems` is what bounds a long feed.

---

## X5. The rest of the draft's list

| # | Component | Item | Impact |
|---|---|---|---|
| X5.1 | CommandPalette | Hovering a row usually changes the index, so its render is warranted; the waste is the no-op path (`DisablePointerSelection`, a suspended pointer selection, the same row): set a skip flag there and fold it into `ShouldRender` (`.razor.cs:467, 1340-1352`); don't bind `onmouseenter` with `DisablePointerSelection`, nor `oncontextmenu` (`.razor:423`) without an action panel. `cmd.Kind.ToString().ToLowerInvariant()` per row (`.razor:419`) → a static map. `c.With(b => b.Group(source.Name))` re-clones source results per recompute (`.cs:2924`) | M |
| X5.2 | AccordionList | Items re-render on every list render: `_BitAccordionListItem.OnParametersSet` resets `_skipRender` (`.razor.cs:41-60`) - add a version. `RefreshOptions` renders every option (`BitAccordionList.razor.cs:1550-1559`). `FindItem` is linear and reads keys by reflection for custom items (`:1600-1603, 1873-1892`), O(K·N) in the orphan sweep (`:523`) → a key dictionary | M |
| X5.3 | ResourceTimeline | The overlay is gated already. Left: on each rows report every resource row renders (`BitResourceTimeline.razor:44-46`), and the engine maps and `JSON.stringify`s all rows on every report check (`BitResourceTimelineEngine.ts:6814-6835`; reports on zoom ticks with stack/collapse, `:2310-2320, 2740-2744`) → report and render the visible window plus spacer offsets; compare rows with a version counter. `OnViewChanged` is sent once per frame while scrolling or zooming and dropped in .NET without a handler (`Engine.ts:2388, 8595-8604`; `.razor.cs:1375`) → a `viewChanged` flag in the config, as hover is gated on `tooltipTemplate` (`Engine.ts:6304`). The theme watchers are J7.1 | M |
| X5.4 | Virtualize | Over the 600-entry cap every window load sorts all cached keys (`BitVirtualize.razor.cs:1556-1567`) → trim outward from the window. `ReseedTreeFromKeys` (`:1643-1690`) could use the O(n) `Reset` (`BitVirtualizePrefixSumTree.cs:44-75`) | L |
| X5.5 | CountryPicker, TimeZonePicker | The full list (~250 / ~420 rows) re-renders per keystroke and arrow key (`BitCountryPicker.razor:229-266`, `BitTimeZonePicker.razor:232+`) → a row component with `ShouldRender` on (selected, active), or virtualize. Search: `InvariantCultureIgnoreCase` (`Flag/BitCountrySearch.cs:77, 85, 154`), the term re-split per country (`:148`), a split and array concat per zone (`TimeZonePicker/BitTimeZoneList.cs:489-500`) → hoist the term split, precompute the words per zone | L-M |
| X5.6 | MarkdownViewer | Parsing is gated on its inputs (`BitMarkdownViewer.cs:240-283`). Left: no `ShouldRender`, so `BuildRenderTree` (`:466-517`) walks the whole AST on every parent render (BitMarkdownEditor's preview pays it on every caret move, X7.3) → a `ShouldRender` comparing the parse inputs and the root inputs (builder values, attributes, `Dir`, `AriaLabel`, `TabIndex`, `Inline`, renderer/template references). Any change to `Markdown` re-parses the whole source, O(n²) when streaming → an append path (Bit.BlazorUI.AI's incremental parser is a design precedent only; Extras cannot reference AI) | M |
| X5.7 | NavPanel | `SearchNavItems` reruns on every parent render while a search is active (`BitNavPanel.razor.cs:895-899`, deliberate) and returns a new list, so BitNav gets new `Items` each pass (`:1208-1233`) → cache by (Items reference, count, term); an in-place edit keeping the count is then missed | L |

**X5.6 status (2026-12-21): the `ShouldRender` implemented in the working tree, not merged; the append path not done**
(see PROGRESS.md). The viewer keeps what it last drew from - the document, whether its task boxes are wired, the address
its in-page links are written against, its id, class and style strings, `Dir`, `AriaLabel`, `TabIndex` and a copy of its
splatted attributes - and renders only when one of them changed; a new source or pipeline parses a new document, and
`Inline` is in the class. A template is a new delegate on every pass and may read the page, so a viewer with one still
renders on every pass, as Blazor renders any component handed a `RenderFragment`; `OnParsed`, which may rewrite the tree
after an await, moves a version the key reads. `BreakingChanges.md` says that a tree changed in place elsewhere now shows
with the next of those changes. The whole source is still parsed again on every change: the MarkdownEditor's preview of
300 lines pays some 110 ms of the WebAssembly interpreter per report, which only the append path (or an incremental
parse) takes away.

**X5 status (2026-12-22): done in the working tree or dropped, not merged** (see PROGRESS.md, whose lines give the reason of each drop).

---

## X6. Components added since the draft

### X6.1 Kanban (`Kanban/`)

Already right: paging per column (`ItemsPerColumn`), stable cell lists refilled only when their cards change, stable
selection collections, drag in BitSortable's JS.

| # | Item | Fix | Impact |
|---|---|---|---|
| X6.1.1 | The whole board re-renders after callbacks that changed nothing: `HandleEndAsync`'s early returns (`BitKanban.razor.cs:763, 765, 772`), `HandleColumnStart` (`:838`), `HandleSelectionAsync` on every card click with `MultiDrag` (`:578-590`). Each re-renders every cell's BitSortable (a `List` reference and new lambdas, `BitKanban.razor:289-293`), and every sortable every card | `RendersAfterEvents => false` (F1, as BitSortable); render explicitly in `ToggleAsync`, `ShowMore`, `HandleSearchAsync` and the success/cancel paths of `HandleEndAsync` (`:759, 824` already do) | H fully drawn, M paged |
| X6.1.2 | Cards not isolated (`BitKanban.razor:271-293` has no `IsolateItems`); the card template delegate is rebuilt per render when `ItemTemplate` is null or `HasFocusTargets` (`.razor.cs:404, 411-427`), defeating `_BitSortableItem`'s reference check | pass `IsolateItems`; cache `CardTemplate`/`EffectiveItemTemplate` until `ItemTemplate`, `ItemLabel` or `HasFocusTargets` change. Needs X6.7.1 for full-board renders. A template showing a card's position goes stale until the drop | M-H |
| X6.1.3 | Search re-filters and re-renders per keystroke: the search box is `Immediate` with no debounce (`BitKanban.razor:22-28`); `Distribute` runs `ItemLabel` + a culture-aware `IndexOf` per card (`.razor.cs:440-446, 690-693, 875-883`) | a 150-200 ms `DebounceTime` (or expose one); cache each card's label per pass | M |
| X6.1.4 | Drop is O(target × Items): `IndexIn` over `Items` per card of the block, and `Take(first).LastOrDefault` evaluating it for every card before the drop point (`.razor.cs:775-783`) | one `Dictionary<TItem, int>` index after removal, or walk `target` backwards | L-M |
| X6.1.5 | Counts and classes per render: `TotalOf`/`CountOf` iterate `LaneKeys` (a `Select` iterator) for every header, body, footer and lane cell (O(L²·C), `BitKanban.razor:94, 128-129, 154, 176, 246`); `ColumnLook`/`Join`/`LaneFragment` arrays and LINQ joins per cell; five ClassStyles objects and a new `BitSortableStrings` per pass (`.razor.cs:359-376`); per-cell `HashSet`s in `SyncSelection` per pass (`:563-574`) | totals once in `Distribute`; cache the styles and strings until their inputs change | L |

### X6.2 Dashboard (`Dashboard/`)

Already right: per-widget render gates (`_BitDashboardWidgetGate.cs:96-106`), a button key bumped only on strings/
classes/styles, breakpoint bands reported in rAF, renders without a parameter pass on a band change.

| # | Item | Fix | Impact |
|---|---|---|---|
| X6.2.1 | `_renderKey++` on every pass (`BitDashboard.razor.cs:331`): with `@bind-Widgets`, every move/resize/hide/add echoes back through the page and re-renders all headers and contents | opt-in: a parameter saying the templates read only the widget, or an echo flag skipping the bump when the next pass carries the same `Widgets` reference and unchanged scalars. A template reading page state changed in `OnWidgetResize` would go stale - hence opt-in. Budgets already pass | M |
| X6.2.2 | Per pass: the `Kinds` dictionary rebuilt and an O(K²) `_addButtons` clean-up (`:340-345`), breakpoints through `GroupBy`/`OrderBy` (`:354`), a new `_layoutClasses`; an `int[]` per render in `WatchWidthAsync` (`:456-457`) | cache by reference | L |

### X6.3 TileLayout (`TileLayout/`)

Already right: a pointer resize snaps in JS and calls .NET once at pointerup; keyboard steps pipelined; setup once.

| # | Item | Fix | Impact |
|---|---|---|---|
| X6.3.1 | Tiles not isolated (`BitTileLayout.razor:15-33`): every sortable-only render re-renders every tile - header, the app's template, the resize button with `LimitsOf` and a `string.Format` (`:45-79`) | `IsolateItems="true"` (nothing in `TileFragment` depends on position) | M-H past 100 tiles |
| X6.3.2 | Each resize step re-renders the whole layout (`_ResizeTile` → `StateHasChanged`, `.razor.cs:371-373`), and BitSortable bumps its version on the parent's render, so all tiles render even with X6.3.1 | the live region in a tiny child; JS writes the tile's `data-bit-tly-cols`/`-rows` (it already applies the spans, `BitTileLayout.ts:46-49, 176`), the model changing through `SetSpans` first; or X6.7.1 | M |
| X6.3.3 | `getComputedStyle(grid)` per pointermove after writing (`BitTileLayout.ts:126-131, 139`) | read the cell metrics once at pointerdown; optionally rAF | L-M |
| X6.3.4 | `Place()` on every announcement, O(N·rows·cols); Dense restarts at (0,0) per tile (`.razor.cs:274-340, 300`) | stop once the places are found; a first-free-cell pointer for Dense | L |
| X6.3.5 | A no-op drag end re-renders (`HandleEndAsync`, `:397`) | F1 | L |

### X6.4 BlockEditor (`BlockEditor/`)

Already right: uncontrolled text hosts seeded once; `OnText` sends one block's html, debounced 400 ms; rAF-throttled
and de-duplicated selection reports; an immutable document with structural sharing and a capped history; `Sync`
rewrites only the hosts whose rev changed.

| # | Item | Fix | Impact |
|---|---|---|---|
| X6.4.1 | No render boundary per block: `RenderBlocks` runs inline over every block (`BitBlockEditor.razor:273-437`), with `HostLabel` twice (a `string.Format` each), placeholders, styles, `ImageMarkup` and `CountBlocks` refilling two dictionaries per render. Triggers that change no block: the selection toolbar showing or moving (~60 renders/s during a mouse selection, `Format.cs:38-49`), the link and image panel fields bound `oninput` (`:138-139, 203-227`), the slash-menu filter, menus, announcements, each block drag-over (`Drag.cs:57-68`), and the echo of each debounced `OnText` through `ValueChanged` (`.razor.cs:222-231, 614-632`) | quick: a `ShouldRender` skipping the internal `Value` echo; the toolbar, link, image and slash panels as child components (or bound on change). Structural: a gate per block keyed on its reference, rev, selected/dragged/selecting/editable/menu flags, position/count/level, and a chrome key for `Classes`/`Styles`/`Strings`/`BlockTypes`/`Placeholder`. "Position X of N" in `HostLabel` means structural edits still render every block | H for documents of hundreds of blocks |
| X6.4.2 | The HTML sanitizer runs for every image block on every render (`ImageMarkup`, `.razor.cs:834-838`, from `:288`) | cache by block reference | M |
| X6.4.3 | `BitBlockEditorHistoryState.Size` walks the whole document per capture (`History.cs:7-20`; every debounced text report and command) | lazily on commit, or incrementally from the changed block | L-M |
| X6.4.4 | `Clip` serializes the selection to Markdown and HTML on every selection change (`Blocks.cs:192-203`, into DOM attributes `:45-46`) | the copy needs the data synchronously (`:31-32`); building it in JS from the DOM would keep that. Low priority | L-M |

**X6.4.1 status (2026-12-21): implemented in the working tree, not merged** (see PROGRESS.md). The blocks render behind
a gate (`_BitBlockEditorBlocksGate`, opened from C#: in the markup, the Razor compiler takes an internal component written
in C# for an HTML element - `_BitResourceTimelineRenderGate` is one, and gates nothing) keyed on the document, a host's
text written again, the selected blocks, the block menu, the dragged block, the parameters the blocks read (`Disabled`,
`ReadOnly`, `Placeholder`, `Classes`, `Styles`, `Strings`, the types) and a count of the parameters passes but the echo
of a report - which counts all the same while an app's type has a view, since that may read what the page changed for the
report. Typing makes a new document per report; the blocks drawn for the one before stand for it, since the script holds
the text. So neither the echo of a typed report nor the toolbar, a panel's field, the slash filter or an announcement
draws a block. The echo still renders the editor's chrome: a `ShouldRender` skipping it would have to see the pass's
parameters, which the generated `SetParametersAsync` keeps to itself. Not done: a gate per block (a structural edit draws
them all, as "block X of N" changes with it anyway). 300 blocks, six typed reports: over Blazor Server 0.9 KB received
instead of 139 KB; on WebAssembly 33 ms of .NET work instead of 281 ms.

### X6.5 CodeEditor (`CodeEditor/`)

Already right: no .NET event handlers; edits sent as debounced deltas (streamed past a cap); lines windowed when not
wrapping; incremental tokenizing in 8 ms slices; capped matches and completions; diagnostics sent only on a change.

| # | Item | Fix | Impact |
|---|---|---|---|
| X6.5.1 | Word wrap: `measure()` writes `numbers[k].style.height` and reads `lines[k].offsetHeight` in one loop - a forced layout per line - on every edit and resize (`BitCodeEditor.ts:496, 1190, 1654-1658`) | read all heights, then write; or lay the gutter out with CSS grid rows shared with the lines | H with wrap and a few hundred lines |
| X6.5.2 | No windowing while wrapping (`:716-717`): the whole document is in the DOM | window wrapped lines with estimated heights corrected in view; a design change - note it as a known limit until then | M |
| X6.5.3 | With search open, every edit re-runs the whole regex search synchronously (`:1196-1201, 2316-2334`) | shift matches outside the edited lines and rescan the affected ones; full scan for multi-line regexes, deferred to idle | M |
| X6.5.4 | `lineAt` sums line lengths from 0, several times per keystroke (`:1034-1043`, called at `:1071-1072, 1663, 3601-3704`) | a prefix array of line starts invalidated from the first edited line, binary search | L-M |
| X6.5.5 | `markFolds` rebuilds the fold map and runs `foldLines` on every edit (`:1170, 3893-3907`) | shift the map as `apply` does for `gutterFold` | L |
| X6.5.6 | .NET applies a batch's edits with a `string.Concat` of the whole text per edit (`.razor.cs:697-707`): 100 carets on 1 MB copy ~100 MB | one `StringBuilder` pass for ascending non-overlapping edits | M with multi-caret |
| X6.5.7 | Every pass (after every edit batch, through the parent) builds key strings: the key bindings array, `OptionsKey` (`string.Join` of fold ranges, `:728`), `DiagnosticsKey` (over every diagnostic, `:623`) | compare references, then a `HashCode` over content | L |

**X6.5.1 status (2026-12-21): implemented in the working tree, not merged** (see PROGRESS.md). `measure` reads every
line's height first, then writes the numbers whose height differs. 500 wrapped lines resized so that every one rewraps:
3.5 ms instead of 76 ms a resize in Chromium; a keystroke that rewraps nothing cost about 1 ms before and after. The CSS
grid gutter was not needed.

### X6.6 DiffViewer - `BitDiff` (`DiffViewer/`)

Already right: linear-space Myers with the middle snake, common ends cut, unique elements pruned, reused buffers, a
`MaxCost` budget with cancellation, a capped word diff, bounded slides. No O(n²) path in the line diff.

| # | Item | Fix | Impact |
|---|---|---|---|
| X6.6.1 | `MaxCost` doesn't bound the word diffs: each change gets up to 1M of its own (`BitDiffWords.cs:49`, per span from `BitDiff.cs:62-75`), so total work is spans × 1M on top of the line diff | one budget shared across spans (the line diff's remainder, or a separate total); when it runs out, no word ranges (as today per span); document it | M worst case |
| X6.6.2 | A `Substring` per token as a dictionary key (`BitDiffWords.cs:100, 122-124, 161, 165`) | `Dictionary.GetAlternateLookup<ReadOnlySpan<char>>` (net10+) | L |
| X6.6.3 | Guidance for the coming BitDiffViewer: `Compare` is synchronous CPU work, up to 10M steps by default plus X6.6.1 | compute off the render path (`Task.Run` on Server; a lower `MaxCost` or yielding on WASM, cancelled on parameter change); cache the result by (original, modified, options); virtualize the lines | M (prospective) |

### X6.7 Sortable (`Sortable/`)

Already right: `IHandleEvent`, item isolation, drag-over sent only on an index change with one call in flight,
auto-scroll in rAF.

| # | Item | Fix | Impact |
|---|---|---|---|
| X6.7.1 | `_parametersVersion++` on every `OnParametersSet` (`BitSortable.razor.cs:473`), so any parent render re-renders every isolated item - which limits X6.1.2 and X6.3.2 | bump only when a template-affecting parameter changed (the template reference, item label, classes/styles) | M |
| X6.7.2 | `IsolateItems` is off by default (`:214`), so every drag step re-runs every template | a docs/demo nudge for heavy templates; consider the default for the next major | L |

**X6 status (2026-12-22): done in the working tree or dropped, not merged** (see PROGRESS.md, whose lines give the reason of each drop).

---

## X7. Components the draft never covered

| # | Component | Item | Fix | Impact |
|---|---|---|---|---|
| X7.1 | VirtualKeyboard | In value mode (the default without a target), every key re-renders the whole keyboard and re-sends the whole key table: `OnValue` stores `_lastJsSeq`, which is part of `ScriptState` (`BitVirtualKeyboard.Script.cs:106-120, 365-381`), so the state differs per key, the payload version bumps, every key of every layer re-renders with its strings (`BitVirtualKeyboard.razor:26-88`), `update` re-serializes all keys (`Script.cs:397-413, 452`) and the TS re-walks every key and measures (`BitVirtualKeyboard.ts:195-286, 1233-1236`) - though the TS reads `valueSeq` only when `setValue` is true (`:206`) | put `Value`/`ValueSeq` in the state only when `Value != _lastJsValue`; send keys, dead keys and layer names only when `KeysVersion` changed, the TS keeping the previous table otherwise | H |
| X7.2 | RichTextEditor | Every `selectionchange` (every typed character, arrow key, many per drag) sends a ~35-field state (`BitRichTextEditor.ts:146-162, 3189, 3201-3268`) and re-renders the whole editor - ~50 toolbar buttons with lambdas plus LINQ in `OrderedToolbarIds` (`Toolbar.cs:44-65`) - unconditionally (`.razor.cs:533-541`), and the consumer with `OnSelectionChange` bound. Building the state walks the selected text nodes ~11 times with repeated `getComputedStyle` (`:3226-3247`; `BitRichTextEditorMarks.ts:79, 85, 271-278`). Setup options rebuilt and serialized twice per parameter pass (`.razor.cs:851-893`). Panel inputs' keydown re-render the editor (`.razor:43-248`) | JS: one report per rAF (or a ~50 ms trailing window) and only when the serialized state differs (the rect included, for the quick toolbar); compute `textsIn` once and use `Marks.activeOf`. .NET: skip the render when the state is field-equal (a record); rebuild bridge options only when a bridge-relevant parameter changed; F1 for the panels. `BitMarkdownEditor.razor.cs:612-637` is the in-house precedent | H |
| X7.3 | MarkdownEditor | Every editor render rebuilds and diffs the whole preview (`BitMarkdownEditor.razor:231` → `BitMarkdownViewer.cs:466`; X5.6), and renders come from caret/format reports, history, focus/blur lambdas, the find box (`oninput` + keydown, two per key) and the parent re-render on `ValueChanged` every keystroke. The whole document crosses to .NET per keystroke (`ChangeDebounceTime` 0, `.razor.cs:143`; `BitMarkdownEditor.ts:1671-1675, 1886-1888`). Word count and reading time each enumerate every rune per render (`.razor:273, 277`; `.razor.cs:1102-1214`). The script config is rebuilt and stringified per render (`.razor.cs:949-1013`) | the preview behind a gate comparing (preview text reference, pipeline, template), or X5.6's `ShouldRender`; F1 for focus/blur/find; send deltas (`{start, removed, inserted, newLength}`, full resync on a length mismatch) - or default `ChangeDebounceTime` to ~100 ms (a behaviour change; the blur flush exists, `ts:1690-1699`); cache the counts by text reference; build the config in `OnParametersSet` | H for long documents (Split/Preview); M-H per keystroke on Server |
| X7.4 | PdfViewer | Each find-box keystroke renders the viewer about three times (`BitPdfViewer.razor:202`; `.razor.cs:4047-4059, 4217-4229`), and every render is O(pages): `PageRows()` allocates a list per page (`:4583-4607`), per page a style, an aria label, a thumb label and `List.Contains` (`:4545-4728`), thumbnails two lambdas each (`.razor:385-410`) - ~5k strings and 2k delegates per render at 1,000 pages, after every pumped page, page-visible report, wheel zoom and resize. Ctrl+wheel/pinch sends one call and one render per wheel event (`BitPdfViewer.ts:378-384`; `.razor.cs:2216-2224`, plus `RestoreZoomAnchor` `:2731-2738`). The `ResizeObserver` reports every frame (`ts:503-508`; `.razor.cs:2193-2208`: two round trips and a render). Page images are PNG/base64-encoded again on every page build (`Core/Render/BitPdfHtmlRenderer.cs:885-904`, `BitPdfImage.cs:73-139`). `renderVisiblePages` reads a rect for every page from page 1 (`ts:189-246`) | F1 with explicit renders; cache the rows and the per-page strings (invalidated on zoom, rotation, labels, `Styles.Page`), or page slot and thumbnail child components with `ShouldRender`; coalesce zoom per rAF with one in flight (the ImageViewer pattern); a ~100 ms trailing debounce on resize, skipping an unchanged box; a document-scoped, byte-bounded LRU of data URIs keyed by the image's `BitPdfRef`; binary-search the first visible page and keep a JS set of requested pages | M-H on large documents |
| X7.5 | Map | With clustering, every changed marker re-sends and re-clusters the whole set (`BitMap.razor.cs:875-959, 2000-2013`; `BitMapCluster.ts:88-100`), and `ApplyMarkersAsync` does it per changed marker under half the set (`:2052-2069`): O(n²) as k approaches n/2; `NotifyMarkerListChanged` renders per marker (`:2628-2629`). `OrderedMarkers` copies all markers per access, per render (`:581`; `.razor:155, 170`) | under clustering, update `_markerState` for all changes, then one push and one notify; optionally incremental upsert/remove in `BitMapCluster`; cache the ordered list | H for clustered live maps |
| X7.6 | ImageViewer | Root `@onkeydown` (`BitImageViewer.razor:15`): every arrow/+/- key the TS already handles round-trips and re-renders; it acts only on Escape in full screen (`.razor.cs:383-388`). `_OnZoom` renders after `AssignZoom` unconditionally (`:210-222`) | F1 rendering only when full screen changed, or Escape in TS (keeping `EscapeClaim` and `Utils.isComposingKey`); drop the second render | L-M |
| X7.7 | ContextMenu | Root `@onkeydown` around arbitrary content (`BitContextMenu.razor:16`; `.razor.cs:152-163`): typing in an input inside re-renders the menu and its `ChildContent` per keystroke; it acts only on ContextMenu or Shift+F10 | F1 rendering only when the menu opened, or a small JS listener calling .NET for those two keys | M (H around a grid or form) |
| X7.8 | PhoneInput | Every keystroke renders twice (`BitPhoneInput.razor:139-149`: bind + keydown, focusin+focus, focusout+blur, click - focus, blur and click only forward), and once the list has been opened each render rebuilds ~245 country buttons with a lambda, a class string and a flag URL, even closed (`.razor.cs:1417, 1621, 1749`; `.razor:343-386`) | F1; focus/blur/click only with a delegate; render the list only while open, or a child with `ShouldRender` on (view version, active index, selected, open) | M |
| X7.9 | NotificationCenter | The DropMenu body is rendered closed (no `LazyRender`, `BitNotificationCenter.razor:24-37`), so every history change re-renders the full list - a time-zone format and a `List` + join per item (`.razor.cs:225-299`) - and each `History`/`UnreadCount` read copies the list under a lock (`BitSnackBarService.cs:109-118`; `.razor.cs:140`) | render the list only while open (R3.6); build the item class without the list; read the history once per render | L-M (only with `HistoryLimit`) |

AppShell and TextRotator are in `03-js-interop-and-scripts.md` (J7.5, J7.4).

**X7.1 status (2026-12-20): implemented in the working tree, not merged** (see PROGRESS.md). As written, but for the
layer names, which are still sent with every update: they are a few words, and follow the strings, which can change
without the keys. The value and its sequence are part of what the script is told only while the value is not the one it
reported; an update carries the key table and the dead keys only when the keys' version moved since the script took one,
and the script keeps the ones it holds otherwise. 20 keys typed over a Blazor Server circuit: 6.7 KB received instead of
487 KB, 40 frames each way instead of 60. A key still renders the keyboard once - the bound value's parameter pass, with
no change to draw - which a gate of the keyboard's own would take away. No API change.

**X7.2 status (2026-12-20): implemented in the working tree, not merged** (see PROGRESS.md). The script reports the
selection once a frame, and only when the state it serializes differs from the one it reported last (the rectangle
included); a report asked for while the selection was in the editor is dropped if the selection has left it by that
frame (into a panel opened for it), where it would have said the selection is nowhere. The marks are read off the
selection once for all seven (`BitRichTextEditorPendingMarks.activeOf`) and the colors and fonts off one element and one
computed style (`stylesAt`). .NET renders and raises `OnSelectionChange` only for a snapshot that differs (`SameAs`, every
property), and a key a panel or its fields do not act on renders nothing (F1's `SkipEventRender`). The setup options are
left as they were: they are compared by value on purpose (a policy or a shortcut map changed in place), once per
parameter pass. A caret moving 20 times over a Blazor Server circuit sends nothing instead of 40 frames (14.4 KB); 20
characters typed send 5 frames (1 KB) instead of 45 (14.7 KB). `OnSelectionChange` is raised less often, which
`BreakingChanges.md` says.

**X7.3 status (2026-12-21): implemented in the working tree but for the deltas, not merged** (see PROGRESS.md). The
preview is gated by X5.6's `ShouldRender`; the counts are kept by the text they were counted in; the config is built and
compared once per parameters pass and pushed after the render that follows it; the text area's focus and blur, and a key
the find or replace box does not act on, render nothing (F1). Sending deltas, or a default `ChangeDebounceTime`, is open
question 7 of PLAN.md, decided against (2026-12-22). 300 lines in Split mode: on WebAssembly a caret report takes 2.5 ms
instead of 20 ms and ten keys in the find box 115-156 ms instead of 680 ms; over Blazor Server those ten keys receive
22 KB instead of 42 KB. A typed report is barely cheaper (2.36 s instead of 2.59 s for 21 on WebAssembly): the preview
parses and draws the whole document again for each, which is X5.6's append path.

**X7 status (2026-12-22): done in the working tree or dropped, not merged** (see PROGRESS.md, whose lines give the reason of each drop).
