# bit BlazorUI performance improvement plan

This plan turns a full performance review of the bit BlazorUI packages into ordered, checkable work. It covers the core
`Bit.BlazorUI` package, `Bit.BlazorUI.Extras` and `Bit.BlazorUI.AI`. `Bit.BlazorUI.Legacy` is out of scope
(`src/BlazorUI/CLAUDE.md`). It is written for a human reviewer and for an AI coding agent: every item names the file, the
problem, the fix and how to prove it. Where this plan and `src/BlazorUI/CLAUDE.md` disagree, **CLAUDE.md wins** - record
the disagreement in `PROGRESS.md`.

**This version was rebuilt from the ground up on 2026-12-16** against `e1d44412a4` (branch
`msynk/15525-blazorui-performance`). It replaces the draft of 2026-11-28 (`4353ab8ab3`): every item of the draft was
re-checked against the code, its facts corrected, the work that landed in between taken out, and the parts of the
packages the draft never read reviewed for the first time. Item ids were renumbered. Line numbers come from
`e1d44412a4` and **will drift**: search by member name, not by line.

**Status (2026-12-22): every item is implemented in the working tree or dropped with its reason, nothing is merged.** The
questions that were left to the maintainer are decided, each with its reason, at the end of this file.

## Files in this folder

| File | What it holds | Read it |
|---|---|---|
| `PLAN.md` (this file) | What changed, goals, priorities, ground rules, phase order, measurement, done criteria, open questions | First |
| `01-foundation.md` | The base class, the generated parameter passes, per-instance cost, item getters, shared helpers, the params cascade | Before any component work |
| `02-render-scoping.md` | The framework facts every render change depends on; event handlers, item gates, closed popups, forms, redundant renders, cascades | After F1, or beside it |
| `03-js-interop-and-scripts.md` | Pointer moves, overlay open/close, per-render interop, interop infrastructure, layout thrash, delegated setup | Beside phase 2 |
| `04-core-components.md` | Per-component work items for the core package | After phases 1-2 land |
| `05-extras.md` | DataGrid, Chart, FullCalendar and every other Extras component, the new ones included | After phases 1-2 land |
| `06-ai.md` | The streaming path and the transcript of `Bit.BlazorUI.AI` | Any time after F1 |
| `07-css.md` | Layout and paint animations, selectors, the bundle size | Any time; independent |
| `PROGRESS.md` | Baseline numbers, the checklist, what landed before this plan, the log | Updated after every item |

## What changed since the draft

**Landed** (details and commits in `PROGRESS.md`, "Landed before this plan"): the class/style builder joins without
LINQ and every component registers one `BitCssParts` method per builder instead of 20-70 lambdas; one reused dictionary
per parameter pass; counter-based ids created lazily and rendered only where needed; the `ComponentBase` lifecycle copied
into `BitComponentBase` so a type's first render builds no reflective setters; `Dir` through a table; the current URL
normalized once per navigation; the Carousel/Swiper item setters deferred to the parent's batch; several renders and
interop calls already gated. The component allocation benchmark (`Tests/Performance/Bit.BlazorUI.Tests.ComponentAllocations`)
was added with that work.

**Still open from the draft**: nearly everything else - the event-render tool (F1), every handler row, every item
gate, every closed popup, the form re-render, the interop work, the DataGrid/Chart/FullCalendar structure, every CSS
animation.

**Corrected.** Several of the draft's fixes were wrong or unsafe and are rewritten:

- binding `cond ? Handler : null` does **not** remove a handler - `: default` does (`02-render-scoping.md`, fact A);
- making a gesture's end handler conditional loses the end (fact C);
- Modal/Panel/Callout Escape cannot all simply drop their keydown;
- Carousel's `Task.Delay(50)` is what starts the slide transition;
- caching `IsRtlAsync` contradicts CLAUDE.md;
- Nav's `RefreshOptions` reasoning was backwards;
- the J2 call counts were overstated;
- F2.1's async state machine does not allocate when it completes synchronously;
- the CSS bundle numbers came from a stale local build, and the color-role diagnosis no longer holds.

**New.**

- The AI package (`06-ai.md`).
- The six Extras components added since: Kanban, Dashboard, TileLayout, BlockEditor, CodeEditor, DiffViewer.
- Twelve Extras components the draft never read, among them VirtualKeyboard, RichTextEditor, MarkdownEditor,
  PdfViewer and Map.
- About forty new findings in the core: Dropdown dropping its caches on every pass, the item classes still on
  `ComponentBase`, `BitIconInfo` per render, cascades, the spin buttons, the per-instance cost.

## The problem in one paragraph

Most of the cost is still **work that should not happen at all**:

- Components re-render, and on Blazor Server round-trip, after every DOM event they listen to, even when the handler
  did nothing. A hover over a carousel or a wheel tick over a number field is a SignalR message.
- Item sub-components re-render on every parent render.
- Closed popups render their content.
- Pointer moves cross into .NET with no throttle.
- A finished chat message re-renders its whole Markdown tree every time the chat renders.

Under that sits a per-render tax on the item components:

- reflection for every item property read;
- a new `BitIconInfo` and a CSS string per icon;
- `List<string>` + `string.Join` and LINQ per item;
- lookups rebuilt every parameter pass.

## Goals

1. **Fewer renders.** No component re-renders for an event that changed nothing; no item list re-renders for a change
   to one item; no finished content re-renders while something else streams.
2. **Fewer round trips.** No .NET call per pointer move unless .NET has a handler, and then at most one per frame, one in
   flight. Opening or closing an overlay is one interop call. No interop call per render that repeats what the last one
   said.
3. **Less per-render and per-instance allocation** in the paths every component and every item goes through.
4. **No behaviour change an app can notice**, unless it is recorded in `BreakingChanges.md` (and for a name, in
   `BreakingChanges.json` and `CompatibilitySuppressions.xml`).

## Priorities

Ranked by payoff over cost. Each is one PR or a tight group.

| # | Items | Why first |
|---|---|---|
| 1 | Phase 0 (below) | Nothing else can be proven without it |
| 2 | F1 | The tool half of phase 2 and a dozen Extras findings need |
| 3 | R1.1, R1.2, J1.1, J1.2, J1.3 | Hover and scroll round trips on Server; small, local changes |
| 4 | C1 Dropdown 1 + R2.1 + R3.3 | The most used list component re-runs its search and re-renders every option on every parent render |
| 5 | R4.1-R4.2 | Every input of a form re-renders on any field change; the change detection already exists |
| 6 | A1, A2, A3 | Every turn re-renders the whole transcript; every frame re-renders the whole answer |
| 7 | X7.1, X7.2 | VirtualKeyboard and RichTextEditor re-send and re-render everything per key / per caret move; contained fixes |
| 8 | F5.1, F4 | The per-item tax under Nav, MenuButton, Timeline, Dropdown, ChoiceGroup, ButtonGroup, Breadcrumb |
| 9 | R3.1-R3.5 | Closed pickers and menus render their grids and trees; no public default changes |
| 10 | X1.2, X1.5, X1.1, X1.4 | DataGrid: handlers per cell, the search box, row/cell gates, the client pipeline |
| 11 | J3.1, J2 | Interop per render (MediaQuery) and per open/close |
| 12 | X6.5.1, X6.4.1, X5.6 + X7.3 | Editors: layout thrash per keystroke with wrap, the block editor without boundaries, the Markdown preview |
| 13 | X2.1-X2.3, X3.1-X3.2 | Chart and FullCalendar structure |
| 14 | S1.1-S1.5, S1.8-S1.10, S2.1 | Animations that lay out every frame; the largest bundle piece |

**Quick wins** - under an hour each, low risk, any time:

- X3.5, delete FullCalendar's empty dragover handler;
- R5.1, drop Nav's trailing render;
- R5.12, the trailing renders after an await;
- J4.2, the timeout bug;
- F5.4, debouncer exceptions;
- A7 step 1;
- the Slider marks cache (C1);
- MenuButton's `ShowCheckColumn` (C2);
- Pivot's `@key`, a correctness fix too (C2);
- S1.13, Footer's `will-change`;
- R1.19-R1.22, the Image, Link, Button and Persona bindings.

## Phase order

| Phase | File | Depends on | Size | Payoff |
|---|---|---|---|---|
| 0. Baseline | this file, "Measurement" | - | S | Needed to prove everything else |
| 1. Foundation | `01-foundation.md` | 0 | L | Every component, every render; F1 unlocks phase 2 |
| 2. Render scoping | `02-render-scoping.md` | 0; F1 for the rows that say so | L | Most of the wasted renders |
| 3. JS interop and scripts | `03-js-interop-and-scripts.md` | 0 | M | Server latency, drag smoothness |
| 4. Core components | `04-core-components.md` | 1, 2 | L | Component-specific hot spots |
| 5. Extras | `05-extras.md` | 1, 2 | L | Large data, long documents, boards |
| 6. AI | `06-ai.md` | 0; F1 for A1.4 | M | Streaming smoothness, time to first token |
| 7. CSS | `07-css.md` | - | M | Main-thread time during animations, first load |

Phases 3, 6 and 7 can run beside the others. Ship small PRs, one item or one tight group each, so a regression points at
one change.

## Ground rules for every change

1. **Read `src/BlazorUI/CLAUDE.md`** first. The parts this plan touches most:
   - BOM on every source file, these docs included;
   - public API breaks go to `CompatibilitySuppressions.xml` (every package reached), `BreakingChanges.md` and
     `BreakingChanges.json`;
   - the script trimming and lazy-script contracts (`bit-trim`, `bit-lazy`, `BitScriptLoader`, the listener manifest);
   - one Escape does one thing (the claim, the verdicts, the surfaces);
   - a direction Dir does not name is read, never assumed;
   - core components never render each other;
   - parameter order;
   - the AI package's rules (`RequestRender`, the wire format);
   - the theming rules for any stylesheet;
   - the JS interop payload rules of `src/CLAUDE.md`, Native AOT included.
2. **Edit only inside `src/BlazorUI`**, and never the Legacy package for this plan.
3. **Read the three framework facts** at the top of `02-render-scoping.md` before removing a handler or a
   `StateHasChanged`: `: default` not `: null`; when an explicit render costs one of its own; never make a gesture's end
   conditional.
4. **Prefer opt-in to changed defaults.** A new mechanism (`SkipEventRender`, change-gated rendering, an item gate)
   starts opt-in and is switched on per component with tests. A default that changes (lazy popup content, in-place
   mutation no longer picked up, a debounce) is a behaviour change: `BreakingChanges.md`, same PR.
5. **Never trade correctness for speed.** Several components rely on today's render-after-every-event without saying
   so. Every render you remove needs a test that the visible state still updates.
6. **Trimming and AOT.** No `Expression.Compile` on a hot path - the WebAssembly interpreter and Native AOT interpret it.
   Prefer `CreateDelegate` on property getters with the existing `DynamicallyAccessedMembers` annotations. Run
   `BitAssetTrimmingContractTests`, `BitLazyScriptsContractTests`, `BitItemPropertyReadersContractTests` and the
   trimming suite (Native AOT included) after any script, interop or reflection change.
7. **Measure before and after** every High item (below). Put the numbers in `PROGRESS.md`.
8. **Do not commit or branch unless the maintainer asks.**

## Measurement

Every High item needs a before/after number. What exists, cheapest first, and what phase 0 adds:

1. **Render counts (bUnit, `Tests/Bit.BlazorUI.Tests`).** bUnit 2's `RenderCount` is already used (`BitDashboardTests.cs:179`,
   `BitSortableSelectionTests.cs:205`, `BitAccordionTests`, `BitMediaQueryTests`). Phase 0 adds:
   - a helper that counts the renders of every instance of a type under a root, for "how many items rendered";
   - the fact-A test: an unbound `EventCallback` leaves no attribute.

   Then one render-count test per scenario this plan fixes. Each is a regression guard that fails when a render comes
   back:
   - TextField focus/keyup/blur;
   - NumberField wheel without focus;
   - Carousel hover;
   - a form of 20 inputs with one field change;
   - a parent re-render over a Dropdown of 200 items;
   - a closed DatePicker;
   - a hover over a closed Callout;
   - a DataGrid selection click;
   - a streamed AI turn.
2. **Allocations (`Tests/Performance/Bit.BlazorUI.Tests.ComponentAllocations`).** Exists: per instance, the bytes and
   time to create and first render, the bytes retained, and the bytes and time of a rebuild, for 22 core components.
   It compares two revisions (`-p:BlazorUIProject=`). Use it for phase 1 and the leaf items of phase 4. Phase 0 adds:
   - item scenarios: a Dropdown/Nav/ChoiceGroup of 200 items re-rendered;
   - an Extras reference for a DataGrid re-render and a Chart recompute;
   - micro-benchmarks for `ObjectExtensions.GetValueFromProperty` against a compiled getter, and for a generated
     `SetParametersAsync` pass.

   Run them on CoreCLR, and where it matters under the WebAssembly interpreter: interpreter results can invert CoreCLR
   results.
3. **Browser (`Tests/Performance`, Playwright, opt-in with `RUN_BROWSER_TESTS=1`).** The pages
   `BitActionButtonPerf`, `BitDropdownPerf`, `BitDataGridPerf` and `BitFullCalendarPerf` exist, and each run writes
   `PerformanceResults` JSON. The pages run on Server or, with `PERF_RENDER_MODE`, on WebAssembly. Phase 0 adds:
   - **a WebSocket frame counter** for Server runs (`page.on('websocket')`, frames sent and received during a
     scenario): it is the round-trip number most of phases 2-3 are about, and nothing counts it today;
   - a page of 500 mixed components (Stack, Text, Icon, Button, Link, Badge): first render and re-render;
   - Dropdown open with 1,000 items, and a parent re-render while closed;
   - Carousel and DateRangePicker pointer sweeps; NumberField wheel over a scrolled form;
   - Modal open + close (frames, time to focus);
   - DataGrid: a parent re-render with the same items, typing in the search, a column-resize drag;
   - a Chart page (10k points: render, hover sweep, wheel zoom);
   - FullCalendar week view: a slot sweep and a drag;
   - an AI conversation page (`06-ai.md`, "Measurement").

   The E2E budgets of Kanban, Dashboard and TileLayout already exist (`BitKanbanLargeBoardE2ETests` and the like);
   keep them green.

Record the baseline for each scenario in `PROGRESS.md`, "Phase 0", before changing code. Re-measure the CSS bundles
from a fresh build (the numbers in `07-css.md` come from the 11.2.0-pre-01 packages).

**Phase 0 is done** (2026-12-16, on `e1d44412a4`): everything listed above exists, and `PROGRESS.md` holds the baseline,
the commands that re-measure it and what the numbers changed in the plan (its log). Two items are left for later: the
getter micro-benchmark under the WebAssembly interpreter, and a Native AOT run.

## Done criteria

The plan is done when:

- every item in `PROGRESS.md` is checked or explicitly dropped with a reason;
- every High item has a before/after number;
- the full unit suite, the contract tests, the trimming suite (Native AOT included) and the browser suites touched are
  green;
- a Release build of `Bit.BlazorUI`, `Bit.BlazorUI.Extras`, `Bit.BlazorUI.AI`, `Bit.BlazorUI.Assets` and
  `Bit.BlazorUI.Icons` reports no `error CP`;
- every behaviour change is in `BreakingChanges.md`.

## Questions for the maintainer, decided 2026-12-22

The maintainer asked for each to be decided from the docs and the code. What decided them: a component leaves out or
delays what is its own, and leaves what is the app's as the app gave it, unless the app asks.

1. **F1 default.** The plan makes the event-render opt-out opt-in per handler (`SkipEventRender`) and per component
   (`RendersAfterEvents`). Should it ever become the default? It would change apps' components derived from Bit ones.
   **No: opt-in.** Blazor's rule is that an event renders its component, and a derived component counts on it.
2. **Lazy popup content (R3.6-R3.8).** Change the `LazyRender` defaults of DropMenu, Callout and Tooltip (and drop
   content after close) in 11.x with a `BreakingChanges.md` entry, or wait for 12.0?
   **No, in either: opt-in.** The content is the app's: its state, its `@ref`s, the links of a menu in a prerendered
   page. A tooltip's text is what the anchor's `aria-describedby` reads before it is ever shown. A list of them turns
   `LazyRender` on for all in one place (`BitDropMenuParams`, `BitCalloutParams`). The popups whose content is the
   library's own are lazy: the pickers and menus (R3.1-R3.5), `BitPopConfirm` and `BitNotificationCenter`.
3. **In-place mutation.** DataGrid (X1.4), Chart (X2.1), NavPanel (X5.7) and Dropdown (C1) re-process their items on
   every parent render so an in-place edit shows. Gate them on reference and count, and make in-place edits call
   `Refresh` (as Chart's docs already say)? Or opt-in?
   **Decided for BitDropdown (2026-12-17): gate on reference and count.** An item or a value edited in place in a
   collection that keeps its count is re-read by `RefreshItemsAsync()`, with a `BreakingChanges.md` entry. The other
   three are to be confirmed when they are reached, with this as the proposal.
   **The same for the DataGrid and the Chart; the NavPanel re-reads its items**, a search over them being cheap (X5.7).
4. **Change-gated rendering (F2.5).** An attribute on the component, or generated for every component whose parameters
   are all value-like?
   **Neither:** Blazor skips a child whose value-like parameters did not change already (measured, F2.5).
5. **CascadingValueProvider (R6.1).** Default service-like values to `IsFixed`?
   **No: documented instead.** A fixed value that does change is never seen again, and the provider cannot tell.
6. **Server asset trimming (S2.4).** Turn the scan-based trimming on by default for server publishes?
   **No: opt-in.** The scan reads the assemblies beside the project; a component of an assembly loaded at run time, or named
   in data, would lose its styles in production alone, with nothing said. The Trimming page tells a server app to turn it
   on, and the BlazorEmpty template does.
7. **MarkdownEditor (X7.3).** Send deltas (no behaviour change, more work), or default `ChangeDebounceTime` to ~100 ms?
   **Neither:** a default delay makes a bound value late for whoever reads it at once (a submit, a validation), and what a
   keystroke cost most, the preview, is gated (X7.3). An editor of long documents sets `ChangeDebounceTime`.
8. **Sortable isolation (X6.7.2).** Turn `IsolateItems` on by default for Kanban and TileLayout's sortables (a template
   showing a position goes stale until the drop)?
   **No: opt-in**, for that very template; the docs of `IsolateItems` say when to turn it on.
