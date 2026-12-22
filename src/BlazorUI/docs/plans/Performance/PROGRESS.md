# bit BlazorUI performance improvement progress

The running log for `PLAN.md`: the baseline numbers, every item's state, its before/after numbers, and every deviation
from the plan with its reason.

**How to update.**

- Tick an item when its PR is merged, and add the PR number and the numbers.
- Drop an item with ~~strikethrough~~ and a one-line reason.
- Add a dated entry under "Log" for anything a later reader would need: a deviation, a surprise, a decision.

---

## Landed before this plan

Work that landed between the draft (`4353ab8ab3`) and this version (`e1d44412a4`), so it is not in the checklist.

| What | Where | Commit |
|---|---|---|
| `ElementAttributeBuilder` builds without LINQ: a `[ThreadStatic]` parts list joined off its span; a single part returned as is | `Utils/ElementAttributeBuilder.cs` | `edb8b2dc2b` (#15780) |
| One `BitCssParts` registrar per builder in every component (core, Extras, AI) instead of 20-70 lambdas; the base's shared parts in one registrar each | `Utils/BitCssParts.cs`, every component | `36857fb86a` (#15781) |
| One reused dictionary per parameter pass (`TakeParametersDictionary` / `ParametersCache`); a flags enum for the base's set-by-markup state; a `bool[]` instead of a `HashSet<string>` in generated classes | `BitComponentBase.cs`, `ComponentSourceGenerator.cs`, `BitInputBase.cs`, `BitTextInputBase.cs`, `BitLoadingBase.cs` | `cc6f9737b5` (#15782) |
| Counter-based ids mixed with per-process keys, created lazily; roots render an id only where needed (`_RootId`, `_NeedsRootId`, `AutoId`) | `Utils/BitShortId.cs`, `BitComponentBase.cs` | `fb63cfcffe` (#15783) |
| `ComponentBase`'s lifecycle copied into `BitComponentBase`, so a type's first render builds no reflective setters | `BitComponentBase.cs`, `BitComponentBaseLifecycleTests` | `4455910538` (#15784) |
| `Dir` written through the `ToHtmlDir()` table (one Extras leftover, F5.3) | `Utils/BitDirExtensions.cs` | before `e1d44412a4` |
| The component allocation benchmark | `Tests/Performance/Bit.BlazorUI.Tests.ComponentAllocations` | `36857fb86a` |
| Carousel/Swiper item setters only mark a pending render, flushed in the parent's batch (draft R5.5) | `BitCarouselItem.razor.cs`, `BitSwiperItem.razor.cs` | before `e1d44412a4` |
| TextField renders the char count only on a real change (draft R5.7) | `BitTextField.razor.cs:1226-1242` | before `e1d44412a4` |
| NumberField / Pivot compare their prevent-keys registration before calling (draft J3.5 in part, J3.6) | `BitNumberField.razor.cs:1041`, `BitPivot.razor.cs:813` | before `e1d44412a4` |
| The current URL normalized once per navigation for Nav/NavBar/MenuButton matching | `Navs/BitNavUrlMatcher.cs:167-189` | before `e1d44412a4` |
| Link's `-nth`/`-dsc` ids only when rendered; Message's paused countdown waits on a gate; Text's variant cache; Stack/GridItem single registrars with fast paths; DataGrid's selection label only with a select column; CodeBlock highlighting cached | various | before `e1d44412a4` |

---

## Phase 0 - Baseline

Taken 2026-12-16 before any code change (see `PLAN.md`, "Measurement"). Re-measure the same way for every "after".

Baseline commit: `e1d44412a4`

**Where.** Intel i9-10900 (20 threads), 32 GB, Windows 10 19045; SDK 11.0.101, .NET 11.0.1; the Playwright pages on a
Release host (server GC) in Playwright's Chromium 159; the WebAssembly side untrimmed on the interpreter (`dotnet run`,
no AOT). Browser figures are the median of two full runs per mode (`TestCategory=Performance`, 58 tests, all passing;
the 3 server-heap tests are inconclusive in wasm mode by design). Frames and bytes repeat exactly between runs; times
spread by up to ~30 %.

**How to re-run.** See `Tests/Performance/README.md`: build `Bit.BlazorUI.Tests.Performance` in Release, then
`RUN_BROWSER_TESTS=1 [PERF_RENDER_MODE=wasm] dotnet exec bin/Release/net11.0/Bit.BlazorUI.Tests.Performance.dll
--filter "TestCategory=Performance" --results-directory <dir>`; the render counts are
`--filter TestCategory=RenderCount` of `Tests/Bit.BlazorUI.Tests`; the benchmarks are
`Tests/Performance/Bit.BlazorUI.Tests.ComponentAllocations` (`<no args>`, `items`, `extras`, `micro`).

### What phase 0 added

- **Render counts (bUnit)**, `Tests/Bit.BlazorUI.Tests/Performance/`: `RenderLog` (own renders per component type under a
  root), `RenderCounts`, the fact-A test (`EventCallbackBindingTests`) and 9 baseline tests (`TestCategory=RenderCount`)
  that assert today's count as a constant - a fix lowers the constant and updates the table below. bUnit's own
  `RenderCount` is **not** a component's own count: bUnit adds one to every ancestor for each render below it (unless the
  ancestor rendered with changes in the same batch), so a closed dropdown with 200 item renders reads 201. `RenderLog`
  counts own renders from the render batch instead, reading the framework's internal `Renderer._batchBuilder` and
  `GetComponentState` by reflection; it fails loudly if a .NET version renames them.
- **Browser**, `Tests/Performance`: a WebSocket frame counter of the Blazor circuit (`CountFramesAsync`, SignalR pings left
  out) and a main-thread watch (`WatchMainThreadAsync`, long tasks); the pages `/perf/mixed`, `/perf/interactions/{part}`,
  `/perf/chart` and `/perf/ai`; a parent re-render and an interactive mode (search box, resizable columns, selection) on
  `/perf/data-grid`; a week view on `/perf/full-calendar`. 24 new tests.
- **Benchmarks**, `Bit.BlazorUI.Tests.ComponentAllocations`: the `items` (200-item Dropdown, Nav, ChoiceGroup) and `extras`
  (DataGrid, Chart) groups, and `micro` (`GetValueFromProperty` against compiled getters, a `BitButton` parameter pass).

### Render counts (bUnit, own renders)

| Scenario | Plan items | Baseline | After |
|---|---|---|---|
| Fact A: `cond ? H : null` writes `blazor:onclick` and a click on it renders the component; `: default` writes nothing | 02, fact A | confirmed | |
| TextField (`@bind-Value`): focus, 10 chars (keydown + input + keyup each), change, blur - 34 events | R1.8 | field 35, page 1 | field 13, page 1 (R1.8, working tree) |
| NumberField: 20 wheel ticks, not focused | R1.2 | 20 | 0 (R1.2, working tree) |
| Carousel (3 slides): mouseenter, 20 pointermoves, pointerleave, mouseleave - 23 events, no drag | R1.1, R2.9 | carousel 23, slides 69 | carousel 0, slides 0 (R1.1, working tree) |
| EditForm + DataAnnotationsValidator, 20 inputs (8 text, 6 number, 6 checkbox): one field changed | R4.1, R4.2 | 40 (2 per input) | 21: the changed field + the 20 passes of the page's render (R4.1, working tree; the rest is the page's own render handing each input a new callback) |
| Closed Dropdown of 200 items: parent re-render, same `Items` | R2.1, R3.3, C1 | dropdown 1, items 200, `ValueComparer` calls 200 | dropdown 1, items 0, `ValueComparer` calls 0 (C1.1 + R2.1, working tree) |
| Closed DatePicker: parent re-render | R3.1 | picker 1, `DayCellTemplate` calls 42, grid buttons in the markup 54 | picker 1, `DayCellTemplate` calls 0, grid buttons in the markup 0 (R3.1, working tree) |
| Closed Callout: 10 mouseenter/mouseleave pairs on the anchor | R1.15 | 20 | 0 (R1.15, working tree) |
| DataGrid 1,000 rows × 10 columns, not virtualized, single selection: click a row | X1.1, X1.2 | grid 1, rows 1,000, cells 10,000 | grid 1, rows 1, cells 0 (X1.1, working tree) |
| AiChat over 20 finished messages: one streamed turn (start, 10 deltas, end) | A1, A2 | finished messages 121, finished Markdown views 51 | messages 46-52 (held to 60), Markdown views 0 (A1, working tree) |
| AiChat over 20 finished messages: scroll away from the newest message and back (two pin reports) | A1 | 1,022 renders under the chat (chat, list, messages, everything the cascades reach) | 2: the scroll-to-latest button as it shows and as it goes (A1 item 4, working tree) |
| AiChat over 10 finished answers with a code block each: the host renders the chat again | A1 | code blocks 10 | 0 (A1 item 2, working tree) |
| StreamingMarkdown, 20 finished paragraphs (2 citations and a formula of a registered math renderer each): 10 deltas in a paragraph after them | A2 | citation chips 400, formulas drawn 200, 820 renders under the view | chips 0, formulas 0; 30 renders under the view (each delta: the streaming component, the view and the host of the paragraph being written) (A2, working tree) |
| StreamingMarkdown, one paragraph with 5 formulas of a registered math renderer and 5 chips of a registered citation renderer: 10 deltas at its end | A3 | renderers asked to draw 100 (every formula and chip of the paragraph, every delta) | 0 (A3, working tree) |
| StreamingMarkdown, a list of 100 items (each but the last citing a source): 10 deltas in the last item | A4 | citation chips 990, 1,030 renders under the view | chips 0; 50 renders under the view (A4, working tree) |
| MessageList with a `MessageTemplate` over 20 finished messages and a reply: 10 deltas appended to the reply | A5 | finished templates drawn 200 (each of the 20, every delta) | 0 (A5, working tree) |
| ChatMessage holding a reasoning part and a tool call: 10 deltas appended to the reasoning, then 10 to the call's arguments | A6 | part views 20, reasoning and tool call views 40 (two renders per delta) | part views 0, reasoning and tool call views 20 (A6, working tree) |
| ChatMessage streaming a reasoning part, a Markdown answer and a tool call: 10 usage reports (a provider reporting usage with every chunk) | A8 | 110 renders under the message (the message and every part view under it, every report) | 0 (A8, working tree) |
| DataTable of 100 rows streaming in: 10 deltas in the last row (each parsed as the structured part parses it) | A10.1 | every row read and diffed every delta: 1,000 rows (the rows were no components) | 10: the last row (A10.1, working tree) |
| CSV artifact of 100 rows streaming in: 10 deltas in the last row | A10.3 | the whole content split again and every row diffed every delta: 1,000 rows (the rows were no components) | 10: the last row (A10.3, working tree) |
| ToolResultView holding a finished JSON tree of 20 groups (81 nodes), rendered again by its host 10 times with the same part | A10.4 | JSON tree drawn 10 times (a `JsonElement` parameter always counts as changed), every node with a new toggle handler | 0 (A10.4, working tree) |

### Browser: Server (frames and bytes the circuit carried; times)

| Scenario | Plan items | Received frames / bytes | Sent frames / bytes | Time | After |
|---|---|---|---|---|---|
| 504 mixed components (84 rows of Stack, Text, Icon, Button, Link, Badge): first render | phase 1 | 3 / 210 KB | 3 / 0.4 KB | 105 ms (.NET), 193 ms (browser) | received 3 / 211 KB, sent 3 / 0.4 KB: the frames are the markup, which did not change (working tree, run of 2026-12-22) |
| Same: re-render, nothing changed | F2.5 | 3 / 9.0 KB | 3 / 0.4 KB | 9 ms, 22 ms | received 3 / 9.0 KB, sent 3 / 0.4 KB: F2.5 dropped (working tree, run of 2026-12-22) |
| TextField: focus / type 10 / blur | R1.8 | 5.5 / 0.9 KB; 41.5 / 4.1 KB; 5.5 / 1.2 KB | 6 / 0.8 KB; 41 / 8.3 KB; 6 / 0.6 KB | | received 2 / 0.4 KB; 18 / 2.9 KB; 3 / 0.9 KB, sent 2 / 0.2 KB; 20 / 2.0 KB; 4 / 0.4 KB (working tree, run of 2026-12-22) |
| NumberField: 20 wheel ticks over a form of 20, none focused | R1.2 | 14.5 / 2.3 KB | 20 / 4.8 KB | | received 0, sent 0 (R1.2, working tree) |
| Carousel: pointer sweep of 40 moves, no drag | R1.1, J1.4 | 52 / 19 KB | 84 / 22.7 KB | | received 3 / 0.7 KB, sent 3 / 0.7 KB (R1.1, working tree) |
| DateRangePicker open: hover 35 day cells | R1.12 | 43 / 227 KB | 71 / 20.4 KB | | received 1 / 4.8 KB, sent 1 / 0 KB: no range is being picked (working tree, run of 2026-12-22) |
| Modal: open / close | R1.5, J2 | 11 / 4.9 KB; 12 / 1.7 KB | 11 / 1.0 KB; 11 / 1.0 KB | 37 ms to focus | received 8 / 4.6 KB; 8-9 / 1.5 KB, sent 7 / 0.85 KB; 9 / 0.9 KB (J2, working tree; `HEAD` measured again alongside: received 12 / 4.9 KB; 11-12, sent 11; 12) |
| Callout from its anchor: open / close (`/regression/callout-keyboard-handover?case=callout`) | J2 | 7-11 / 1.5-1.6 KB; 11-13 | 9-11; 12-13 | | received 5-8 / 1.2-1.4 KB; 6-8, sent 6-8; 6-8 (J2, working tree; `HEAD` alongside) |
| Ten Panels, one opened: mount / first open / unmount (a temporary page) | J2 | 23-31; 7; 44-50 | 23-31; 7; 43-51 | | received 2; 8; 9-16, sent 2; 8; 9-16 (J2, working tree; before = the first-render setup put back) |
| Dropdown of 1,000 items, closed: parent re-render | R2.1, R3.3, C1 | 2.5 / 24.8 KB | 3 / 0.4 KB | 12.8 ms, 30.2 ms | received 3 / 0.75 KB; 11.1 ms, 29.1 ms (C1.1 + R2.1, working tree) |
| Dropdown of 1,000 items: open | R3.3 | 9 / 49.6 KB | 9 / 0.8 KB | 62 ms (browser) | received 9 / 1.6 KB; 62 ms (C1.1 + R2.1, working tree); since R3.3 the items come with each opening instead of with the page: received 7 / 579 KB, 89 ms |
| DataGrid 10k rows: parent re-render, same rows | X1.4, X1.6 | 5.5 / 8.5 KB | | 14.2 ms, 31.5 ms | received 7-11 / 8.5-9.1 KB; 12.1-13.1 ms, 28.9-29.7 ms (X1.4, working tree: the view is not worked out again; the page's RowClass renders the visible rows on every pass, by rule) |
| DataGrid 10k rows: type 10 chars in the search box (60 ms apart) | X1.5 | 51 / 153 KB | 56 / 3.5 KB | | received 16 / 53.4 KB, sent 17 / 2.0 KB (X1.5, working tree) |
| DataGrid 1k rows: column-resize drag, 30 moves over 1 s | X1.3 | 84.5 / 162 KB | 102 / 19.2 KB | | received 77 / 91 KB, sent 102 / 19.1 KB (X1.3, X1.6) (working tree, run of 2026-12-22) |
| DataGrid 1k rows: selection click | X1.1, X1.2 | 9.5 / 9.8 KB | 9 / 1.1 KB | | received 9 / 5.8 KB, sent 9 / 0.8 KB (X1.1, X1.2, working tree) |
| Chart, line of 10k points: first render | X2.* | 5 / 6.99 MB | | 1,440 ms, 1,778 ms | received 5 / 5.55 MB; 1,235 ms, 1,718 ms (working tree, run of 2026-12-22) |
| Same: parent re-render, same data | X2.1 | 6.5 / 5.46 MB | | 224 ms, 642 ms | received 4 / 2.58 MB, the chart's own first size report; 11 ms, 378 ms (working tree, run of 2026-12-22) |
| Same: hover 60 point markers | X2.1, X2.2 | 162.5 / **90.6 MB** | | 17.6 s, 6.6 s of long tasks; 103 hover callbacks | received 194 / 2.85 MB; 21.5 s, 7.2 s of long tasks; 117 hover callbacks (working tree, run of 2026-12-22) |
| Same: 10 wheel-zoom ticks | X2.3 | 16.5 / 17.1 MB | | 2.5 s | received 10 / 11.0 MB; 1.6 s (working tree, run of 2026-12-22) |
| FullCalendar week view, 5k events: hover 48 slots | X3.1 | 150.5 / 4.68 MB | | | 0 (X3.1) (working tree, run of 2026-12-22) |
| FullCalendar month view: drag an event across 30 cells | X3.5, X3.6 | 4 / 72.8 KB | | | received 4 / 72.8 KB, the grid drawn once at the drop (working tree, run of 2026-12-22) |
| AiChat, 60 finished messages: stream a 20 KB answer | A1-A3, A7 | 217 / 1.42 MB (13.8 frames/s, 90 KB/s) | | 166 ms to the first token, 288 ms of long tasks | 202 / 1.29 MB; 98 ms to the first token (A1 items 1 and 3, one run). All four A1 items, two runs: 206-215 / 1.27-1.31 MB; 96-113 ms to the first token. With A2, two runs: 213-214 / 1.28-1.36 MB; 119-139 ms to the first token (no change beyond the spread: the answer is two blocks, a list and a code block, which the parser takes whole on every frame - A4). With A4, two runs: 207-214 / 0.71 MB; 96-97 ms to the first token. With A7 step 1, two runs: 205-211 / 0.71 MB; 100 and 163 ms to the first token (no change: the time to the first token is 96-100 or 147-164 ms from run to run whatever the scheduler does) |
| RichTextEditor: type 20 chars | X7.2 | 8 / 0.8 KB | 8 / 1.7 KB | | received 5 / 0.7 KB, sent 5 / 1.0 KB (working tree, run of 2026-12-22) |
| VirtualKeyboard (value mode): 20 keys | X7.1 | 48 / **487 KB** (24 KB a key) | 60 / 2.6 KB | | received 38-40 / 6.7 KB, sent 40 / 1.7 KB (X7.1, working tree) |

### Browser: WebAssembly (interpreter; main-thread time)

| Scenario | Plan items | Time (.NET / browser) | Long tasks | After |
|---|---|---|---|---|
| 504 mixed components: first render / re-render, nothing changed | phase 1, F2.5 | 163 / 280 ms; 37 / 83 ms | 263 ms; 77 ms | |
| Dropdown of 1,000 items, closed: parent re-render | R2.1, R3.3 | 76 / 168 ms | 166 ms | 26 / 65 ms, 63 ms of long tasks (C1.1 + R2.1, working tree) |
| Dropdown of 1,000 items: open | R3.3 | 318 ms (browser) | 314 ms | 158 ms (C1.1 + R2.1, working tree) |
| Modal: open | J2 | 83 ms to focus | 91 ms | 85-86 ms to focus, 97-99 ms of long tasks (J2, working tree; `HEAD` alongside: 87-88 ms, 95 ms - no change without a circuit) |
| DataGrid 10k rows: parent re-render, same rows | X1.4 | 24 / 57 ms | 56 ms | 20.6 / 44.1 ms, no long task (X1.4, working tree) |
| DataGrid 10k rows: type 10 chars in the search box | X1.5 | | 458 ms | one long task of 463 ms, the search of 10k rows itself (X1.5, working tree) |
| DataGrid 1k rows: column-resize drag (1 s) / selection click | X1.3; X1.1 | | 98 ms; 0 | |
| Chart, 10k points: first render / parent re-render | X2.1 | 3,321 / 8,640 ms; 2,279 / 4,808 ms | 8.6 s; 4.8 s | |
| Chart: hover 60 point markers | X2.1, X2.2 | **295 s** (about 4.9 s a hover) | 293 s | |
| Chart: 10 wheel-zoom ticks | X2.3 | 26 s | 25.6 s | |
| FullCalendar week view: hover 48 slots / month drag | X3.1; X3.5 | 6.2 s; 2.2 s | 5.1 s; 1.9 s | |
| AiChat: stream a 20 KB answer after 60 messages | A1-A3 | 464 ms to the first token; 11.2 s | 1.0 s (90 ms per streamed second) | 295 ms to the first token; 0.74 s (69 ms per streamed second) (A1 items 1 and 3, one run). All four A1 items, two runs: 261-263 ms to the first token; 0.65 s (61 ms per streamed second). With A2, two runs: 267-280 ms to the first token; 0.71-0.88 s (65-69 ms per streamed second; unchanged, as on Server). With A4, two runs: 263 ms to the first token; 0.67-0.70 s (66-68 ms per streamed second; no change beyond the spread). With A7 step 1, two runs: 262-264 ms to the first token; 0.67-0.69 s (66-67 ms per streamed second; no change) |
| TextField, NumberField, Carousel, DateRangePicker, RichTextEditor, VirtualKeyboard gestures | phase 2 | no long task in any | 0 | |

### Browser: the tests that existed (median of two runs)

| Scenario | Server: .NET / browser | WASM: .NET / browser | After |
|---|---|---|---|
| ActionButton: render 1,000 / re-render 1,000 | 123 / 215 ms; 25 / 357 ms | 245 / 493 ms; 169 / 518 ms | |
| ActionButton: render 2,000 | 221 / 468 ms | 487 / 948 ms | |
| Dropdown (10 items each): render 500 / re-render 500 | 292 / 500 ms; 55 / 235 ms | 762 / 1,546 ms; 506 / 1,141 ms | |
| DataGrid 100k rows: render / sort / filter / scroll to the end | 128 / 152; 106 / 131; 32 / 56; – / 98 ms | 484 / 621; 1,024 / 1,159; 577 / 869; – / 282 ms | |
| DataGrid 10k rows: group | 44 / 60 ms | 138 / 215 ms | |
| FullCalendar 5k events: month render / next month | 186 / 218; 64 / 75 ms | 491 / 1,448; 1,331 / 2,202 ms | |
| FullCalendar: timeline month render / next month | 242 / 557; 216 / 385 ms | 730 / 3,642; 2,515 / 6,371 ms | |

### Allocations (`ComponentAllocations`, per instance, median of 15 samples)

The 22 components, 1,000 instances (two runs; the bytes are identical, the times are run 2's):

| Component | Create: allocated | Create: retained | Create: time | Rebuild: allocated | Rebuild: time | After |
|---|---:|---:|---:|---:|---:|---|
| BitButton | 5,738 B | 4,221 B | 7.3 µs | 4,139 B | 5.4 µs | 2,653 B created, 1,915 B rebuilt (F2, F3) |
| BitActionButton | 6,097 B | 4,373 B | 8.6 µs | 4,331 B | 6.8 µs | 2,652 B created, 1,987 B rebuilt (F2, F3) |
| BitToggleButton | 5,729 B | 4,253 B | 8.5 µs | 4,043 B | 7.6 µs | 2,849 B created, 1,843 B rebuilt (F2, F3) |
| BitIcon | 3,901 B | 3,297 B | 5.6 µs | 2,675 B | 5.0 µs | 2,269 B created, 1,691 B rebuilt (F2, F3) |
| BitText | 3,772 B | 3,241 B | 3.6 µs | 2,515 B | 3.6 µs | 2,116 B created, 1,523 B rebuilt (F2, F3) |
| BitLink | 5,603 B | 4,166 B | 3.6 µs | 3,955 B | 2.9 µs | 2,619 B created, 1,875 B rebuilt (F2, F3) |
| BitLabel | 3,108 B | 2,825 B | 1.7 µs | 1,955 B | 1.6 µs | 1,996 B created, 1,491 B rebuilt (F2, F3) |
| BitImage | 7,838 B | 4,801 B | 7.6 µs | 4,804 B | 4.5 µs | 6,648 B created, 4,724 B rebuilt (F2, F3) |
| BitSeparator | 3,676 B | 3,177 B | 1.9 µs | 2,500 B | 1.7 µs | 2,036 B created, 1,508 B rebuilt (F2, F3) |
| BitBadge | 3,964 B | 3,313 B | 2.7 µs | 2,428 B | 2.4 µs | 2,596 B created, 1,964 B rebuilt (F2, F3) |
| BitTag | 4,157 B | 3,529 B | 2.5 µs | 2,684 B | 2.3 µs | 2,493 B created, 1,692 B rebuilt (F2, F3) |
| BitPersona | 4,508 B | 3,881 B | 2.9 µs | 2,732 B | 2.7 µs | 3,796 B created, 2,628 B rebuilt (F2, F3) |
| BitStack | 3,428 B | 3,145 B | 2.5 µs | 2,004 B | 2.4 µs | 2,388 B created, 1,652 B rebuilt (F2, F3) |
| BitGrid | 5,351 B | 4,983 B | 2.9 µs | 3,324 B | 2.3 µs | 4,463 B created, 3,108 B rebuilt (F2, F3) |
| BitSpacer | 3,148 B | 2,849 B | 1.5 µs | 2,036 B | 1.4 µs | 1,996 B created, 1,524 B rebuilt (F2, F3) |
| BitCard | 4,469 B | 3,785 B | 3.0 µs | 2,916 B | 2.8 µs | 2,789 B created, 1,924 B rebuilt (F2, F3) |
| BitScrollablePane | 3,717 B | 3,313 B | 2.2 µs | 2,076 B | 1.8 µs | 2,357 B created, 1,492 B rebuilt (F2, F3) |
| BitCircleLoading | 5,551 B | 4,975 B | 3.2 µs | 3,588 B | 2.8 µs | 4,175 B created, 2,908 B rebuilt (F2, F3) |
| BitTextField | 8,030 B | 6,755 B | 6.2 µs | 4,218 B | 4.4 µs | 6,510 B created, 3,642 B rebuilt (F2, F3) |
| BitCheckbox | 5,987 B | 4,719 B | 3.9 µs | 2,980 B | 3.1 µs | 4,699 B created, 2,412 B rebuilt (F2, F3) |
| BitToggle | 6,070 B | 5,177 B | 3.8 µs | 3,780 B | 3.0 µs | 4,774 B created, 3,204 B rebuilt (F2, F3) |
| BitSearchBox | 8,430 B | 6,947 B | 4.5 µs | 4,418 B | 3.5 µs | 6,926 B created, 3,858 B rebuilt (F2, F3) |

The item and Extras groups (`items`: 50 instances; `extras`: 10):

| Scenario | Create: allocated | Create: retained | Create: time | Rebuild: allocated | Rebuild: time | After |
|---|---:|---:|---:|---:|---:|---|
| BitDropdown, 200 items | 547,164 B | 442,037 B | 886 µs | 367,657 B | 537 µs | 499,845 B created, 1,115 B rebuilt (C1.1, F4, F2-F3) |
| BitNav, 200 items | 2,042,777 B | 1,162,224 B | 2,950 µs | 1,332,115 B | 2,531 µs | 1,518,524 B created, 825,107 B rebuilt (F2-F4) |
| BitChoiceGroup, 200 items | 701,728 B | 543,416 B | 871 µs | 463,727 B | 745 µs | 649,934 B created, 419,421 B rebuilt (F2-F4) |
| BitDataGrid, 200 rows × 6 columns | 11,043,134 B | 7,310,335 B | 15.6 ms | 2,087,622 B | 3.4 ms | |
| BitChart, line of 3,000 points | 14,804,324 B | 10,740,305 B | 27.6 ms | 13,750,522 B | 21.1 ms | |

### Micro-benchmarks (`micro`, CoreCLR, median of 9 rounds)

| Benchmark | Time per call | Allocated per call | After |
|---|---:|---:|---|
| `GetValueFromProperty<string>(item, "Text")` | 79-83 ns | 0 B | |
| `GetValueFromProperty<bool>(item, "IsEnabled", false)` | 31-34 ns | 24 B | |
| compiled `Func<object, string>` / `Func<object, bool>` | 1.2-1.3 ns | 0 B | |
| compiled `Func<object, object>` + unbox (bool) | 4.1-4.6 ns | 24 B | |
| direct lambda | 0.9-1.1 ns | 0 B | |
| `BitButton.SetParametersAsync`, 5 parameters, `Class` changing (with its render) | 2.8-5.2 µs (two runs) | 840 B | |
| The same, nothing changing | 1.2-1.3 µs | 760 B | |
| Reference: a plain `ComponentBase` with the same 5 parameters | 0.6 µs | 0 B | |

Not measured yet: the getters under the WebAssembly interpreter (`micro` runs on CoreCLR only).

### Bundles (fresh build of `e1d44412a4`)

| Bundle | Raw | gzip -9 | brotli 11 | After |
|---|---:|---:|---:|---|
| `bit.blazorui.css` (= `bit.blazorui.fluent.css`) | 1,553,800 B | 166,299 B | 115,791 B | 1,554,418 / 166,427 / 116,195 B |
| `bit.blazorui.extras.css` | 492,395 B | 57,455 B | 43,545 B | 492,630 / 57,517 / 43,678 B |
| `bit.blazorui.ai.css` | 78,387 B | 10,572 B | 9,235 B | 78,819 / 10,674 / 9,272 B |
| `bit.blazorui.js` | 265,314 B | 74,378 B | 63,288 B | 269,677 / 75,827 / 64,555 B: the open and close calls (J2), the per-frame gestures (J1) |
| `bit.blazorui.extras.js` | 786,905 B | 223,143 B | 186,013 B | 789,665 / 224,262 / 187,027 B |
| `bit.blazorui.ai.js` | 27,078 B | 8,605 B | 7,710 B | 27,757 / 8,798 / 7,874 B |

---

## Checklist

### Phase 1 - Foundation (`01-foundation.md`)

- [ ] F1 `IHandleEvent` on `BitComponentBase`: `SkipEventRender()` and `RendersAfterEvents` (opt-in) - implemented in the working tree 2026-12-17, awaiting its PR; no before/after number of its own (opt-in, nothing skips yet)
- [ ] F2.1 Generated `SetParametersAsync` not `async` without `[CallOnSetAsync]` - done in the working tree 2026-12-22, awaiting its PR
- [ ] F2.2 `ulong` bits instead of the generated `bool[]` - done in the working tree 2026-12-22, awaiting its PR
- [ ] F2.3 Flags enums instead of `HashSet<string>` in BitInputBase, BitTextInputBase, BitLoadingBase - done in the working tree 2026-12-22, awaiting its PR
- [ ] F2.4 The 17 item/option classes on `ComponentBase`: no dictionary; a light base with the lifecycle copy - done in the working tree 2026-12-22, awaiting its PR: the view walked directly, the lifecycle written into each class by the generator rather than a public base
- [ ] F2.5 Change-gated rendering attribute (opt-in): Icon, Separator, Spacer, Badge first - dropped 2026-12-22, measured: Blazor already skips a child whose parameters are all strings, numbers, enums and bools that did not change, so the six candidates render 0 times over 10 parent renders; what does render them is a fresh handler or fragment, which the gate would have to count as changed
- [ ] F3.1 Builders driven by virtual methods; registrar lists on first use - done in the working tree 2026-12-22, awaiting its PR: the first three registrars kept in the builder itself, the shared one the component instead of two delegates; the 164 `Register` calls stay
- [ ] F3.2 Pooled parameter dictionary instead of one kept per instance - done in the working tree 2026-12-22, awaiting its PR: one dictionary a thread
- [ ] F3.3 `_htmlAttributes` created on first write - done in the working tree 2026-12-22, awaiting its PR
- [ ] F3.4 Lazy rate limiter in text inputs, Dropdown, TagsInput - done in the working tree 2026-12-22, awaiting its PR
- [ ] F3.5 `BitCssClasses.Color`/`Size` static tables - done in the working tree 2026-12-22, awaiting its PR
- [ ] F3.6 Stack/Spacer default style as constants - done in the working tree 2026-12-22, awaiting its PR
- [ ] F3.7 ScrollablePane's actioned registrar → `BitCssParts` - done in the working tree 2026-12-22, awaiting its PR
- [ ] F4 Cached item getters; cached `op_Implicit`; accessor per `NameSelectors` entry - implemented in the working tree 2026-12-20, awaiting its PR
- [ ] F5.1 `BitIconInfo` CSS cache (static fallback cache + instance cache) - implemented in the working tree 2026-12-20, awaiting its PR; the leaf components too, the item helpers left
- [ ] F5.2 Non-LINQ token-list joiner (describedby in 18 components) - done in the working tree 2026-12-21, awaiting its PR: `BitStringJoin.Join` for the describedby, class and style lists of that shape (51 sites, core and Extras)
- [ ] F5.3 `.ToString().ToLower()` → literals/tables (52 sites + MarkdownViewer `Dir`) - done in the working tree 2026-12-21, awaiting its PR: literals for the bools, `BitHtmlEnumValues` and tables for the enums (38 sites); the interop calls and the Markdown renderers left
- [ ] F5.4 Debouncer/throttler without exceptions; CTS recreated only when handed out - done in the working tree 2026-12-21, awaiting its PR
- [ ] F5.5 BitMask parse cache - done in the working tree 2026-12-21, awaiting its PR: the layouts kept (the last one checked by reference), a stack buffer, and BitTextField keeping its last value laid out
- [ ] F5.6 `BitScriptLoader.EnsureScript` dictionary - done in the working tree 2026-12-22, awaiting its PR
- [ ] F5.7 `BitThemeProvider` caching - done in the working tree 2026-12-22, awaiting its PR: a snapshot of the theme's tokens, nothing built again while none changed
- [ ] F6.1 Generated cascade accessors and hook delegates; `IsSupplied` bitmask - done in the working tree 2026-12-22, awaiting its PR: what a merged copy supplies is read once per component type instead of by every component; no generated accessors (size)
- [ ] F6.2 Cached `IsCopy`; no unconditional builder resets - done in the working tree 2026-12-22, awaiting its PR for `IsCopy`; the builder resets stay: telling whether a reset is due takes a snapshot of the cascaded values per component per render, which costs more than the rebuild it saves
- [ ] F6.3 Snapshot comparison without materializing - dropped 2026-12-22, measured: a `BitParams` of five params objects rendered again with equal values allocates 4.9 KB, 1.8 KB of it the page's own new objects; a generated comparison for each of the ~150 params types would add more to every app's download than the ~3 KB per render is worth
- [ ] F6.4 Single `BitCascadeParameter` lookup - done in the working tree 2026-12-22, awaiting its PR
- [ ] F6.5 Culture fingerprint memo - dropped 2026-12-22: a `CultureInfo` can be changed in place and an inline one is a new instance on every render, so a memo per instance would be wrong for the one and never hit for the other
- [ ] F6.6 `HtmlAttributes` merge fast path - done in the working tree 2026-12-22, awaiting its PR

### Phase 2 - Render scoping (`02-render-scoping.md`)

Phase 0 test: an unbound `EventCallback` (`: default`) leaves no attribute - done, `Tests/Bit.BlazorUI.Tests/Performance/EventCallbackBindingTests.cs`.

R1 - handlers:

- [ ] R1.1 Carousel - implemented in the working tree 2026-12-17, awaiting its PR: a 40-move sweep went from 136 frames (42 KB) to 6 (1.4 KB) on Server, 23 renders to 0; J1.4 (the drag in JS) still open
- [ ] R1.2 NumberField wheel - implemented in the working tree 2026-12-17, awaiting its PR: 20 wheel ticks over unfocused fields, 20 renders and 34.5 frames before, none after
- [ ] R1.3 NumberField spin buttons - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] R1.4 Picker and Calendar spin buttons - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] R1.5 Modal keydown - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] R1.6 Panel keydown (now; then the Modal split) - implemented in the working tree 2026-12-22, awaiting its PR (bound while an Escape does something, renders only for one); the split - the script dismissing, as Modal's does - not made: with the binding gone while closed and the renders gone while open, it would save one message per key typed in an open panel, against moving the default-prevented and composition checks of `setupEscapeGuard`
- [ ] R1.7 Callout keydown - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] R1.8 TextField - implemented in the working tree 2026-12-22, awaiting its PR: focus, 10 characters and a blur, 35 renders before, 13 after
- [ ] R1.9 SearchBox - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] R1.10 Checkbox, Toggle - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] R1.11 Pickers: one focus handler - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] R1.12 DateRangePicker hover - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] R1.13 TimePicker/CircularTimePicker wheel and dial focus - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] R1.14 OtpInput focus - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] R1.15 Callout hover - implemented in the working tree 2026-12-22, awaiting its PR: 10 hovers over a closed callout, 20 renders before, none after
- [ ] R1.16 DropMenu hover - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] R1.17 Tooltip quick wins (then J6.1) - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] R1.18 Swiper - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] R1.19 Image - done in the working tree 2026-12-21, awaiting its PR
- [ ] R1.20 Link - done in the working tree 2026-12-21, awaiting its PR
- [ ] R1.21 Button, ActionButton - done in the working tree 2026-12-21, awaiting its PR
- [ ] R1.22 Persona - done in the working tree 2026-12-21, awaiting its PR
- [ ] R1.23 Rating - implemented in the working tree 2026-12-22, awaiting its PR (`mouseover` kept, see the log)
- [ ] R1.24 SnackBar flag-only handlers - implemented in the working tree 2026-12-22, awaiting its PR (the key-up and the pointer-down stay bound and render nothing, see the log)
- [ ] R1.25 Nav focus - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] R1.26 TagsInput drag - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] R1.27 Accordion focus tracking - dropped 2026-12-22: its renders are skipped already, and asking the script at the collapse would come too late on Server, where the browser has moved the focus out of the closed panel before the round trip arrives - the focus would no longer go back to the header
- [ ] R1.28 DatePicker time inputs focus - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] R1.29 Pivot tab dragenter - implemented in the working tree 2026-12-22, awaiting its PR

R2 - item gates:

- [ ] R2.1 Dropdown items - gate implemented in the working tree 2026-12-17 (Items API: `_BitDropdownItem.ShouldRender` on `ItemsRenderVersion`); `@key` not added (Blazor throws on duplicate keys, which an app's items may have); `RefreshOptions` and the Options API unchanged
- [ ] R2.2 Nav children - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] R2.3 ChoiceGroup items + key - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] R2.4 MenuButton items + cached attribute dictionaries - the dictionaries made once per row in the working tree 2026-12-21, awaiting its PR; the per-row gate dropped 2026-12-22: a menu's items are in the page only while it is open (R3.2), where every render is one of its own
- [ ] R2.5 Timeline items + key - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] R2.6 FileUpload rows - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] R2.7 ButtonGroup items + cached callbacks - the callbacks bound where something answers them, implemented in the working tree 2026-12-22, awaiting its PR; the item gate dropped: a group is a handful of buttons
- [ ] R2.8 SnackBar item component - dropped 2026-12-22: a few notices at a time, so an event renders few items
- [ ] R2.9 Carousel/Swiper slide host - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] R2.10 NavBar items - dropped 2026-12-22: a bar holds a handful of items, and a navigation that leaves its selection alone renders none of them now (R5.2)
- [ ] R2.11 TagsInput chips `@key` - dropped 2026-12-22: few chips, against the risk the plan names: the focus goes back by index, and a tag entered twice needs a key by occurrence

R3 - closed popups:

- [ ] R3.1 DatePicker grid - implemented in the working tree 2026-12-20, awaiting its PR
- [ ] R3.2 DateRangePicker grid - implemented in the working tree 2026-12-20, awaiting its PR
- [ ] R3.3 Dropdown list - implemented in the working tree 2026-12-22, awaiting its PR (`Items` API; the callout is measured after the render that adds the items)
- [ ] R3.4 MenuButton menu - implemented in the working tree 2026-12-20, awaiting its PR
- [ ] R3.5 TimePicker/CircularTimePicker callout and dial - implemented in the working tree 2026-12-20, awaiting its PR
- [ ] R3.6 DropMenu default lazy + drop after close (BreakingChanges.md, sign-off) - dropped, decided 2026-12-22: the default stays, the content being the app's own (PLAN.md, question 2); the library's own, BitNotificationCenter's (X7.9), is lazy
- [ ] R3.7 Callout `LazyRender` default (BreakingChanges.md, sign-off) - dropped, decided 2026-12-22: the default stays (as R3.6); BitPopConfirm's callout is lazy
- [ ] R3.8 Tooltip `LazyRender` default (BreakingChanges.md, sign-off) - dropped, decided 2026-12-22: the text has to be in the page for the `aria-describedby` that names it

R4 - forms:

- [ ] R4.1 `OnValidateStateChanged` renders only on change - implemented in the working tree 2026-12-17, awaiting its PR: a form of 20 inputs, one field changed, 40 input renders before, 21 after
- [ ] R4.2 Validation messages enumerated once - implemented in the working tree 2026-12-17, awaiting its PR (the per-pass read stays, now one enumeration)
- [ ] R4.3 Per-pass/per-render validation work trimmed - dropped 2026-12-22: the pass is skipped already without an `EditContext` or with `NoValidate`; what is left to avoid are the framework's own iterators
- [ ] R4.4 Cached splatted-attribute lookup (L) - dropped 2026-12-22: a scan of the few attributes splatted, which allocates nothing

R5 - redundant renders:

- [ ] R5.1 Nav location change - done in the working tree 2026-12-21, awaiting its PR
- [ ] R5.2 NavBar location change - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] R5.3 Nav `RefreshOptions` only on a nav-level change - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] R5.4 Carousel navigation (one JS call, not the timer) - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] R5.5 CircularTimePicker drag - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] R5.6 DropMenu Open/Close/Toggle - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] R5.7 Dialog dismiss shake - dropped 2026-12-22: one extra render per refused dismiss
- [ ] R5.8 Splitter drag start/end - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] R5.9 SearchBox open delay - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] R5.10 Header/Footer reveal - dropped 2026-12-22: one render per transition, and a class toggled by the script is overwritten by the next render
- [ ] R5.11 Icon `OnClick` reset - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] R5.12 Trailing renders after an await (Pivot, ButtonGroup, ColorPicker, FileInput, Chart) - done in the working tree 2026-12-21, awaiting its PR

R6 - cascades:

- [ ] R6.1 CascadingValueProvider (BreakingChanges.md if a default changes) - documented in the working tree 2026-12-22 (`IsFixed`), awaiting its PR; no default changed
- [ ] R6.2 FullCalendar cascades - dropped 2026-12-22: structural: the views, cells and event blocks rely on the cascades to render them, and X3.1 and X3.2 took the cost out of what they draw
- [ ] R6.3 AppShell cascades - dropped 2026-12-22: few subscribers, in a root layout that rarely renders

### Phase 3 - JS interop and scripts (`03-js-interop-and-scripts.md`)

- [ ] J1.1 `Swipes.ts` report flags + rAF - implemented in the working tree 2026-12-17, awaiting its PR: the swipe of a picker, Dropdown, DropMenu or Callout no longer calls .NET per move (was a start, every move and an end, all to empty methods); a Panel reports only the steps its consumer binds, moves once a frame
- [ ] J1.2 `Draggables.ts` - implemented in the working tree 2026-12-17, awaiting its PR: zero calls per drag (was a start, every move and an end) - the script swallows the click that ends a drag itself; the box is measured once per drag, not twice per move
- [ ] J1.3 SwipeTrap handler flags + per-frame default - implemented in the working tree 2026-12-17, awaiting its PR: only the bound steps are reported; with `Throttle` 0 the moves go once a frame, one call in flight
- [ ] J1.4 Carousel drag in JS - dropped 2026-12-22: the moves are bound only during a press since R1.1, and the first one past the threshold decides the drag
- [ ] J1.5 NumberField wheel registration without focus churn - implemented in the working tree 2026-12-22, awaiting its PR (one `registerSpinInput` call for the keys and the wheel)
- [ ] J2 `Utils.openSurface`/`closeSurface` for Modal, Panel, Dialog; Callout open/close in one call each; Panel setup deferred - implemented in the working tree (Modal, Panel and Dialog 2026-12-20; the callout and the deferred Panel setup 2026-12-21), awaiting its PR
- [ ] J3.1 MediaQuery re-setup only on change - implemented in the working tree 2026-12-20, awaiting its PR
- [ ] J3.2 NavBar drawer listener only on change - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] J3.3 Pivot refresh only on change; `updateMenu` read/write phases - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] J3.4 TextField ghost text in JS - dropped 2026-12-22: opt-in, and one call per render while a suggestion shows; the push on every render is what brings the ghost back after a key that reports nothing
- [ ] J3.5 Auto-height in JS (TextField, AI PromptInput) - implemented in the working tree 2026-12-22, awaiting its PR for the TextField; the PromptInput was done with A10
- [ ] J3.6 Carousel measurements and first-render calls - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] J3.7 Pivot prevented keys without allocation - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] J4.1 `FastInvoke` for the synchronous Utils reads - implemented in the working tree 2026-12-22, awaiting its PR (`Read<T>`)
- [ ] J4.2 `IJSRuntimeFastExtensions` timeout bug - fixed in the working tree 2026-12-21, awaiting its PR
- [ ] J4.3 Runtime-type probe fast path - dropped 2026-12-22: tens of nanoseconds beside an interop call
- [ ] J4.4 `BitScriptLoader.EnsureLoaded` cache - dropped 2026-12-22: tens of nanoseconds beside an interop call
- [ ] J5.1 Callouts read/write phases, persistent probe - dropped 2026-12-22: an opening is one call since J2, and a page seldom holds two callouts open; not measured further
- [ ] J5.2 Stickies shared listener/observer, rAF - dropped 2026-12-22: the evaluation runs once per frame already, and a page holds one or two stickies; not measured further
- [ ] J5.3 Headers/Footers rAF - dropped 2026-12-22: one header and one footer per page (L)
- [ ] J5.4 Callouts global listeners early return; cached `MediaQueryList` - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] J5.5 Focus trap both-ends scan - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] J5.6 Tooltips shown set - dropped 2026-12-22: one query per press, only with tooltips on the page (L)
- [ ] J5.7 Theme keys `Set` - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] J5.8 ThemeColorMeta signature filter - dropped 2026-12-22: opt-in, and a read per scroll lock (L)
- [ ] J6.1 Tooltip show/hide in JS; delegated setup - dropped 2026-12-22: structural: the delays, the callbacks and the escape claim would live in the script; the binding of its events went with R1.17
- [ ] J6.2 Delegated prevent-keys/button-keys registrations - dropped 2026-12-22: structural: one call per instance on the first render, sent in one batch; a delegated listener needs markup and trimming entries for eight components
- [ ] J6.3 Callout aria and hover-device at load - dropped 2026-12-22: one call per callout at load (L)
- [ ] J6.4 Shared observers; BitLazy without unregister calls - dropped 2026-12-22: one call per element, sent in the batch of its render; not measured further
- [ ] J7.1 Shared per-script document listeners - implemented in the working tree 2026-12-22, awaiting its PR (CircularTimePicker, FileUpload's paste); `BitFileInput.ts` has none to share
- [ ] J7.2 Image hydration batch - dropped 2026-12-22: only for prerendered pictures, their calls sent in one batch
- [ ] J7.3 Carousel cursor in CSS - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] J7.4 TextRotator preference cache; pause while hidden - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] J7.5 AppShell scroll persistence debounce - implemented in the working tree 2026-12-22, awaiting its PR

### Phase 4 - Core components (`04-core-components.md`)

- [ ] C1 Calendar/DatePicker/DateRangePicker: per-render struct, cached labels, `[CallOnSet]` lookups, icon classes, DayButton style - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] C1 CircularTimePicker dial numbers - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] C1 Dropdown: caches kept across passes (item 1 implemented in the working tree 2026-12-17, maintainer decision on in-place edits, `BreakingChanges.md`); folded text cache; search keystroke; small items - the rest closed 2026-12-22: `BitDiacritics` folds by a table and hands ASCII text back as it is, and an item folds its text only when it renders; a keystroke renders the field alone, the items being gated (R2.1), and has to, since the box is bound to the text; the check icon is worked out once per render; the overflow text is a string per render of a collapsed selection (L)
- [ ] C1 ListBox: HashSet, allocations, registration - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] C1 NumberField: value formatting cache; prevent-keys compare - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] C1 SearchBox: highlight/filter caches, reference check, `for` loop - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] C1 OtpInput per-input getters - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] C1 TagsInput: suggestions cache, tag class, callbacks - implemented in the working tree 2026-12-22, awaiting its PR; the suggestions are not kept: they hang on the text typed, which is what renders them
- [ ] C1 ChoiceGroup per-item cache - implemented in the working tree 2026-12-22, awaiting its PR (with R2.3)
- [ ] C1 Slider marks cache invalidation and styles - done in the working tree 2026-12-21 (the value labels' width with it), awaiting its PR
- [ ] C1 FileUpload/FileInput: extensions, index dictionary, per-render scans, accept value - implemented in the working tree 2026-12-22, awaiting its PR (with R2.6); the passes over the files once per event are left
- [ ] C1 ColorPicker presets and channel fields - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] C2 Nav: SyncItems, Flatten, disposal, per-item flags, keys, ancestors set - implemented in the working tree 2026-12-22, awaiting its PR (with R2.2)
- [ ] C2 NavBar: IsTabStop, class/style, SyncItems - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] C2 BitNavUrlMatcher cache - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] C2 Pivot: `@key` (correctness), style/class, key shortcuts - implemented in the working tree 2026-12-22, awaiting its PR; the `@key` was a fix (a removed tab's panel left in the page)
- [ ] C2 MenuButton: current set, `ShowCheckColumn` hoist, per-item icon/text - done in the working tree 2026-12-21, awaiting its PR (item 4 is R2.4, F5.2, F5.3)
- [ ] C2 ButtonGroup: active item once, HashSet, index - implemented in the working tree 2026-12-22, awaiting its PR but for the active item, looked for once per event
- [ ] C2 Breadcrumb: accessors once, Items compare - dropped 2026-12-22: a trail of a few items, whose accessors F4 made cheap
- [ ] C2 Stepper fast paths - dropped 2026-12-22: a few steps
- [ ] C3 Panel snap points and shell strings - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] C3 Modal parameter object - dropped 2026-12-22: about fifty merges per pass of an open or closed dialog, few per page (L)
- [ ] C3 Callout styles/classes once - dropped 2026-12-22: two short strings per render of a callout (L)
- [ ] C3 SnackBar removal via animationend - dropped 2026-12-22: it holds a notice for 200 ms more under reduced motion, and renders nothing meanwhile (L)
- [ ] C3 Message countdown - dropped 2026-12-22: four checks a second of one countdown (L)
- [ ] C3 Persona caches - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] C3 Shimmer animation style - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] C3 BitLoading wrapper as RenderFragment - dropped 2026-12-22: one more component per loader, few per page (L)
- [ ] C4 Icon `ResolveIcon` early return - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] C4 Image attributes cache, lazy fields - dropped 2026-12-22: the dictionary goes with the attributes of the picture, few per page rendering more than once
- [ ] C4 Link icon CSS - dropped 2026-12-22: a link renders with its page alone, one icon each
- [ ] C4 BasicList appends, `ItemKey`, `@key` - implemented in the working tree 2026-12-22, awaiting its PR; `ItemKey` added (decided 2026-12-22)
- [ ] C4 Timeline item classes - implemented in the working tree 2026-12-22, awaiting its PR (with R2.5)
- [ ] C4 Carousel/Swiper dots - dropped 2026-12-22: a handful of dots per carousel
- [ ] C4 CodeBlock segments and `ChildContent` read; highlighter span lookups - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] C4 GridItem breakpoints, Spacer gaps, Separator, Element, Sticky - dropped 2026-12-22: constant and small per instance (L)

### Phase 5 - Extras (`05-extras.md`)

- [ ] X1.1 DataGrid row/cell gates, per-column constant strings, `@ondrop` only with reorder - implemented in the working tree 2026-12-20 (without the per-column strings), awaiting its PR
- [ ] X1.2 DataGrid cell/row handlers - implemented in the working tree 2026-12-20, awaiting its PR
- [ ] X1.3 DataGrid resize in JS - implemented in the working tree 2026-12-22, awaiting its PR as far as it went: a move that changes no width renders nothing. The drag itself stays in .NET, which follows the width of every row of the grid
- [ ] X1.4 DataGrid client pipeline gating (BreakingChanges.md or opt-in) - implemented in the working tree 2026-12-20 (BreakingChanges.md, the in-place-edit rule), awaiting its PR
- [ ] X1.5 DataGrid search/filter boxes without grid renders - implemented in the working tree 2026-12-20, awaiting its PR
- [ ] X1.6 DataGrid `@Columns` gate - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] X1.7 DataGrid per-cell helpers, `HeaderRowCount` - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] X1.8 DataGrid property accessor without `Expression.Compile` (measure first) - implemented in the working tree 2026-12-22, awaiting its PR for an app that generates no code at run time (Native AOT): read through the properties, 45-120 ns and no allocation for the interpreted expression's 203-291 ns and 160 B; WebAssembly keeps the compiled getter, not measured
- [ ] X1.9 DataGrid selection label - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] X1.10 DataGrid filter operand pre-coercion - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] X1.11 DataGrid infinite batches incremental - implemented in the working tree 2026-12-22, awaiting its PR for the row numbers; the aggregates are worked out over all the rows, since a custom one can be any function of them
- [ ] X2.1 Chart scene rebuild gating - implemented in the working tree 2026-12-21, awaiting its PR
- [ ] X2.2 Chart hover, primitive `ShouldRender`, legend handlers - implemented in the working tree 2026-12-21 but for the hover overlay as a child and the hit-test in JS, awaiting its PR
- [ ] X2.3 Chart pan/zoom/pinch/drag box in JS - implemented in the working tree 2026-12-21 (one call a frame, the drag box drawn by the script), awaiting its PR; a zoom still rebuilds the scene
- [ ] X2.4 Chart path formatting - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] X2.5 Chart primitive attribute and polygon strings - implemented in the working tree 2026-12-22, awaiting its PR for the polygons
- [ ] X2.6 Chart tooltip payload lazy - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] X3.1 FullCalendar week/day slots - implemented in the working tree 2026-12-21, awaiting its PR; the per-slot labels left
- [ ] X3.2 FullCalendar day buckets, visible range - implemented in the working tree 2026-12-21, awaiting its PR
- [ ] X3.3 FullCalendar week/day grouping - dropped 2026-12-22: the week and day views render only on state changes since X3.1, and a cache would miss events edited in place
- [ ] X3.4 FullCalendar parameter passes - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] X3.5 FullCalendar drag handlers (empty dragover; timeline dragenter); delete `_BitFcDroppableArea` - the handlers done in the working tree 2026-12-21, awaiting its PR; `_BitFcDroppableArea` deleted (decided 2026-12-22, BreakingChanges.md)
- [ ] X3.6 FullCalendar state change re-renders - dropped 2026-12-22: with R6.2
- [ ] X3.7 FullCalendar resize moves - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] X3.8 FullCalendar timeline month - dropped 2026-12-22: the drag events come only during a drag, and the grouping runs only with a render that changed something
- [ ] X3.9 FullCalendar day view clock - dropped 2026-12-22: the now line moves with every one of the timer's renders
- [ ] X4 InfiniteScrolling pages - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] X5.1 CommandPalette - implemented in the working tree 2026-12-22, awaiting its PR for the hover; the groups are not kept: they follow the search
- [ ] X5.2 AccordionList - implemented in the working tree 2026-12-22, awaiting its PR for the keys; no item gate: an item reads a dozen parameters of the list
- [ ] X5.3 ResourceTimeline rows window, `OnViewChanged` flag - implemented in the working tree 2026-12-22, awaiting its PR for the flag; the rows window is left: comparing 1,000 rows takes 0.23 ms
- [ ] X5.4 Virtualize eviction - dropped 2026-12-22: only past 600 measured rows, per window loaded (L)
- [ ] X5.5 CountryPicker/TimeZonePicker rows and search - implemented in the working tree 2026-12-22, awaiting its PR for the rows; the search is left: it splits a term only where it holds a space, 420 short strings at most
- [ ] X5.6 MarkdownViewer `ShouldRender`; append path - `ShouldRender` implemented in the working tree 2026-12-21, awaiting its PR; the append path not done
- [ ] X5.7 NavPanel search cache - dropped 2026-12-22: a cache would miss items edited in place with their count kept (L)
- [ ] X6.1.1 Kanban no-op renders (F1) - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] X6.1.2 Kanban isolated cards, cached templates - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] X6.1.3 Kanban search debounce - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] X6.1.4 Kanban drop index - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] X6.1.5 Kanban counts and classes - dropped 2026-12-22: a few classes per column (L)
- [ ] X6.2.1 Dashboard echo re-render (opt-in) - dropped 2026-12-22: an opt-in parameter to add, while the budgets of a large dashboard pass
- [ ] X6.2.2 Dashboard per-pass allocations - dropped 2026-12-22: a few lists per pass, by the number of kinds (L)
- [ ] X6.3.1 TileLayout isolated tiles - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] X6.3.2 TileLayout resize step render - implemented in the working tree 2026-12-22, awaiting its PR (a step draws the tile it resizes)
- [ ] X6.3.3 TileLayout metrics at pointerdown - dropped 2026-12-22: reading the style lays the page out only after a span changed, which happens once per cell crossed
- [ ] X6.3.4 TileLayout `Place()` - dropped 2026-12-22: per announcement of a drop (L)
- [ ] X6.3.5 TileLayout no-op drag end - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] X6.4.1 BlockEditor echo skip, panels as children, per-block gate - implemented in the working tree 2026-12-21 as a gate around all the blocks, awaiting its PR; the echo still renders the chrome, no gate per block
- [ ] X6.4.2 BlockEditor image markup cache - dropped 2026-12-22: the image block behind its gate renders, and is sanitized, only when it changed (X6.4.1)
- [ ] X6.4.3 BlockEditor history size - dropped 2026-12-22: once per debounced report of the text (L)
- [ ] X6.4.4 BlockEditor clip (low priority) - dropped 2026-12-22: low priority as the plan says: the copy needs its data synchronously
- [ ] X6.5.1 CodeEditor wrap measure read/write - implemented in the working tree 2026-12-21, awaiting its PR
- [ ] X6.5.2 CodeEditor wrapped windowing (known limit) - a known limit, as the plan says: wrapped lines are measured, not computed
- [ ] X6.5.3 CodeEditor incremental search - dropped 2026-12-22: a search over 1 MB of text takes under 0.9 ms
- [ ] X6.5.4 CodeEditor `lineAt` prefix array - dropped 2026-12-22: 0.22 ms for 100,000 lines, 0.02 ms for 10,000
- [ ] X6.5.5 CodeEditor `markFolds` shift - dropped 2026-12-22: once per edit (L)
- [ ] X6.5.6 CodeEditor batch apply - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] X6.5.7 CodeEditor parameter keys - dropped 2026-12-22: a few short strings per pass (L)
- [ ] X6.6.1 BitDiff shared word budget - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] X6.6.2 BitDiff span lookups - dropped 2026-12-22: a string per token of the changed lines, bounded by the budget of X6.6.1 (L)
- [ ] X6.6.3 BitDiffViewer guidance (when it is built) - guidance for the BitDiffViewer when it is built; nothing to change today
- [ ] X6.7.1 Sortable version bump only on change - dropped 2026-12-22: a list handed the same template again cannot tell whether its items were edited in place; Kanban and TileLayout gate their own cards and tiles instead
- [ ] X6.7.2 Sortable `IsolateItems` guidance/default - the docs of `IsolateItems` say when to turn it on already; nothing to change
- [ ] X7.1 VirtualKeyboard value-mode re-send - implemented in the working tree 2026-12-20, awaiting its PR: 20 keys over a circuit receive 6.7 KB instead of 487 KB
- [ ] X7.2 RichTextEditor selection reports - implemented in the working tree 2026-12-20, awaiting its PR: a caret moving 20 times sends nothing instead of 40 frames; `OnSelectionChange` raised only for a changed snapshot (BreakingChanges.md)
- [ ] X7.3 MarkdownEditor preview gate, deltas or debounce, counts, config - implemented in the working tree 2026-12-21 but for the deltas (dropped, decided 2026-12-22: PLAN.md, question 7), awaiting its PR
- [ ] X7.4 PdfViewer renders, zoom, resize, image cache, visible-page scan - implemented in the working tree 2026-12-22, awaiting its PR for the zoom, the resize, the find box and the rows of pages; no cache of the pictures (memory), and the scan of the pages shown is under 1 ms
- [ ] X7.5 Map clustered markers - implemented in the working tree 2026-12-22, awaiting its PR (one push, one pass over the markers)
- [ ] X7.6 ImageViewer keys and zoom render - implemented in the working tree 2026-12-22, awaiting its PR for the keys; the render of a zoom puts back one the page holds
- [ ] X7.7 ContextMenu keydown - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] X7.8 PhoneInput renders and closed list - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] X7.9 NotificationCenter closed list - the classes joined without LINQ in the working tree 2026-12-22, awaiting its PR; the panel is in the page from its first opening on

### Phase 6 - AI (`06-ai.md`)

- [ ] A1 Freeze finished messages - all four items implemented in the working tree 2026-12-17, awaiting their PR; the messages still render as the session starts and ends a turn (their actions read it)
- [ ] A2 Stable blocks rendered once - implemented in the working tree 2026-12-17, awaiting its PR
- [ ] A3 Renderer boundaries keyed on the context - implemented in the working tree 2026-12-18 (a gate around each boundary rather than a parameter of it), awaiting its PR
- [ ] A4 Parser fast paths for fences and lists; no substring/`StartsWith` per parse - lists and fences implemented in the working tree 2026-12-18, tables and quotes 2026-12-20, awaiting its PR; the `StartsWith` check stays
- [ ] A5 `MessageTemplate` regions gated - implemented in the working tree 2026-12-18, awaiting its PR
- [ ] A6 One subscription per streaming part - implemented in the working tree 2026-12-18, awaiting its PR
- [ ] A7 Scheduler: no exceptions, live interval; then one frame clock - step 1 implemented in the working tree 2026-12-18, the frame clock 2026-12-20, awaiting its PR; the leading edge measured and left out
- [ ] A8 Metadata updates only on change - implemented in the working tree 2026-12-18, awaiting its PR
- [ ] A9 Partial JSON without exceptions - implemented in the working tree 2026-12-18, awaiting its PR
- [ ] A10.1 DataTable cells cache, row cap - implemented in the working tree 2026-12-18 (the cap opt-in, MaxRows), awaiting its PR
- [ ] A10.2 StructuredDataView per-element cache - implemented in the working tree 2026-12-18, awaiting its PR
- [ ] A10.3 Artifact CSV cache - implemented in the working tree 2026-12-19, awaiting its PR
- [ ] A10.4 JsonView `ShouldRender` and caches - implemented in the working tree 2026-12-19, awaiting its PR
- [ ] A11.1 MessageActions text - implemented in the working tree 2026-12-19, awaiting its PR
- [ ] A11.2 Citation weaving single pass - implemented in the working tree 2026-12-19, awaiting its PR
- [ ] A11.3 ScrollStops observer on demand - implemented in the working tree 2026-12-19, awaiting its PR
- [ ] A11.4 Text pacing by elapsed time - implemented in the working tree 2026-12-19, awaiting its PR
- [ ] A11.5 Wire read path from UTF-8 - implemented in the working tree 2026-12-19, awaiting its PR
- [ ] A11.6 SourceList/SourceCard/ChatMessage/PartView/MessageList small caches - implemented in the working tree 2026-12-19, awaiting its PR
- [ ] A11.7 ConversationList grouping cache, virtualization - implemented in the working tree 2026-12-19 (an opt-in PageSize, by the maintainer's choice), awaiting its PR
- [ ] A11.8 PromptInput draft write debounce - implemented in the working tree 2026-12-20, awaiting its PR
- [ ] A11.9 PromptInput auto-resize in JS - implemented in the working tree 2026-12-20, awaiting its PR

### Phase 7 - CSS (`07-css.md`)

- [ ] S1.1 Progress indeterminate → translate with a direction multiplier - implemented in the working tree 2026-12-21 (mirrored keyframes rather than a multiplier), awaiting its PR
- [ ] S1.2 Progress fill → scaleX - not done: the readout rides inside the fill, and the fill's width is its inline style; dropped, decided 2026-12-22: the fill moves as a value lands, not every frame (see the log of 2026-12-21)
- [ ] S1.3 Progress stripes - implemented in the working tree 2026-12-21, awaiting its PR
- [ ] S1.4 BarsLoading → scaleY - implemented in the working tree 2026-12-21, awaiting its PR
- [ ] S1.5 RippleLoading → scale - not done: a scaled ring scales its stroke; dropped, decided 2026-12-22: it would change the look of the loader (see the log of 2026-12-21)
- [ ] S1.6 OtpInput loading - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] S1.7 FileUpload progress - not done: the fill's size is the inline style `Styles.ProgressBar` reaches, S1.2's question; dropped, decided 2026-12-22: it moves only as a chunk lands
- [ ] S1.8 FullCalendar loading bar - implemented in the working tree 2026-12-21, awaiting its PR
- [ ] S1.9 AI box-shadow pulses (A11.10 of 06-ai.md) - implemented in the working tree 2026-12-20, awaiting its PR
- [ ] S1.10 DataGrid skeleton shimmer - implemented in the working tree 2026-12-21, awaiting its PR
- [ ] S1.11 Chart tooltip translate - dropped 2026-12-22: the tooltip is placed in percent of the chart, so that it follows a resize; a translate takes percent of the tooltip
- [ ] S1.12 PullToRefresh indicator - dropped 2026-12-22: the strip growing under the finger moves the content below it, which is the effect; the rest is one small indicator
- [ ] S1.13 Footer permanent `will-change` - removed in the working tree 2026-12-21, awaiting its PR
- [ ] S1.14 FullCalendar `will-change` list - implemented in the working tree 2026-12-22, awaiting its PR
- [ ] ~~S1.15 Panel snap height~~ - inherent to resizing a sheet; only if profiling shows jank
- [ ] S1.16 Card hover shadow (profile first) - dropped 2026-12-22: a short paint of one card under the pointer
- [ ] S1.17 One-shot layout transitions (with other work; FullCalendar event-block hover `line-height` on its own) - dropped 2026-12-22: one-shot, to be fixed along with other work as the plan says; the event block's hover has no `line-height` any more
- [ ] S2.1 NavBar drawer-query matrix - measured, not done: grouping the queries saves 0.9 KB, not 30, without a markup change; dropped, decided 2026-12-22 (see the log of 2026-12-21)
- [ ] S2.2 Card/Grid media blocks - dropped 2026-12-22: measured: merging the blocks saves 0.7 KB of the Card and 0.3 KB of the Grid, and nothing after brotli
- [ ] S2.3 Host-default role classes - dropped 2026-12-22: measured: 14.7 KB raw, 0.4 KB after brotli, for classes `CLAUDE.md` documents for every role
- [ ] S2.4 Server asset trimming default (maintainer decision) - dropped, decided 2026-12-22: stays opt-in, a scan that misses a component breaks its styles in production alone (PLAN.md, question 6)
- [ ] ~~S2.5 Custom-property name length~~ - public contract; brotli removes most of it
- [ ] S3.1 Always-on descendant `*` resets - dropped 2026-12-22: measured: without the rule the styles of 9,880 grid elements (40 grids) are recalculated in 80-82 ms for 86, and of 5,304 calendar elements in 25.9 ms for 26.2; one grid saves 0.1 ms, against the risk of the layout drifting; the RichTextEditor's was not measured
- [ ] S3.2 MarkdownViewer reset selector (profile first) - dropped 2026-12-22: profiled: 38.2 ms for 41.4 over 8,000 elements of 200 viewers, against the isolation from the page's styles the reset is there for
- [ ] S4 `content-visibility` on the AI transcript - dropped 2026-12-22: the layout containment it puts on a message makes the message the containing block of what is fixed in it, so a full-screen artifact would cover its message alone; and the heights it estimates are what the list's script follows the newest message by (9,600 px for 72,462 with 60 messages). It would save the layout of the messages as the list is put in the page (17.8 ms with 60 of them) and nothing per streamed token (0.1 ms)

---

## Log

### 2026-11-28 - Draft written

- Review done read-only on `develop` at `4353ab8ab3`, by component area. No code changed.

### 2026-12-16 - Plan rebuilt from the ground up

- Re-reviewed read-only against `e1d44412a4` (247 commits after the draft), in ten parallel passes: the foundation, R1
  and R5, R2-R4 with the inputs, the other core components, the scripts, the draft's Extras, the new Extras, the
  uncovered Extras, the AI package, the CSS. Every item of the draft was checked against the code; every claim in the
  files carries a file and line at `e1d44412a4`.
- Taken out as landed: see "Landed before this plan".
- Corrected:
  - **Removing a handler.** `: null` leaves it bound, `: default` removes it. Fact A in `02-render-scoping.md`.
  - **Gesture ends.** A conditional pointerup races the render that binds it. Fact C.
  - **Explicit renders.** A `StateHasChanged()` before the first await is free; one after an await is a render of its
    own. Fact B.
  - **Modal, Panel and Callout Escape** each need a different change (R1.5-R1.7).
  - **Carousel's `Task.Delay(50)`** starts the slide transition, so it is not removable (R5.4).
  - **Nav's `RefreshOptions`** reasoning was backwards (R5.3).
  - **The J2 call counts** were overstated; the callout's close path was missing.
  - **F2.1 impact** dropped to L-M: a synchronously completing async method does not allocate.
  - **`IsRtlAsync` caching** is rejected by CLAUDE.md.
  - **The J4 timeout bug** is worse than stated: the call can hang indefinitely.
  - **ColorPicker and Stepper** are not "fine as is".
  - **The CSS bundle figures** came from a stale local build (2026-10-21). The core bundle is 1.55 MB now, not 1.36.
    Color roles are ~16% of it, and the largest piece is NavBar's drawer-query matrix.
  - **Card's lift** is opt-in now, and the proposed pseudo-element is taken.
  - **The draft's registrar counts** are obsolete.
- Added scope:
  - `Bit.BlazorUI.AI` (`06-ai.md`).
  - Extras components added since the draft: Kanban, Dashboard, TileLayout, BlockEditor, CodeEditor and DiffViewer.
  - Extras components the draft never read: VirtualKeyboard, RichTextEditor, MarkdownEditor, PdfViewer, Map,
    ImageViewer, ContextMenu, PhoneInput, NotificationCenter, AppShell, TextRotator and Sortable.
  - New core findings, among them:
    - Dropdown's per-pass cache reset;
    - the 17 `ComponentBase` item classes;
    - `BitIconInfo` per render;
    - the spin buttons' `pointerout`;
    - Panel's snap points;
    - the cascades;
    - the per-instance builder and dictionary cost.
- Item ids were renumbered, and CSS moved from `06-css.md` to `07-css.md`.
- Open questions for the maintainer are at the end of `PLAN.md`.

### 2026-12-16 - Phase 0 baseline taken

- The baseline is in "Phase 0" above, on `e1d44412a4`, with the tests, pages and benchmarks it added. No library code
  changed.
- **bUnit's `RenderCount` counts more than a component's own renders**: one more for every render below it, unless it
  rendered with changes in the same batch. The existing `RenderCount` checks in the suite are exact for leaf components
  only. New render-count tests use `RenderLog`, which counts own renders.
- **Confirmed by the numbers**:
  - BitChart rebuilds its whole scene on every hover: 60 hovers carried 90.6 MB over the circuit (about 1.5 MB a hover)
    and took 295 s on WebAssembly (about 4.9 s a hover). A parent re-render with the same data costs 5.5 MB and 4.8 s
    respectively, and allocates about 93 % of a first render (X2.1, X2.2). Wheel zoom: 1.7 MB and 2.6 s a tick (X2.3).
  - BitVirtualKeyboard in value mode re-sends about 24 KB a key (X7.1).
  - The week view re-renders about 97 KB per slot hovered (X3.1).
  - BitDateRangePicker sends about 6.5 KB per day cell hovered (R1.12).
  - The DataGrid's column-resize drag is a round trip per pointer move: 84.5 frames for 30 moves (X1.3).
  - A closed BitDropdown of 1,000 items costs 24.8 KB and 76 ms (WebAssembly) on a parent re-render that changes
    nothing (R2.1, R3.3).
  - Wheel ticks over unfocused number fields and pointer moves over a carousel are a round trip each (R1.2, R1.1).
  - Finished AI messages re-render during a streamed turn: 5 to 7 times each per turn, whatever the number of deltas
    (A1), so the cost is per turn rather than per token.
- **Where the plan's assumptions need adjusting**:
  - BitChart draws no hit bands past 1,000 indexes (`BitChartRenderer.BuildHitBands`), so on a long series only the
    point markers react to the pointer; the hover cost above is per marker crossed. Added to X2.2 in `05-extras.md`.
  - R4: each input of a form renders twice on one field change, once from `OnValidationStateChanged` (R4.1) and once
    from the page's parameter pass after the bound value changed. R4.1 alone halves the count; the second render needs a
    parameter pass that changes nothing to skip the render (F2.5).
  - C1 Dropdown: a closed dropdown has no search text, so a parent re-render runs no search. What it costs is the
    200 item renders and a `ValueComparer` call per item. The search re-runs only while a search text is set.
  - R3.1: a closed DatePicker keeps the day grid (42) and the month grid (12) in the markup, not the year grid.
  - F4: a cache of compiled getters that return `object` still allocates 24 B per bool read (boxing). Only typed getters
    (`Func<object, bool>`) remove it: 1.2 ns and 0 B against 31 ns and 24 B for `GetValueFromProperty`.
  - X7.2 RichTextEditor did not reproduce: 20 characters typed through Playwright sent 8 frames of about 210 B, not a
    state report per `selectionchange`, although `reportState` has no dedupe in the code. Find out why (Chromium's
    `selectionchange` coalescing while typing, or the editor not being linked yet) before working on the item.
- `BitButton`'s generated parameter pass costs 1.2 µs and 760 B with nothing changing, against 0.6 µs and 0 B for a plain
  `ComponentBase` with the same parameters (F2.1, F2.2, F3.2). With `Class` changing it measured 2.8 µs and 5.2 µs in two
  runs, so use the allocations for that row and re-run alternated before comparing times.
- Not measured yet: the getters under the WebAssembly interpreter, and a Native AOT run.

### 2026-12-17 - F1 implemented (working tree)

- `BitComponentBase` implements `IHandleEvent` explicitly: a copy of `ComponentBase.HandleEventAsync` (a render after the
  handler's synchronous part, even when it failed at once; another once a handler still running completes; none more
  after a cancellation) with two switches. `SkipEventRender()` skips the render of the part of the handler that called
  it; the renders before and after its first await are skipped apart. `RendersAfterEvents => false` turns them off for
  a whole component. Both are `private protected`, so the core, Extras and AI (friend assemblies) can use them and apps
  cannot.
- A skip asked for outside a handler, or left over by an earlier event, is cleared when the next event starts, so it
  can only cost an extra render, never hide one.
- `BitSortable` moved from its own `IHandleEvent` to `RendersAfterEvents => false`. Same behaviour, now covered by a test.
- `BitComponentBaseEventTests` pins `ComponentBase`'s `HandleEventAsync` and `CallStateHasChangedOnAsyncCompletion`
  by IL fingerprint (`60555D4F460773FF` on .NET 10 and 11), as `BitComponentBaseLifecycleTests` does the lifecycle.
- Correction to the plan: `BitMenuButton` and `BitMarkdownEditor` do not implement `IHandleEvent`.
- Next: the phase 2 rows marked F1, and priority 3 (R1.1, R1.2, J1.1-J1.3).

### 2026-12-17 - R1.2 implemented (working tree)

- `BitNumberField` binds `@onwheel` only while the field has the focus and is neither disabled, read-only nor
  `NoMouseWheel`. It uses a cached `EventCallback`, and leaves the attribute out (`default`) otherwise, as fact A says.
  The focus handlers that flip `_hasFocus` already render, which binds and unbinds it. The JS side already blocked
  Shift+wheel scrolling under the same conditions (`registerPreventShiftWheel`).
- No visible behaviour changes: the handler ignored those wheels already. In bUnit, a wheel on an unfocused, disabled,
  read-only or `NoMouseWheel` field now finds no handler; the 5 tests that checked "ignored" now check "not listened to".
- After: 20 wheel ticks over a form of unfocused fields went from 20 renders and 34.5 frames (7.1 KB) on Server to none.
  New browser test `BitNumberField_ShiftWheelSpinsTheFocusedField` (both modes): Shift+wheel still spins a focused field
  once its focus render has arrived.

### 2026-12-17 - R1.1 implemented (working tree)

- `BitCarousel` listens only where a handler can act:
  - the wheel only with `Wheel` on and not `Disabled`;
  - mouseenter and mouseleave only with `AutoPlay && PauseOnHover`, and a hover that cannot be heard leaving is forgotten
    when the listening stops;
  - pointermove only while the slides are pressed.
  All of them use cached `EventCallback`s and leave the attribute out otherwise. pointerup and pointerleave stay bound
  (fact C), and pointercancel moved to a handler of its own.
- With F1 (`SkipEventRender`), these change nothing on screen and so no longer render: focusin and focusout, hover,
  wheels that move nothing, moves short of the threshold, and a release with no press. The playback state those can
  change is rendered by `UpdateAutoPlayTimer` itself, as before.
- Two behaviour points, each covered by a test:
  - A move with no button held (`Buttons == 0`) ends the drag. That is a release the carousel never heard. The drag
    tests now send `Buttons = 1`, as a browser does while pressed.
  - Since the moves of a press are bound a round trip after it on Server, a flick quicker than that brings no move. So
    the release (pointerup or pointerleave) decides a press that no move decided, with the same threshold and axis rules.
    Added `BitCarouselShouldDecideAFlickWithNoMoveFromItsRelease` and the browser test `BitCarousel_DragAndFlickFlipASlide`
    (both modes).
- After: a 40-move pointer sweep without a press went from 84 frames sent and 52 received (42 KB) to 3 and 3 (1.4 KB)
  on Server; the bUnit hover scenario went from 23 carousel and 69 slide renders to none.

### 2026-12-17 - J1.1, J1.2, J1.3 implemented (working tree)

- **J1.1 Swipes.** `Swipes.setup` takes a last `reports` argument: the `BitSwipeReports` flags, as a number for Native
  AOT. `OnStart`, `OnMove` and `OnEnd` are called only for the flags set. `OnClose` and `OnSnap`, which act, are
  always called.
  - The swipe-to-dismiss of DatePicker, DateRangePicker, TimePicker, CircularTimePicker, Dropdown, DropMenu and Callout
    passes none, since their receivers are empty, so a swipe there makes no call per move.
  - `BitPanel` passes the steps its consumer binds (`OnSwipeStart`/`Move`/`End`). The flags are part of its
    re-registration key, so a handler bound later re-registers the swipe.
  - A reported move goes once a frame at most, with the last offsets, through `Utils.notifyDotNet`, and is not awaited.
    A move still waiting when the gesture ends or is disposed is dropped, since `OnEnd` carries the final offsets.
  - Test: `BitPanelShouldHaveTheSwipeReportOnlyTheStepsAConsumerListensTo`.
- **J1.2 Draggables.** A drag of a `Draggable` floating `BitButton` makes no call into .NET; before, it made one at the
  start, one per move and one at the end.
  - The script swallows the click the release of a real drag makes: a capture listener on the button stops it before
    Blazor's delegated handlers, and also keeps a link button from navigating.
  - The element's box is measured once, when the drag crosses its threshold. Each move then only writes, where before
    it read `offsetLeft` and the computed transform right after the previous write: two layouts per move.
  - A pointer dragged past an edge and back now keeps its offset to the button rather than dragging it from the edge.
  - `BitButton._OnDragStart`/`_OnDragging`/`_OnDragEnd` stay, as public members, and still work if called.
  - E2E: `Draggable_PointerCancelledMidDrag_EndsTheDrag` now checks that no `OnDrag*` call is made, where it used to
    wait for the `OnDragEnd` one. The rest of it, and the drag/click tests around it, are unchanged and pass.
- **J1.3 SwipeTrap.** `SwipeTrap.setup` takes the same flags, from the trap's `OnStart`/`OnMove`/`OnEnd`, as part of its
  setup key.
  - With `Throttle` 0, the default, the moves are coalesced to one call a frame with one in flight, the
    `BitPullToRefresh` pattern, instead of a call per move. A positive throttle keeps `Utils.throttle`.
  - `OnTrigger` and `OnKeyTrigger` are always called. NavPanel binds all three steps, so its drawer now hears at most a
    move a frame.
  - Test: `BitSwipeTrapShouldReportOnlyTheStepsAConsumerListensTo`. `BitSwipeTrapShouldPassDotNetObjectReferenceToJsSetup`
    now counts 12 arguments.

### 2026-12-17 - Dropdown: C1 item 1 and the R2.1 gate implemented (working tree); R3.3 deferred

- **Maintainer decision (open question 3, for BitDropdown):** gate on reference plus count. An item or a value edited
  in place in a collection that keeps its count is re-read by `RefreshItemsAsync()`, which now covers the `Items` API
  as well as the `ItemsProvider` one. `BreakingChanges.md` 12.0.0 has the entry; the demo's member table is updated.
- **C1 item 1:** `OnParametersSet` resets the item caches only when `ItemsInputs` changes:
  - the `Items` reference or count, and `ItemsProvider`;
  - `SearchFunction`, `NameSelectors`, `HideSelectedItems`, `ValueComparer`;
  - `SearchIgnoreDiacritics`, `SearchMode`, `MinSearchLength`, `Combo`, `Dynamic`.

  The values lookup follows `Values` by reference and count; a `Values` that isn't a collection is still re-read on
  every pass.
- **R2.1:** `_BitDropdownItem` renders only when `BitDropdown.ItemsRenderVersion` moved, or it got another item or
  check icon. The version moves when `ItemsRenderInputs` changes: the cache inputs, the options and selection versions,
  the search text, the commit target, the value, `Values`, `MultiSelect`, `HighlightSearch`, `MaxSelectedItems`,
  `Disabled`, `ReadOnly`, and the item parts of `Classes`/`Styles` by value.
  - It also moves on every parameter pass while an `ItemTemplate`/`HeaderTemplate` is set. A template written on a page
    is a delegate equal to the last one whatever it reads.
  - Options-API items render as before.
  - No `@key`: Blazor throws on duplicate keys, which an app's items can have.
- **R3.3 is deferred.** Opening calls `Callouts.toggle` before the render that would add the items, so the script
  would measure an empty callout. The toggle has to move after that render first (noted on the R3.3 row of
  `02-render-scoping.md`).
- **After:** a no-op parent render of a closed dropdown of 200 items renders no item and makes no comparer call (200 and
  200 before). For 1,000 items:
  - closed, parent render: 0.75 KB on Server (24.8 KB before), 26 ms on WebAssembly (76 ms before);
  - opening: 1.6 KB on Server (49.6 KB before), 158 ms on WebAssembly (318 ms before).

  The re-render tests of 500 dropdowns toggle `Disabled`, which the items draw, so they render as before.
- **Tests:** `BitDropdownItemGateTests` (8: new and longer collections, selection, in-place `Classes`, a template
  reading the page, in-place edits picked up by `RefreshItemsAsync`, a no-op pass renders no item). The Dropdown E2E
  suite passes in both modes (239 tests), and so do the Dropdown performance tests.

### 2026-12-17 - R4.1, R4.2 implemented (working tree)

- **R4.1:** `BitInputBase.OnValidateStateChanged` renders the input only when something it draws from the validation
  state moved for its own field: whether it is invalid, its message, its field classes, or the `aria-invalid` it adds.
  These are the four places that already returned early on no change; each now sets `_validationStateMoved`. No derived
  input reads the validation state any other way (`BitRichTextEditor` has its own handling, untouched).
- **R4.2:** the messages of the field are read in one pass, where before there was an `Any()`, then a `string.Join`
  over a `Where`. The text is the same.
- **After:** with `DataAnnotationsValidator`, one field changed in a form of 20 inputs renders 21 inputs (40 before):
  the changed field once for its validation state, and all 20 for the page's re-render. Each input gets a new
  `ValueExpression` from `@bind-Value` on every page render, so Blazor counts it as changed. That remainder is F2.5's
  (change-gated rendering), which waits on open question 4.
- R4.3 (skipping the per-render field class read) and R4.4 (the splatted-attribute lookup cache) are still open.

### 2026-12-17 - A1 items 1 and 3 implemented (working tree)

- **`BitAiMarkdownView.ShouldRender`:** draws again only when what it draws from changed:
  - the document, the caret, the citations (another list or count);
  - the options (a record, compared by value), the renderer registry, the direction;
  - the class and style parts, a params cascade, the base parameters;
  - the images the user loaded (`_stateVersion`).

  The inputs are noted as each render starts. A finished message keeps its document, since `BitAiStreamingMarkdown`
  parses again only when the text changes.
- **`BitAiChatMessage.ShouldRender`:** a render that follows a parameter pass happens only when something the message
  draws changed:
  - the message and its `Version`, `Latest`, `Animate`;
  - the session and whether it is generating, the conversation, which callbacks are bound;
  - the options, the cascaded services, the class and style parts, a params cascade, the base parameters.

  A pass while `ChildContent` or `MessageActionsTemplate` is set always renders: a template written on a page is a
  delegate equal to the last one whatever it reads. Renders the message asks for itself, from its subscriptions or its
  controls' events, go ahead as before. The pass flag is cleared when `ShouldRender` answers, because Blazor asks it when
  the render is requested, and also at the start of every render, the first included. A first version that missed the
  first render blocked the edit button's click, and the message tests caught it.
- **After:**
  - In the bUnit scenario, 20 finished messages over a streamed turn: their Markdown views render 0 times (51 before),
    the messages 46 to 52 times (121 before). The variation comes from `RequestRender`'s timer. Every message draws its
    actions from whether the session is generating, which flips twice a turn, so 0 needs the actions to hear the session
    themselves. The guard is a ceiling of 60 for the messages and an exact 0 for the views.
  - Browser, one run each: time to the first token 98 ms on Server (166 before) and 295 ms on WebAssembly (464 before);
    long tasks while streaming 69 ms per second on WebAssembly (90 before). The 1.29 MB a 20 KB answer still costs on
    Server is the streaming answer drawn whole on every frame, which is A2's subject.
  - The AI E2E suite passes in both modes (616 tests).
- **Open:** A1 item 2 (the code block view), A1 item 4 (the chat rendering for pin changes), A2 (block components), and
  A3, which needs a new parameter on `BitAiRendererBoundary` and changes its documented "every render retries the
  content".
- **Found while verifying R4 (not caused by these changes):** 11 `BitColorPickerE2ETests` fail because their `FieldAsync`
  helper reads the picker root's `id`. Since `fb63cfcffe` (before the baseline), the root renders no id unless something
  needs one, while the fields still use the internal `_Id`. They fail the same way on both sides of R4.1. Fixing the
  helper is outside this plan.

### 2026-12-17 - A1 items 2 and 4 implemented (working tree)

- **One check of the base for every gated AI view.** `BitAiComponentBase` gets `NoteDrawnBase()` and
  `DrawnBaseChanged()`. They compare:
  - the root's classes and styles as built, which cover `Class`, `Style`, `Visibility`, `Dir`, `Disabled`,
    `ForceAnimation` and the view's root parts;
  - the root id, `AriaLabel` and `TabIndex`;
  - the options and the renderer registry in force;
  - the attributes splatted on the view, compared entry by entry.

  The Markdown view and the message from the earlier entry now use it. Their own comparisons had two gaps that the new
  tests pin. First, the base copies the attributes into one dictionary on every pass, so comparing that dictionary by
  reference never saw a change. Second, `Visibility`, `AriaLabel` and `TabIndex` were missing. The Markdown view also
  compares the `OnCitationClick` it hands its citation markers.
- **`BitAiCodeBlockView.ShouldRender` (item 2):** draws again only when one of these changed:
  - the code, the file name, the language, the header, or whether it streams;
  - the class and style parts, or a params cascade;
  - the base, as above.

  Its parameters are strings and flags, which Blazor hands on only when they change. The chat's cascades
  (`IsFixed="false"`) still give every code block in the transcript a pass on every chat render.
- **The chat no longer renders for pin changes (item 4).** `HandleOnPinnedChange` calls `SkipEventRender()` and
  shows or hides the scroll-to-latest button through the new internal `BitAiScrollToLatest.SetVisible`. The chat's
  next render hands the button the same value. The plan's other half, a session subscription of `BitAiPromptInput`'s
  own, is not needed for this, because the chat still renders when a turn starts and ends.
- **After (bUnit; the "before" figures were measured against `e1d44412a4`'s AI sources):**
  - Scroll away from the newest message and back over 20 finished messages: 1,022 renders under the chat → 2 (the
    button as it shows and as it goes).
  - A host render of a chat over 10 finished code blocks: 10 code block renders → 0.
  - The streamed-turn scenario is unchanged (it has no code blocks and no scroll).
  - Browser, two runs each: 96-113 ms to the first token on Server (98 in the earlier entry's one run), 1.27-1.31 MB;
    261-263 ms on WebAssembly (295), 61 ms of long tasks per streamed second (69). This scenario does not scroll and
    has no code blocks, so these items were not expected to move it much.
- **Verified:** the unit suite (32,973) and the AI E2E suite in both modes (616 each) pass. New tests are in
  `Components/AI/BitAiRenderGateTests.cs` (9) and two new scenarios are in `Performance/AiRenderCountBaselineTests.cs`.
- **Open:** the finished messages still render twice a turn, when the session starts and ends generating, because their
  actions read it. A2 and A3 are next in the AI phase.

### 2026-12-17 - A2 implemented (working tree)

- **Each top-level block renders through a host of its own.** The new internal `BitAiMarkdownBlockHost` (no element of
  its own) draws the view's fragment for one block. It draws again only when one of these changed:
  - the block (compared as a reference: the parser keeps the blocks before the tail as the same instances);
  - the node of the block the caret follows (only the last block gets one);
  - the number of task-list items before the block, which numbers its checkbox ids;
  - a version the view moves when anything else every block reads changed: the citations and their callback, the
    class and style parts, a params cascade, the options, the renderer registry, the base's parameters and attributes,
    or the images the user loaded.
- **What the view keeps:** the task items before each block are counted again only from the first block that is not
  the one counted last time. The caret after the blocks and the footnotes are still drawn by the view.
- **After (bUnit; "before" is this working tree without A2):** 10 deltas after 20 finished paragraphs with two
  citations and a formula each: citation chip renders 400 → 0, formulas drawn by a registered math renderer 200 → 0,
  renders under the view 820 → 30.
- **Browser, two runs each: no change beyond the spread.** Server 213-214 frames, 1.28-1.36 MB, 119-139 ms to the first
  token; WebAssembly 267-280 ms to the first token, 65-69 ms of long tasks per streamed second. The scenario's answer is
  two blocks, a 150-item list and a 300-line code block, and the parser re-parses both whole on every frame, so every
  frame still draws the whole answer. That is A4's subject. A scenario of many paragraphs would show A2 in the browser;
  none exists yet.
- **A3 mostly falls out of it:** a registered math, code or citation renderer in a finished block no longer runs per
  frame. It still runs for every renderer in the block being written, and for every block when the view-wide version
  moves.
- **Verified:** the unit suite (32,978) and the AI E2E suite in both modes (616 each) pass. New tests:
  - `BitAiRenderGateTests`: the caret leaves a block for the next and goes when the text is done; task ids continue
    from the blocks before; a kept block draws a change of the parts' classes, the citations and the options. The
    two kept-block tests fail with the version bump taken out.
  - `AiRenderCountBaselineTests.Ai_StreamedTailAfterTwentyFinishedParagraphs`.
- **Open:** A3 for the block being written, and A4, which is what the 20 KB browser scenario needs.

### 2026-12-18 - A3 implemented (working tree)

- **Each registered renderer the Markdown view calls sits behind a gate.** The new internal `BitAiRendererGate` (no
  element of its own) draws the view's fragment for one formula, code block or citation chip of the app's own, with
  its `BitAiRendererBoundary`. It draws again only when one of these changed:
  - the renderer (compared as a reference, so a registry changed in place reaches the block being written);
  - what the renderer is handed: the `BitAiMathContext`, `BitAiCodeBlockContext` or `BitAiCitationContext`, records
    compared by value;
  - the version A2's block hosts are handed, which the view moves when its options and strings, the registry in
    force, its parts, citations or base parameters change.
- **`BitAiRendererBoundary` is unchanged, and so is its contract.** Every render of the boundary by its parent still
  tries content that failed again. The view now renders it only when what its renderer is handed changes, which is
  also what a renderer that failed on a partial value needs to recover (an open fence that closes). No public API
  changed, so nothing goes into the suppressions or the breaking changes.
- **After (bUnit; "before" is this working tree with the gate's `ShouldRender` forced to true):** 10 deltas of one
  paragraph holding 5 formulas and 5 citation chips of registered renderers: renderers asked to draw 100 → 0.
- **No browser run.** Neither the performance host nor the E2E host registers a math, code or citation renderer, so
  nothing in the browser scenarios goes through the gate.
- **Verified:** the unit suite passes (32,982). The AI E2E suites were not run again: no E2E page registers a renderer, so
  none of them reaches the gate. New tests:
  - `BitAiRenderGateTests`: the renderers of the block being written draw what they are handed once (and draw a new
    formula when it arrives); a renderer that replaced the one before reaches the block being written on its next
    frame; a renderer that failed on an open fence draws once the fence closes. The first fails with the gate forced
    open, the second with the renderer left out of what the gate compares.
  - `AiRenderCountBaselineTests.Ai_StreamedParagraphWithFiveFormulasAndFiveChips`.
- **Not covered by A3:** an open fence of a registered code language is still handed a new context on every frame,
  since its code grows; and the built-in citation chip (`BitAiCitationMarker`) of the block being written still renders
  per frame, which is cheap. A part renderer of the app's own (`BitAiMessagePartView`) is outside the Markdown view
  and still runs on every parameter pass of its part view - in a finished message only on the 2-3 renders a turn A1
  leaves it.
- **Open:** A4, which is what the 20 KB browser scenario needs.

### 2026-12-18 - A4 implemented for lists and fences (working tree)

- **The items of a list still being written are kept.** A list is one block, so while it is the last one it is parsed
  again on every frame. The parser now hands each parse the items the previous one built for its top-level lists (the
  new internal `BitAiListItemReuse`), keyed on where the item's lines start and end in the text. The text only grows,
  and an item is built from its own lines alone, so an item the text has moved past is taken again as the same
  instance; only the item being written is built again.
  - An item holding a heading is never kept: headings claim their ids in document order, so it is built again and
    claims its id as a one-shot parse would. A text with a definition is still parsed whole, without this.
  - The list itself is still walked line by line per parse, so its looseness and its end are decided as before.
- **The view draws each list item through a host of its own** (A2's `BitAiMarkdownBlockHost`), handed the item, the
  caret (the last item of an open list only), the task items before it and the view-wide version. The task items
  after the list are numbered on from a running count.
- **An open fence reads only what arrived.** Once the tail ends inside a fenced code block whose opening line is whole,
  the parser remembers the blocks before it, the fence and the code of its whole lines (`ContinueFence`). Each parse
  then appends the new whole lines and adds the line being written, held back while it may become the closing fence,
  exactly as the block parser reads a fence. A closing fence ends it, and the tail is parsed as before.
- **Smaller parser changes:** the tail is parsed from an offset rather than a copy of it; `SplitLines` finds line
  endings with `IndexOf` and returns where each line starts; the closing-fence check reads spans instead of trimming
  every line and running LINQ over it. The `StartsWith` check of the text before stays: it is one vectorized compare,
  and trusting a version instead would need a new parameter of `BitAiStreamingMarkdown`.
- **Streamed code is drawn a line at a time** (`BitAiCodeBlockView`, line numbers off - with them on, every line was
  already a span). One text node of the whole code was sent whole on every frame under Server. The view keeps the lines
  it has split and splits only what arrived. Code with "\n" line endings alone is no longer copied by
  `ReplaceLineEndings` on every frame.
- **After (bUnit; "before" is this working tree before A4):** 10 deltas in the last item of a 100-item list: chip
  renders 990 → 0, renders under the view 1,030 → 50.
- **Browser, two runs each.** Server: 207-214 frames, 0.71 MB (1.28-1.36 MB with A2), 96-97 ms to the first token
  (119-139). WebAssembly: 263 ms to the first token, 0.67-0.70 s of long tasks (66-68 ms per streamed second) - no change
  beyond the spread. Those are 4 or 5 long tasks in all, so what is left there is not per-frame work.
- **Verified:** the unit suite (32,993) and the AI E2E suite in both modes (616 each) pass. New tests:
  - `BitAiIncrementalRegressionTests`: a long list (items holding a heading, a nested task list, a fence, a lazy line,
    a blank line) and a long fence (lines that look like fences, other fence characters, a closing fence with
    trailing spaces) match a one-shot parse at every prefix, each with "\n" and "\r\n"; the items the text has moved
    past are the same instances; an item holding a heading is built again; a text that is not the one before grown
    longer is parsed afresh. The every-prefix tests fail with the fence's held-back line taken out.
  - `BitAiRenderGateTests`: the caret and the task ids follow the items of a streamed list (fails without the running
    count); a kept item draws a change of its part's classes; a streamed code block shows its code as it grows.
  - `AiRenderCountBaselineTests.Ai_StreamedLastItemOfAHundredItemList`.
- **Open:** tables and quotes are still parsed whole while they are the last block; the WebAssembly long tasks.

### 2026-12-18 - A5 implemented (working tree)

- **A template is drawn again only when what it is drawn from changed.** `BitAiKeyedRegion`, which carries the key of
  each message drawn through a `MessageTemplate`, is handed the message, its `Version`, whether it is the newest and the
  list's epoch, and has a `ShouldRender` over the four. The fragment itself is a new delegate on every render of the
  list, so it is never compared.
- **The epoch stands for every other cause.** The list moves it on every render it makes for anything but a token: a
  parameter pass (the component around it rendering, which is how a template reading state of the page is drawn
  again), a message added or removed, a page of older messages drawn or let go of. A token's render leaves it as it
  is, so only the template of the message the token changed draws. The token handler still runs off the dispatcher and
  touches nothing but `RequestRender`; the epoch is read and written on the dispatcher only.
- **An older message that changed is drawn with the next render the list makes**, whatever asked for it, since its
  version moved. Before, it was drawn again only because every template was.
- `BitAiKeyedRegion` is internal; the `MessageTemplate` doc comment of `BitAiMessageList` and its row on the demo page say
  what a token draws and what draws every template. No public API changed.
- **After (bUnit; "before" is this working tree with the region's `ShouldRender` forced to true):** 10 deltas appended
  to the reply under a `MessageTemplate` over 20 finished messages: finished templates drawn 200 → 0.
- **No browser run.** The performance and E2E chat scenarios draw messages without a template, so nothing in them goes
  through the region.
- **Verified:** the unit suite (32,997) and the AI E2E suite in both modes (616 each) pass. New tests:
  - `BitAiMessageListTests`: a token draws the template of the message it changed alone (fails with the gate forced
    open); a render of the component around the list draws every template again (fails without the epoch moved on a
    parameter pass); an older message that changed is drawn again with the next render (fails with the version left
    out of what the region compares, as does the existing streaming-template test).
  - `AiRenderCountBaselineTests.Ai_TokensUnderAMessageTemplateOverTwentyFinishedMessages`.
- **Open:** a chat whose `MessageTemplate` is set still draws every template on the two renders a turn the chat makes as
  its generating state flips (a parameter pass of the list); that is the plan's "renders from any other cause".

### 2026-12-18 - A6 implemented (working tree)

- **A change of a reasoning part or a tool call is drawn once.** `BitAiMessagePartView` listened to its part, and so do
  the built-in views it hosts for these two kinds (`BitAiReasoningPartView`, `BitAiToolCallView`), each on a timer of its
  own: a change drew the hosted view once through the part view's render, which hands it the part again, and once
  through its own.
- **A reasoning part drawn by its built-in view is no longer listened to by the part view**, which draws nothing of it
  beyond hosting it.
- **A tool call still is**, because the options may hide it (`BitAiUiOptions.ToolCallDisplay`), and whether they do
  moves with its status and its decision: a failed call or one waiting for a decision is always shown. A render the
  call asks for now goes ahead only when that answer changed since the last render (`ShouldRender`); its parameter
  passes, and every other render, go ahead as before.
- **A renderer of the app's** registered for the kind is drawn by the part view, which listens to the part as before.
- No public API changed; the remarks of `BitAiMessagePartView` say how each kind is followed.
- **After (bUnit; "before" is this working tree with the subscription and `ShouldRender` as they were):** a
  `BitAiChatMessage` holding a reasoning part and a tool call, 10 deltas appended to the reasoning and 10 to the call's
  arguments: part view renders 20 → 0, reasoning and tool call view renders 40 → 20 (one per delta).
- **No browser run.** The browser scenario streams text alone, whose part view and Markdown view are unchanged.
- **Verified:** the unit suite (33,001) and the AI E2E suite in both modes (616 each) pass. New tests:
  - `BitAiMessagePartViewTests`: a reasoning part is followed by its own view alone, and its change is drawn (fails with
    the part view listening again); a reasoning part drawn by a renderer of the app's is followed by the part view; a
    tool call the options hide is shown once it fails (fails without the hidden check in `ShouldRender`).
  - `AiRenderCountBaselineTests.Ai_StreamedReasoningAndToolArguments`.

### 2026-12-18 - A7 step 1 implemented, the leading edge measured and left out (working tree)

- **A cancelled timer throws nothing.** `BitAiRenderScheduler` waited out its interval in a `Task.Delay` that a flush or
  a dispose cancelled, which threw an `OperationCanceledException`, caught at once - once per stream end per streaming
  component. The delay is awaited with `ConfigureAwaitOptions.SuppressThrowing` and the cancellation read off the token.
- **The interval is read for every render it spaces.** A component's scheduler was built with the
  `BitAiUiOptions.RenderInterval` in force at its first `RequestRender()` and kept it. It now reads the options again
  each time it starts a timer (through a new internal constructor taking the interval as a function; the public ones
  are unchanged). No public API changed.
- **Browser, two runs each (unchanged, as expected of these two):** Server 205-211 frames, 0.71 MB, 100 and 163 ms to the
  first token; WebAssembly 262-264 ms to the first token, 0.67-0.69 s of long tasks (66-67 ms per streamed second).
- **The leading edge of the plan's step 2 was measured and left out.** Three variants, two runs each per mode, against
  the trailing timer (step 1, above):

  | Variant | Server frames / MB | Server first token (ms) | WebAssembly first token (ms) | WebAssembly long tasks (s) |
  |---|---|---|---|---|
  | Trailing timer (before A7, and step 1) | 205-214 / 0.71 | 96-100, 163 | 262-264 | 0.67-0.70 |
  | At once after a quiet interval, then the interval less the time since the last render began | 258-261 / 0.73 | 98, 148 | 279, 304 | 0.68-0.69 |
  | The same, timed from the last render's end | 250-257 / 0.73 | 96, 100 | 279, 279 | 0.69-0.70 |
  | At once after a quiet interval, then a whole interval from the request | 207-211 / 0.71 | 163, 164 | 246, 313 | 0.68-0.74 |

  - **The time to the first token did not move.** It is 96-100 or 147-164 ms on Server from run to run, the trailing
    timer included, so two runs cannot tell the variants apart on it, and none of them came out ahead.
  - **Shortening the wait raised the frame rate.** While a stream runs, a request comes about 16 ms after each render
    (the pacing tick of smooth streaming). The trailing timer then waits a whole interval, about 72 ms a frame in all
    (13.8 frames/s); waiting "the interval less what has passed" brings it to the 50 ms the option names, a fifth more
    frames for the same bytes.
  - The last variant keeps the frame rate, but starts a turn worse in principle: the first of two requests close together
    (the user's message added, then the reply) renders at once, and the second waits a whole interval behind it,
    where the trailing timer drew both together. An isolated change (a tool status, an approval) would show up to 50 ms
    sooner, which the browser scenario does not measure; without a scenario that does, it stays out.
- **The frame clock (one timer per dispatcher, the dirty components flushed in one `InvokeAsync`) is still open.** In
  the browser scenario only one component asks for renders while text streams - the part view of the text part
  (`BitAiChatMessage` hears part changes but draws only for a tool call's status) - so there is nothing there to batch.
  It would pay where several parts stream at once (reasoning with text, an agent run with its steps).
- **Verified:** the unit suite (33,003) and the AI E2E suite in both modes (616 each) pass. New tests in
  `BitAiRenderSchedulerTests`: a flush that overtakes a pending timer throws nothing (fails with the old catch of the
  cancelled delay); the interval is read for every render (fails with the interval read once).

### 2026-12-18 - A8 implemented (working tree)

- **A merge that changes nothing raises nothing.** `BitAiMessage.MergeMetadata` built a new record and raised `Changed`
  on every call - a provider reporting the same usage again with the next chunk included. It now compares the merged
  record with the one it holds (records compare by value; an `Extra` map the incoming record leaves alone is the same
  map) and returns when they are equal, without moving `Version`. Its remarks say so.
- **A busy message renders nothing for its metadata.** The usage and the model name are drawn by the message's actions,
  which a message has only once it is done, so a merge while it streams changes nothing it draws - yet each one
  re-rendered `BitAiChatMessage` and handed every part view its part again. The message now counts its changes apart
  from the metadata merges (an internal `StructureVersion`, which the UI package reads), and the chat message's
  `Changed` handler skips a change that moved only the metadata while the message is busy. The change that ends the
  message renders it, with the metadata merged until then.
- Everything else that listens is unchanged: a merge that changes the metadata still raises `Changed`, and with it the
  conversation's `MessageUpdated` (what a `MessageTemplate` and the context meter follow). No public API changed.
- **After (bUnit; "before" is this working tree with the handler rendering on every change):** a streaming message
  holding a reasoning part, a Markdown answer and a tool call, 10 usage reports: renders under the message 110 → 0.
- **No browser run.** The browser scenario's transport reports no usage.
- **Verified:** the unit suite (33,006) and the AI E2E suite in both modes (616 each) pass. New tests:
  - `BitAiModelTests.AMetadataMergeThatChangesNothingRaisesNothing` (fails without the comparison).
  - `BitAiChatMessageTests.UsageReportedWhileTheReplyStreamsIsDrawnOnceItEnds`: nothing renders for the reports while
    the reply streams, and its end draws the last of them (fails with the handler rendering on every change).
  - `AiRenderCountBaselineTests.Ai_UsageReportedWithEveryChunkOfAStreamingReply`.

### 2026-12-18 - A9 implemented (working tree)

- **One scan, one parse, no exception.** `BitAiPartialJson.TryParse` handed the text to `JsonDocument.Parse` as it was
  first - which, for a payload still streaming in, fails on nearly every read (three first-chance `JsonException`s each,
  the parser's own included) - then built the repair as a new string and parsed that. The repair's scan now runs first
  and says whether the text is whole (nothing open, nothing but white space after its last complete value): a whole
  text is parsed as it is, any other as its repair, which is never written out as a string but transcoded into a pooled
  UTF-8 buffer (`Utf8.FromUtf16`, which reports half a surrogate pair rather than throwing on it) with its closers after
  it. `Repair` and `TryParseComplete` go through the same scan and parse, and say what they said.
- **What the scan cannot read is still parsed.** The parser skips comments and the scan does not, so a bracket in a
  comment leaves a frame open and a repair that does not parse; the text is then parsed as it is, as it was first
  before. That is the one path with an exception left, and only for text the scan misread.
- **After (a scratch harness on CoreCLR, Release, deleted after):** an object of a title and N rows of four fields,
  parsed after every 8 characters as the parts' `Value` / `DisplayArguments` are read once per render; the old parser
  (HEAD) and the new one in the same process, which gave the same element for every prefix:

  | Payload | Reads | Old: time / allocated / `JsonException`s | New: time / allocated / `JsonException`s |
  |---:|---:|---|---|
  | 842 chars (10 rows) | 106 | 2.8 ms / 0.50 MB / 315 | 1.0 ms / 0.14 MB / 0 |
  | 4,122 chars (50 rows) | 516 | 37-50 ms / 7.65 MB / 1,545 | 19-22 ms / 2.68 MB / 0 |
  | 16,755 chars (200 rows) | 2,095 | 118-120 ms / 111.4 MB / 6,282 | 58-59 ms / 41.7 MB / 0 |

  What is left is the parse and the `Clone` of what has arrived, once per read: O(n) per read, O(n²) over the payload.
  An incremental parse would be the next step, and is not planned.
- **No browser run.** The browser scenario streams Markdown, with no tool call or structured output; the gain is
  largest on WebAssembly, where an exception costs the most, and is not measured there.
- **Verified:** the unit suite (33,010) and the AI E2E suite in both modes (616 each) pass. New tests in
  `BitAiPartialJsonTests`:
  - `AStreamingPayloadIsParsedWithoutAnException` (every prefix of a payload with escapes, a `\u` escape, an emoji,
    nesting and every kind of value; fails with the text parsed as it is first).
  - `EveryPrefixParsesAsItsRepair`: the repair closed in the buffer parses as the text `Repair` writes (10 tests fail
    without the closing quote in the buffer).
  - `WholeJsonWithTrailingWhiteSpaceParsesAsItIs`, and `ValidJsonTheScanMisreadsStillParses` (fails without the parse
    of the text as it is after a repair that does not parse).

### 2026-12-18 - A10.1 implemented (working tree)

- **Cells and headers once.** `BitAiDataTable` was built once per element, but its markup read every cell again on every
  render (`TryGetProperty`, `GetString`, `GetRawText`) and wrote every header through `Humanize`. The headers are now made
  once per set of columns and the cells once per row, when the row is first drawn after its columns were set.
- **A streaming frame draws the rows it changed.** While a table streams in, each frame hands it a new element holding
  everything so far. A row whose JSON is byte for byte what the row at its place was built from (`JsonMarshal.GetRawUtf8Value`
  against a copy kept from then, which outlives a disposed document) is kept, cells and all, and drawn in a region of its
  own - `BitAiKeyedRegion`, whose `Message` parameter is now `Item`, keyed on any item - that draws it again only for
  another row or a new epoch. The epoch moves when the columns change (a later row brings a key, and every row has one
  more cell) or the classes and styles of the rows and cells do.
- **The cap is opt-in**, as the maintainer decided: `MaxRows` (`int?`, null by default, also on `BitAiDataTableParams`)
  draws the first rows and a "Show all N rows" button under them (`BitAiStrings.ShowAllRows(int)`), which shows the rest
  and then reads "Show fewer rows" (`ShowFewerRows`); it stays where it is, so the focus does too, with `aria-expanded`
  and `aria-controls` on the body. While a cut table streams in, the rows past the cut are counted on the button, not
  drawn. The button is the `ExpandButton` part (`BitButtonClassStyles`), sticks to the start of the box when a wide
  table is scrolled sideways, and the table draws the rule above it (`bit-aidtb-cut`). Not virtualized. Additive API
  only; the demo page has a "Long tables" section (example5, the three after it renumbered), the parameter and part
  rows, and the OptionsProvider page's strings table the two strings.
- **After (bUnit):** a table of 100 rows, 10 deltas in the last row: rows drawn 1,000 → 10.
- **After (a temporary timing test, deleted after; Release, CoreCLR):** a 200-row table of 6 fields, its last 400
  characters arriving 8 at a time, each prefix parsed beforehand; and the parent rendering again with the same rows. The
  old table was measured from `HEAD`'s sources in the same harness. Through the framework's `HtmlRenderer`, which diffs
  and writes no markup until asked:

  | Per render | Before | After |
  |---|---|---|
  | Streaming frame | 0.56-0.71 ms, 91 KB | 0.14-0.16 ms, 13.7 KB |
  | The same rows again (a parent render) | 0.51-0.65 ms, 51 KB | 0.09-0.10 ms, 13.1 KB |

  Through bUnit, which writes the whole component's markup again after every render with a change, a streaming frame
  went from 1.9-2.1 ms / 672 KB to 1.5-1.7 ms / 595 KB - nearly all of it bUnit's markup - and the same rows again from
  0.48-0.55 ms / 53 KB to 0.12-0.14 ms / 15 KB. The DOM edits a browser receives are the same before and after: the
  diff found the unchanged cells unchanged then too, at the cost of reading and comparing them.
- **No browser run.** The browser scenario streams Markdown, with no table.
- **Verified:** the unit suite (33,021), the AI E2E suite in both modes (616 each) and the MCP suite (276) pass. New
  tests in `BitAiDataTableTests`:
  - `BitAiDataTableShouldDrawAgainOnlyTheRowsThatChanged` (fails with no row kept) and
    `BitAiDataTableShouldDrawEveryRowAgainForANewColumnOrNewRowClasses` (fails without the epoch moving for new columns,
    without it moving for new row classes, and with the cells kept across a change of the columns).
  - `BitAiDataTableShouldDrawItsFirstMaxRowsAndAButtonThatShowsTheRest`, `BitAiDataTableShouldDrawEveryRowItsMaxRowsDoesNotCut`
    (null, 0, -1, equal, more), `BitAiDataTableShouldCountTheRowsPastItsCutAsTheyArrive`,
    `BitAiDataTableShouldTakeMaxRowsFromTheCascade`.
  - `AiRenderCountBaselineTests.Ai_StreamedLastRowOfAHundredRowTable` (fails with no row kept).

### 2026-12-18 - A10.2 implemented (working tree)

- **Read once per element.** `BitAiStructuredDataView` walked an array on every render to tell whether it is a table,
  and enumerated an object and wrote every label through `Humanize` on every render, with a new `RenderFragment` per
  value. It now reads its value once per element: whether an array is a table, and an object's entries, each a name, a
  label, the value and the content drawing it, made once. A render with the element it read last - a parent rendering
  again - reads nothing.
- **A streamed object keeps its entries.** Each frame of a stream is a new element; an entry whose name is the one at its
  place (`JsonProperty.NameEquals`, which compares the UTF-8 in place and costs no string) is kept, label and all, and
  draws the value of the new element. Only a new name is humanized.
- **One identity check.** The "same element as last time" test `BitAiDataTable` made (`IsBuiltFrom`) is now the internal
  `BitAiBuiltFrom`, which the view and the table both use, and A10.4's `BitAiJsonView` will.
- **After (a temporary timing test, deleted after; Release, CoreCLR, the framework's `HtmlRenderer`, a host component
  handing the view a part; five rounds, the first left out):**

  | Per render | Before | After |
  |---|---|---|
  | An object of 60 properties, the same part again (a parent render) | 0.061-0.066 ms, 22.6 KB | 0.035-0.041 ms, 2.6 KB |
  | An object streaming in, one more property a frame (1 to 60) | 0.032-0.072 ms, 13.2 KB | 0.028-0.035 ms, 3.3 KB |
  | A table of 200 rows, the same part again | 0.095-0.14 ms, 13.1 KB | 0.093-0.13 ms, 13.2 KB |

  The table's walk was a few microseconds of that; the rest is `BitAiDataTable` rendering again and handing its 200 row
  regions their parameters, each of which then declines to draw. A `ShouldRender` of the table on the element and its
  other parameters would save it; it is not part of this item.
- **No browser run.** The browser scenario streams Markdown, with no structured part.
- **Verified:** the unit suite (33,025) and the AI E2E suite in both modes (616 each) pass; no demo page or API changed,
  so the MCP suite was not run. New tests in `BitAiStructuredDataViewTests`:
  - `TheValueIsReadOncePerElement` (fails when the view reads every element it is handed);
  - `AStreamedObjectKeepsTheEntriesItHadAndDrawsTheirNewValues` (fails when a kept entry keeps its old value);
  - `AnotherNameAtAnEntrysPlaceIsAnotherEntry` (fails when an entry is kept whatever its name);
  - `AViewHandedValuesOfOtherShapesDrawsEachAsItsOwn` (fails when an array once a table stays one).

### 2026-12-19 - A10.3 implemented (working tree)

- **Split once per content.** `BitAiArtifactView` split a CSV or TSV table's whole content in its markup on every render
  (`ParseDelimited`, a list per row and a string per field) and drew every cell again. The rows are now kept for the
  content they were split from, by reference, as the JSON of a table already was (`ParsedJson`), and for the delimiter.
- **Streaming splits the tail.** While a table streams in, its content grows at the end. A line break ends a row only
  outside quotes, so the rows that ended in one are final: content whose start is the text of those rows (compared in
  place) keeps them, and only the text after them - the row still being written, and the new ones - is split again.
  Other content (another version, content set anew) is split from the start.
- **A row is drawn in a region of its own** (`BitAiKeyedRegion`, as A10.1's rows are), keyed on the kept row, whose
  content is made once; the epoch moves when the classes or styles of the cells change. So a delta draws the row it
  changed and the rows it added, and a panel rendered again with the same content draws none.
- **`BitAiKeyedRegion.ShouldRender` no longer boxes.** It compared its drawn state through `Equals(object)` with a
  nullable struct, which boxed the state and type-checked it on every render of every region. It now unwraps it first and
  compares it typed. Every region gains: the message list's, A10.1's table rows', these.
- **After (bUnit):** a CSV artifact of 100 rows, 10 deltas in the last row: rows drawn 1,000 (every row diffed, as no
  component) → 10.
- **After (a temporary timing test, deleted after; Release, CoreCLR, the framework's `HtmlRenderer`, a host component
  handing the view a table artifact of 500 rows and 6 fields, 25,444 characters, with a render interval long enough that
  only the renders the test drives run; five rounds, the first left out):**

  | Per render | Before | After |
  |---|---|---|
  | The same content again (a parent render) | 0.63-0.69 ms, 217 KB | 0.12-0.13 ms, 15.7 KB |
  | The last fifth streamed 40 characters a frame | 0.59-0.65 ms, 247 KB | 0.12-0.14 ms, 64-68 KB |
  | The whole table streamed 200 characters a frame | 0.35-0.41 ms, 150 KB | 0.10-0.11 ms, 49 KB |

  Of the after, the region's boxing was more than half: with the old `ShouldRender` the three rows read 0.30 ms / 35 KB,
  0.31 ms / 82 KB and 0.21 ms / 59 KB. Most of what a streamed frame still allocates is the artifact's own: `Content`
  builds the whole text again after every delta (50 KB of UTF-16 here), which the view only reads.
- **No browser run.** The browser scenario streams Markdown, with no artifact.
- **Verified:** the unit suite (33,030) and the AI E2E suite in both modes (616 each) pass; no demo page or API changed,
  so the MCP suite was not run. New tests in `BitAiArtifactViewTests`:
  - `ACsvTableDrawsAgainOnlyTheRowsADeltaChangedOrAdded` (fails when nothing is kept across deltas, and when the same
    content is split again);
  - `ACsvTableIsSplitAnewForContentThatDoesNotStartWithItsRows` (fails when the rows are kept without comparing the
    content they ended at);
  - `AQuotedLineBreakStreamedAcrossDeltasStaysInItsField`;
  - `ACsvTableIsDrawnAgainForNewCellClassesAndAnotherDelimiter` (fails without the epoch moving for new cell classes,
    and when the rows are kept across a change of the delimiter).
  - `AiRenderCountBaselineTests.Ai_StreamedLastRowOfAHundredRowCsvArtifact` (fails when nothing is kept across deltas,
    and when the count of the rows kept is not carried from one delta to the next).

### 2026-12-19 - A10.4 implemented (working tree)

- **Drawn again only for what it draws from.** `BitAiJsonView` took every render of its host for a change - a
  `JsonElement` parameter always counts as changed - and drew every node again. It now has a `ShouldRender` over its
  value's element (the internal `BitAiBuiltFrom` of A10.2), a count of its toggles, how much of a tree starts open, the
  class and style parts, the params cascade and the base's parameters, attributes and options (`DrawnBaseChanged`, as the
  code block and Markdown views do).
- **A node per entry, kept.** A render made a closure and a fragment per node, a path string per node, a
  `StringBuilder` per quoted key and string, counted an object's entries through `Enumerable.Count()` (boxing its
  enumerator), and built every part's class string per node. Each entry is now a node made once, with its path, its key as
  JSON writes it and its toggle's handler; it reads its element's kind and entry count once per element, and its scalar
  text and collapsed braces the first time they are drawn. The class strings are made once per parameter pass.
- **Streaming reuses the nodes.** A value streamed in is a new element on every frame: the root reads it, and a
  container's entries are read again the next time it is drawn open. An entry at the place and with the name (or, in an
  array, the index) of one read before keeps its node and reads its new element; a string whose text did not change
  keeps its quoted text.
- **A toggle keeps its handler.** The handler was a new closure on every render, so the diff gave every button of the
  tree a new event handler on every render (one attribute edit each, sent to the browser under Server). It is now the
  node's own delegate, which the diff finds unchanged, and it draws the tree again itself.
- **After (bUnit):** a finished tool result holding a tree of 81 nodes, its view rendered again by its host 10 times:
  JSON tree renders 10 → 0.
- **After (a temporary timing test, deleted after; Release, CoreCLR, the framework's `HtmlRenderer`, a host component
  handing the view a value, with a render interval long enough that only the renders the test drives run; three rounds):**

  | Per render | Before | After |
  |---|---|---|
  | The same tree of 220 nodes again (a parent render) | 0.31-0.38 ms, 139 KB | 0.004-0.005 ms, 0.6-0.7 KB |
  | The same tree as a new document every render | 0.29-0.36 ms, 139 KB | 0.17-0.25 ms, 0.7-0.8 KB |
  | An object of 30 strings streamed 40 characters a frame | 0.032-0.034 ms, 12.6-13.2 KB | 0.019-0.022 ms, 1.4-2.0 KB |
  | A collapsed array of 1,000 objects under an open root, again | 0.013-0.016 ms, 2.4 KB | 0.004-0.005 ms, 0.6-0.7 KB |
  | A toggle of one group of the 220-node tree | the whole tree, as above | 0.115 ms, 0.4 KB |

- **No browser run.** The browser scenario streams Markdown, with no JSON tree.
- **Verified:** the unit suite (33,036) and the AI E2E suite in both modes (616 each, `BitAiJsonViewE2ETests` among
  them, clicking the toggles in a browser) pass; no demo page or API changed, so the MCP suite was not run. Eleven
  mutations, each failing at least one test. New tests in `BitAiJsonViewTests`:
  - `TheSameValueAgainDrawsNothing` (fails without the `ShouldRender`, and when it does not compare the element);
  - `TheSameValueIsDrawnAgainForWhatElseItIsDrawnWith` (fails when it leaves out how much of a tree starts open, and
    when the class strings are not made again for new classes);
  - `AStreamedValueKeepsTheTogglesOfTheEntriesItHad` (fails when the nodes are not kept, when a string's quoted text is
    kept whatever its new text, and when the entries are not read again for a new element);
  - `AnEntryOfAnotherNameOrKindAtAPlaceIsDrawnAsItself` (fails when an array reuses a node without comparing its
    index, and when the label is kept across a change of kind);
  - `ACollapsedContainerCountsTheEntriesOfItsNewElement` (fails when the collapsed braces are kept across a new count);
  - `AiRenderCountBaselineTests.Ai_FinishedToolResultRenderedAgainByItsHost` (fails without the `ShouldRender`).
  The toggle tests that were there fail when a toggle does not move the count the view is drawn again for.

### 2026-12-19 - A11.1 implemented (working tree)

- **The copied text is read once per change of the message.** `BitAiMessageActions` called `Message.GetText()` in its
  markup on every render. A message of one text part hands back that part's string, which costs nothing, but a message
  of more than one part (text around a tool call, an image with its alternative text) put the whole text together in a
  `StringBuilder` each time, and the copy button was handed a new string it compared with the old one character by
  character. The text is now kept with the message and the `Version` it was read at, and read again only for another
  message or a new version - every change of a part or of the parts moves it. The version is read before the text, so
  a change made while it is being put together is read on the next render. `GetText` itself is left as it is: other
  callers want the text as it is now, and the alternative text of an image part and the text of a custom part are plain
  properties whose setters notify nothing.
- **Not read on click instead:** the read-aloud button is shown only for a message with text, which the row needs on
  every render anyway, and the copy button takes its text as a parameter; reading it on click would have meant a new
  parameter on `BitAiCopyButton`, and the cache needs no API.
- **After (a temporary timing test, deleted after; Release, CoreCLR, the framework's `HtmlRenderer`, a host component
  rendering the row of a finished message again, with a render interval long enough that only the renders the test
  drives run; three rounds of 500 renders):**

  | Per render | Before | After |
  |---|---|---|
  | A message of one text part of 6,000 characters | 0.019-0.056 ms, 2.4 KB | 0.022-0.055 ms, 2.4 KB (unchanged) |
  | Three text parts of 2,000 characters and a tool call | 0.025 ms, 30.1 KB | 0.021 ms, 2.4 KB |

- **No browser run, no render count:** the renders are the same; only what each one does changed.
- **Verified:** the unit suite (33,038) and the AI E2E suite in both modes (616 each) pass; no demo page or API changed,
  so the MCP suite was not run. New tests in `BitAiMessageActionsTests`:
  - `TheCopiedTextIsPutTogetherAgainOnlyOnceTheMessageChanged` (counts the reads of a part's text; fails when the text
    is put together on every render, and when it is kept across a new version);
  - `AnotherMessageIsCopiedAsItself` (fails when the text is kept for another message of the same version).

### 2026-12-19 - A11.2 implemented (working tree)

- **Citations are woven in one pass.** `BitAiTextPartView` weaves the anchored citations of its message into the text as
  `[n]` markers, again for every version of the part, which for a streamed answer is every frame its text grows in. It
  filtered the citations through three LINQ `Where`s, read the text for code from its start once per citation
  (`IsInsideCode`), sorted them with `OrderByDescending` / `ThenByDescending`, and inserted each marker with
  `StringBuilder.Insert` into a copy of the whole text, which moves everything after it. Now:
  - the citations the part anchors are counted in a plain loop first, and a part none of them anchors in - most parts,
    and every part of a message with no citations - is handed back as it is, with nothing allocated;
  - the ones it anchors are sorted by offset (and number, so the markers of one offset read "[1][2]"), and the text is
    read for code once, up to the last of them: a resumable `CodeScanner` answers each offset from where the one before
    it stopped, skipping to the next backtick (or line break, while a code span is open) with a vectorized search;
  - the woven text is written by `string.Create` straight into a string of its final length, and a part whose citations
    all end in code is handed back as it is too.
- **One behaviour change:** a citation whose offsets are both negative (anchored, since its end is after its start, but
  before the text) is now left out; it used to throw from `StringBuilder.Insert`. The numbers are written in the invariant
  culture, which gives the same digits as before for every number a message assigns.
- **After (a temporary timing test, deleted after; Release, CoreCLR, the weave called directly on a 20,077-character
  Markdown answer - sentences with inline code, a fenced block - whose citations end at sentence ends, every fourth
  inside an inline code span; three rounds):**

  | Per weave | Before | After |
  |---|---|---|
  | 12 citations | 96-150 us, 80.3 KB | 17-23 us, 39.4 KB |
  | 40 citations | 298-442 us, 82.1 KB | 24-26 us, 39.7 KB |
  | No citations | 0.02-0.31 us, 0.37 KB | 0.02-0.13 us, 0 KB |
  | 12 citations of another part | 0.19-0.99 us, 0.68 KB | 0.49-0.55 us, 0 KB |
  | The answer streamed in 394 chunks, woven after each (totals, the part's own text included) | 14.8-24.0 ms, 23.9 MB | 4.4-8.6 ms, 15.6 MB |

  What is left per weave is the woven string itself (twice the length of the text in bytes); the part's own text string
  is what is left of the streamed total.
- **No browser run, no render count:** the renders are the same; only what each one does changed.
- **Verified:** the unit suite (33,040) and the AI E2E suite in both modes (616 each) pass; no demo page or API changed,
  so the MCP suite was not run. New tests in `BitAiTextPartViewTests`:
  - `TheWovenTextIsWhatOneInsertionPerCitationWove` (400 seeded random texts of backticks, fences and blank lines, with
    citations of this part, another part and none, before, inside and past the text, against the old insertion one by
    one; it also checks `IsInsideCode` at a random offset against the old scan);
  - `APartWithNoMarkerToWeaveIsHandedOnAsItIs` (the same string back for no citations, another part's, one past the
    text, one in code and one before the text; then one marker woven).

  Eight mutations, each failing a test: the scanner not going on from where it stopped, a copy made when nothing was
  kept, the numbers of one offset sorted down, the offsets left unsorted, a blank line not closing a code span, line
  breaks never searched for, a negative end kept, and a citation of another part taken.

### 2026-12-19 - A11.3 implemented (working tree)

- **The page is watched for the scrolling boxes only once one is on it.** `BitAiScrollStops.ts` (kept for the markup
  `data-bit-ai-scroll`, so in every app that uses one of the components drawing such a box, bundle or lazy) installed a
  `MutationObserver` on `document.documentElement` with `childList`, `subtree` and `characterData` as it loaded: every
  change of every page of the app - a text node of any component, a grid's rows - was a record handed to it, and every
  record a `closest()` walk up the tree. Now:
  - the script observes nothing as it loads. At `DOMContentLoaded` (or at once, when loaded later) it looks for a box
    once, and starts the watch when the page holds one - a page rendered on the server, statically or ahead of its
    interactivity - and it does the same after each enhanced navigation of a static page (`Blazor.addEventListener
    ('enhancedload')`, where Blazor is there to listen to);
  - a box drawn interactively is reported by the view that drew it, after that render: `BitAiCodeBlockView` and
    `BitAiDataTable` always, `BitAiErrorView` and `BitAiAgentStepView` once their detail is shown,
    `BitAiReasoningPartView` while its panel is open, `BitAiMarkdownView` once it draws a table.
    a `BitAiScrollBoxReport` field of each of those views asks once per view (a member of `BitAiComponentBase` at first,
    moved to the views in A11.9, see its entry), and `BitAiScrollStops.StartAsync` (new, internal) calls
    `BitBlazorUI.AiScrollStops.start` once per `IJSRuntime` - once per WebAssembly app, Server circuit or WebView page -
    and again only after a call that failed. Every later box of the runtime is found by the watch;
  - the watch observes the page for elements coming and going alone (`childList`, `subtree`, no `characterData`); what
    changes inside a box - a streaming code block growing wider than its box without the box changing size - is
    observed on the box itself, by one observer every box is registered with.
- **Kept:** the tab stop of a box with something to scroll, in every engine and render mode, and a box rendered by the
  server with no app running in the page (`ABoxTheServerRendered_TakesItsStopWithNoAppRunning`). Once started, the watch
  stays for the rest of the runtime, as before; a page of the app shown after one with a box is watched for elements
  coming and going, never for text.
- **After (a temporary E2E measurement, deleted after; Chromium, the E2E host, the AI script's observers counted by an
  init script wrapping `MutationObserver`; two runs per mode, Server and WebAssembly alike):**

  | Records handed to the script's observers | Before | After |
  |---|---|---|
  | A page with no AI component (`/e2e/basic-list`), loaded | 2,622 (2.6-3.9 ms of callbacks) | 0, no observer |
  | The same page, 500 elements added and 2,000 text changes | 2,502 (1.8-2.2 ms) | 0 |
  | The chat page, loaded (no box yet) | 2,115 (2.6-3.0 ms) | 0, no observer |
  | A Markdown reply with a table and a code block | 191-199 (0.4-0.6 ms) | 87-132 (0.2-0.4 ms) |
  | An echo reply streamed after it (no box) | 93-94 (0.1-0.6 ms) | 76 (0-0.2 ms) |

- **Verified:** the unit suite (33,046, the asset-trimming and lazy-script contract tests among them, which resolve the new
  `BitBlazorUI.AiScrollStops.start` identifier) and the AI E2E suite in both modes (620 each) pass; no demo page or API
  changed, so the MCP suite was not run, and the trimming suite was not run either: the script is the same piece, kept by
  the same `markup` comment, with one export more. That was wrong: run in A11.9, the trimming suite found the report on
  the base class keeping BitAiScrollStops.js in an app that renders a copy button alone, and the report moved to the
  views (see A11.9). New tests:
  - `BitAiScrollStopsTests` (unit): the first box of a runtime starts the watch and no later one calls again; the error
    view, the agent step, the reasoning panel and the Markdown view report only once they draw their box; a start that
    failed is made again by the next box;
  - `BitAiScrollStopsE2ETests` (browser, both modes): a page with no box hands the script no record; the first box drawn
    into a page with none starts the watch, and a box drawn after it is found by the watch; a box whose content outgrows
    it (a new `#cbv-grow` section of the code block page) takes its stop; a box the server rendered takes it with Blazor's
    script held back.

  Eleven mutations, each failing a test: in the script, the watch started as it loads, no content watch on the boxes,
  no look for a box at load, the page not watched for new boxes; in .NET, the report doing nothing, each of the four
  conditional views reporting before it draws its box, no memory of a started runtime, and a failed start kept (the
  report doing nothing and the error view reporting early were run against both suites, and failed both).

### 2026-12-19 - A11.4 implemented (working tree)

- **Smooth streaming keeps its rate in characters per second, and a model faster than the cap no longer leaves the text
  ever further behind.** `BitAiEventStreamExtensions.Paced` (on by default through `BitAiChatSessionOptions.Pacing`)
  released at most `MaxCharsPerTick` (48) characters each time it woke up, every `Interval` (16 ms), and took them off the
  front of a `StringBuilder` with `Remove(0, n)`. So a wake-up later than the interval (a 15.6 ms system timer, a
  background tab firing timers once a second, a slow consumer) slowed the text down with it, and a model writing faster
  than 48 characters a tick left the text further behind for as long as the reply lasted. Now:
  - a chunk is sized by the time since the last one (`Stopwatch`), in ticks of `Interval`: a late wake-up carries the
    characters of every interval it spans. The first chunk after the buffer ran dry spans one tick, so a pause in the
    reply is no time the pacer owes text for;
  - the cap gives way to a backlog that would take more than four drain windows (`TargetDrain`) to release at it: the
    chunk grows to a quarter of the sticky per-tick rate, so the largest backlog since the buffer last ran dry drains in
    four windows, and the end of a reply is held back by four at most (one while the text comes no faster than the cap,
    as before). Below that the cap holds exactly as it did;
  - the buffer is a `char[]` read through an index: a chunk taken off it moves nothing that is left, and the text is moved
    down to the start of the array only once the array has no room at its end (or into one twice the size).
- **Docs:** `Interval`, `MaxCharsPerTick` and `Paced` say how a tick is timed and when the cap gives way, and so does the
  streaming scenario page's "Text pacing" section. No API change; `BacklogWindows` (four) is a constant, not an option.
- **Before / after (a temporary harness in Release, deleted after; the default options, real timers; three rounds each):**

  | Scenario | Before | After |
  |---|---|---|
  | A 3,000-character burst | 1,122-1,321 ms (63 chunks, 2,300-2,700 chars/s) | 564-572 ms (29-30 chunks) |
  | A 12,000-character burst | 4,781-5,210 ms (250 chunks) | 565-581 ms (27-32 chunks) |
  | A model writing 4,000 chars/s for 3 s: text behind at its end | 1,599-1,705 ms, and growing 0.5 s a second | 546-567 ms, bounded |
  | A model at 2,000 / 1,000 / 300 chars/s: text behind at its end | 50-170 ms | 50-117 ms |
  | 1,200 characters, a consumer taking 30 ms over each chunk | 1,301-1,312 ms (25 chunks of 48) | 431-471 ms (9-10 chunks) |
  | 1,200 characters, a consumer stalling 1 s every tenth chunk | 2,526-2,573 ms | 1,232-1,244 ms |
  | 60,000 characters drained in chunks of 48, no interval (the buffer's own cost) | 0.93-0.96 ms, 334 KB | 0.16-0.17 ms, 335 KB |

  The machine's timer woke the pacer every 16.7-17.4 ms during the runs; the consumer rows stand in for a coarser one.
- **Verified:** the unit suite (33,052), the AI E2E suite in both modes (620 each) and the MCP suite (276; the
  streaming scenario page changed) pass. New tests in `BitAiTextPacingTests`:
  - the cap holds for a backlog that drains within four windows at it, and a larger one goes out in four (with no
    interval and a ten-tick window, so the chunks are sized by the backlog alone);
  - a chunk released late carries the characters of every interval since the last one (a consumer taking 50 ms over
    each chunk of a 5 ms tick), and text coming after the buffer ran dry starts from one tick;
  - text coming in while the buffer drains comes out whole and in order, surrogate pairs unsplit (400 random parts),
    and so does text let in behind a partly released backlog, which moves the text down and then grows the array.

  `PacingKeepsSmoothingWhenCompletionArrivesRightAfterTheText` now paces at 10 ms rather than 1 ms, so the deltas it
  counts stay several on a machine whose timer wakes the pacer late. Seven mutations, each failing a test: no elapsed
  time in the chunk, no backlog rule, the backlog rule at one window, the text not moved down, the text not copied into
  a larger array, the array grown too little, and the time of the last chunk kept when the buffer runs dry.

### 2026-12-19 - A11.5 implemented (working tree)

- **An event is read from the bytes it arrived in, through pooled memory, and not copied after.** The client end of every
  transport read each event more times than it needed to:
  - `BitAiSseTransport` had `SseParser` make a string of each event's data, which `JsonSerializer` encoded back into
    UTF-8 to read; it now hands the parser a delegate that reads the event from the data's UTF-8 bytes
    (`SseParser.Create<BitAiEvent?>(stream, (_, data) => ...)`), an item with no data still skipped;
  - `BitAiWebSocketTransport` decoded each text message into a string (`Encoding.UTF8.GetString`) for the same round
    trip; it now reads the event from the receive buffer when the message took one read, and from a buffer of the reply's
    own, emptied for each message, when it took more, instead of a new `ArrayBufferWriter` per such message. A binary
    message, however many reads, is skipped as before;
  - `BitAiEventJsonConverter.Read` copied every event into a document of its own (`JsonElement.ParseValue`), and then
    every event it built into another with `with { Timestamp, MessageId }`. It now parses into a `JsonDocument` of pooled
    memory it disposes once the event is read, cloning out only the JSON values an event keeps as JSON (arguments, a
    structured value, props, custom data, a tool's value; what is deserialized into a type is the serializer's copy
    already), and gives the event its timestamp and message id through an internal `BitAiEvent.SetEnvelope`, so
    `Timestamp` and `MessageId` are now properties over two private fields, with the same public shape.
- **API (an addition):** `BitAiWireSerializer.Deserialize(ReadOnlySpan<byte> utf8Json, options)`, beside the `string`
  and `JsonElement` overloads, for a transport of an app's own; the server scenario page says so. The SignalR transport,
  which is handed a `JsonElement`, gains the converter's half. The wire format is unchanged (`BitAiWireContractTests`).
- **Before / after (a temporary harness in Release, deleted after; 20,000 events, 99 text deltas to every tool call with
  arguments, 2.8 MB of JSON; three rounds, the last one shown, the first two warming the JIT):**

  | Path | Before | After |
  |---|---|---|
  | `Deserialize(string)` | 853 ns, 731 B an event | 873 ns, 336 B |
  | The WebSocket transport's read before (`GetString`, then `Deserialize(string)`) / after (`Deserialize(ReadOnlySpan<byte>)`) | 926 ns, 1,045 B | 794 ns, 336 B |
  | `Deserialize(JsonElement)` (the SignalR transport's) | 814 ns, 731 B | 819 ns, 336 B |
  | The SSE transport over a stub handler, 20,000 events | 20.2 ms, 1,070 B an event | 19.2 ms, 360 B |
  | The WebSocket transport over a loopback socket (the server's sends counted too) | 33.2 ms, 1,052 B an event | 24.6 ms, 345 B |

  The time is the parse, which both versions do; what goes is two thirds of what each event allocates.
- **Verified:** the unit suite (33,057), the AI E2E suite in both modes (620 each) and the MCP suite (276; the server
  scenario page changed) pass. The trimming suite was not run: it would publish into the existing
  `%TEMP%/bit-blazorui-trimming`; the reader still goes through the source-generated metadata and `JsonDocument`, both
  trim and AOT safe. New tests:
  - `BitAiWireFormatTests`: every built-in event round-trips through its UTF-8 bytes; what an event keeps of its JSON
    stays what it was after the read, however many reads reuse the pooled memory after it;
  - `BitAiWebSocketTransportTests`: events of several reads between events of one arrive whole; a binary message of
    several reads is skipped, and the text event after it is read on its own (a raw server);
  - `BitAiTransportEndToEndTests`: the SSE transport skips a comment and an item with no data, reads data over two
    lines as one event, and one longer than the parser's reads, with characters of several bytes, whole.

  Six mutations, each failing a test: an element kept from the disposed document (each of the two helpers), no
  envelope on the event, an item with no data read, the gathering buffer not emptied, and the gathering left on after a
  message of several reads. The last one survived the other tests, since only a binary message continues the loop past
  it; the binary test was written for it.

### 2026-12-19 - A11.6 implemented (working tree)

- **Five views keep what they work out from a list until it is another list.** A message's parts and citations are
  copy-on-write arrays (a new one for each part or citation added or removed), so a reference says whether they changed;
  a list of the app's own is also compared by its count, the rule of the in-place edits decision:
  - `BitAiSourceList` grouped, sorted and copied its citations (`GroupBy` / `Min` / `OrderBy` / `ToList`) on every
    parameter pass; it now does so only for another list of citations, or the same one with another count;
  - `BitAiSourceCard` parsed its source's address up to three times a render (the link, then the host - itself a check
    and a parse) and the favicon's once more; it reads the link, the host and the favicon once per source (a record, so
    another one is another reference), the link and the host from one parse. The image policy is still asked about the
    favicon on each render, since the policy and the page's address can change under the same source;
  - `BitAiChatMessage` looked through every part for a sources part (`Parts.Any`) on each render; it looks once per list
    of parts;
  - `BitAiMessagePartView` picked the citations a sources part names into a new array on every render, which handed its
    source list a new list each time, and so had it list its sources again; it picks them once per list of the message's
    citations and list of ids (or count of them). `NumberOf` is a loop rather than a `FirstOrDefault` closure;
  - `BitAiMessageList` checked whether an added message was listed already with `List.Contains`, a walk of the whole
    transcript for every message added; it keeps a reference set of the messages it lists beside the list (cleared and
    filled by `Rebuild`, joined in `OnMessageAdded`, left in `OnMessageRemoved`).
- **Before / after (a temporary bUnit harness in Release, deleted after; three rounds each, the last two shown):**

  | Scenario | Before | After |
  |---|---|---|
  | `BitAiSourceList` re-rendered with the same 12 citations (8 sources) | 142-148 us, 15,960 B | 123-125 us, 11,280 B |
  | `BitAiSourceCard` re-rendered with the same source | 40-42 us, 5,088 B | 41-44 us, 4,728 B |
  | `BitAiMessagePartView` of a sources part naming 6 citations, re-rendered | 130-136 us, 14,546 B | 112-118 us, 10,609 B |
  | `BitAiMessageList`: 2,000 messages added onto 3,000 | 64-73 ms | 14.5 ms |

  `BitAiChatMessage` measured the same (9-13 us, 2,560 B): its render gate skips a pass with unchanged inputs, so the
  look through the parts ran only on the renders that draw, where it now runs once per list of parts. What is left of a
  list's re-render is its cards rendering again, a render gate's work rather than a cache's.
- **Verified:** the unit suite (33,063) and the AI E2E suite in both modes (620 each) pass; no demo page or API changed,
  so the MCP suite was not run. New tests:
  - `BitAiSourceListTests`: the same citations handed over again are not read again (a list counting its reads), and a
    list added to in place is listed again;
  - `BitAiSourceCardTests`: another source is read for its own link, host and favicon, and one with no address drops them;
  - `BitAiChatMessageTests`: a sources part added after the first render takes the list over from the message, and the
    message lists the sources again once the part is removed;
  - `BitAiMessagePartViewTests`: a sources part hands its source list the same citations on every render until the
    message cites another one it names;
  - `BitAiMessageListTests`: a message removed and added again is listed again, at the end, once.

  Seven mutations, each failing a test: the source list listing on every pass, and ignoring the count; the card never
  reading another source; the chat message never looking at the parts again; the part view picking on every render, and
  ignoring the message's citations; the message list keeping a removed message in its set.

### 2026-12-19 - A11.7 implemented (working tree)

- **The conversation list builds its groups once per list, skips a pass with nothing new, and can draw a page at a
  time.** `BitAiConversationList` sorted its conversations, grouped them (`OrderByDescending` / `GroupBy`), converted
  every conversation's time to the zone and formatted a month heading for each on every render, gave every row and delete
  button new handlers (lambdas), which the diff then took for changed, and put the classes of every row together again.
  And it drew every conversation. Now:
  - the groups are built once per list (its reference, or its count for a list of the app's own added to in place), zone,
    day, string table and id: each conversation a row holding its position, title, the name of its delete button and its
    two handlers, made once, so the diff finds them unchanged; the classes and styles of the item buttons are put
    together once per render rather than once per row;
  - a pass of the parent is drawn only when something the list draws from moved (the list and its count, the open
    conversation, `ShowNewButton`, whether `OnDelete` is set, `PageSize`, the zone and the day, the class and style parts,
    the cascade, and the base parameters and options through `DrawnBaseChanged`), the render gate of `BitAiChatMessage`;
    a render the list asks for itself (the browser's zone arriving, an event, a delete's) always goes ahead;
  - **API (additions):** `PageSize` (`int?`, null by default: everything is drawn, as before; on
    `BitAiConversationListParams` too), the `ShowMoreButton` class-style part and the `BitAiStrings.ShowMoreConversations`
    label. A list cut to `PageSize` draws its newest conversations a page at a time - the groups up to the cut, the last in
    part - and a button under them that draws the next page and moves the focus to its first conversation, since the
    button goes away with the last page; the open conversation is always drawn, with the pages up to it. Bounded opt-in,
    as `MaxRows` is for the data table, rather than paged by default or virtualized: `Virtualize` would flatten the
    groups, each a list named by its heading, into one (the maintainer's choice, asked 2026-12-19). The demo page has a
    "Page size" section (examples 7-9 renumbered), the rows of the new parameter and part, and the options page the row of
    the new string.
- **Tried and dropped:** each row in a `BitAiKeyedRegion` keyed on the row and whether it is the open one, so another
  conversation opened draws two rows. It drew less for a selection (450 KB instead of 588 KB at 3,000 conversations) but
  made the first render a component per row heavier (30.1 MB instead of 23.8 MB, 85-119 ms instead of 58-85 ms).
- **Before / after (a temporary harness in Release on a bare `Renderer` whose batches go nowhere, deleted after; three
  rounds, the last two shown):** bUnit was set aside for this one, since it writes the markup of the whole list after every
  render, whatever was drawn, which in a 3,000-row list outweighs the list's own work.

  | Conversations | First render, before / after | A pass with nothing new | Another conversation opened |
  |---|---|---|---|
  | 300 | 1.4-1.8 ms, 2,071 KB / 3.0 ms, 2,109 KB | 0.7-0.8 ms, 388 KB / 0 ms, 0-1 KB | 0.75-0.79 ms, 388 KB / 0.3-0.6 ms, 60 KB |
  | 1,000 | 13.6-14.8 ms, 7,498 KB / 16.9-17.8 ms, 7,619 KB | 3.6 ms, 1,280 KB / 0 ms, 0-1 KB | 4.3-4.5 ms, 1,281 KB / 0.7-0.8 ms, 197 KB |
  | 3,000 | 64-66 ms, 23,465 KB / 58-60 ms, 23,805 KB | 15-21 ms, 3,812 KB / 0 ms, 0-1 KB | 15-16 ms, 3,811 KB / 4.6-5.7 ms, 588 KB |

  With `PageSize="50"` the first render draws 50 rows whatever the length of the list: 0.6-0.9 ms and 491 KB at 300
  conversations (4.2-4.8 ms and 2,111 KB drawing all), 2.4-7.6 ms and 1,686 KB at 3,000 (77-87 ms and 23,829 KB); the
  1.2 MB left at 3,000 is the groups and rows built for the whole list, which a later page then draws from.
- **Verified:** the unit suite (33,073; the parameter-order, demo-table and params-cascade contract tests among them) and
  the AI E2E suite in both modes (620 each) pass, and the MCP suite (276; the demo page, the options page and the API
  changed). New tests (`BitAiConversationListTests`):
  - a pass with nothing new is not drawn, and another conversation opened is;
  - the conversations are grouped once per list (a list counting its reads), and again for the same list added to in
    place;
  - another zone (a minute east of UTC, around the last half minute of a January) or string table groups them again;
  - a list cut to a page size draws a page at a time, moves the focus to the first conversation of the page drawn, and
    has no button once all are drawn; the groups past the cut are left out, headings and all; the open conversation is
    drawn with the pages up to it; no page size, zero, or one no smaller than the list draws everything; a disabled list
    draws no more of itself.

  Thirteen mutations, each failing a test: the gate drawing every pass, blind to the open conversation, blind to the
  count; the groups built on every render, blind to the count, the zone (which first survived: UTC and UTC+14 are another
  day for most of the day, which built the groups again anyway - the test moved to zones a minute apart), the string
  table; the open conversation not drawn, no focus after the next page, a disabled list drawing more, the rows not cut,
  the groups not cut, and the button drawing one page only. A check in the gate that drew the render after a delete was
  taken out rather than kept untested: the delete's own event renders the list anyway.

### 2026-12-20 - A11.8 implemented (working tree)

- **What is typed is written to the draft storage at most twice a second, not on every keystroke.** With a `DraftKey`,
  `BitAiPromptInput` wrote the whole text to the session storage through interop (`AiPromptInput.writeDraft`) on every
  keystroke - under Blazor Server a round trip each, carrying the whole draft. Now:
  - a keystroke marks the text as waiting and, unless a write is already on its way, starts an interval of half a
    second, at whose end the text is written as it is by then: a throttle rather than a debounce, so typing that never
    pauses is still written every half second, and a reload loses at most the last half second of typing;
  - what is waiting is written at once as the focus leaves the text, before the draft key changes (under the old key - an
    emptied composer taken off its key would otherwise leave the text it held before as the key's draft) and as the
    composer is disposed; a write made for another reason (a command, dictation, a submission put back, a key change)
    takes what is waiting with it, and a submission clears the draft rather than having what was typed written back
    after it;
  - what is typed while a write is on its way (a round trip under Server) waits for a write of its own, started as that
    one ends;
  - the interval runs on the `TimeProvider` registered with the app, else the system's (`GetAiService<TimeProvider>()`),
    which is what the tests advance. No API change; the `DraftKey` remarks say when the draft is written.
- **Before / after (a temporary bUnit harness, deleted after; 200 keystrokes typed at 8 a second on a fake clock):**

  | | Before | After |
  |---|---|---|
  | Draft writes | 200 | 50 |
  | Characters of draft sent | 20,100 | 5,100 |
  | Interop calls of the composer in all | 406 | 256 |

  The calls left per keystroke are mostly the `AutoResize` of A11.9.
- **Verified:** the unit suite (33,079) and the AI E2E suite in both modes (620 each, `Drafts_AReloadRestoresTheDraft_AndSendingItClearsIt`
  among them, which waits on the storage) pass; no demo page or API changed, so the MCP suite was not run. Tests:
  - `BitAiPromptInputDraftSaveTests` (new, on a `FakeTimeProvider`): typing writes the draft once per interval with what
    was typed by then; what is typed while a write is on its way is written next (a runtime of the test's own holds the
    write back, since bUnit answers a void call at once); what was typed is written at once as the focus leaves, and once
    only; a sent prompt leaves its draft cleared; what was typed is written under the old key before the key changes;
    what was typed is written as the composer goes;
  - `ADraftIsRestoredSavedAndCleared` and `TheDraftKeyKeepsTheUnsentTextOfTheComposer` now find no write as the text is
    typed, and the write once the clock has moved on half a second.

  Seven mutations, each failing a test: every keystroke written at once, no write on blur, none before the key changes,
  none as the composer goes, a sent prompt left waiting, an immediate write leaving the wait, and what is typed during a
  write left waiting. The first run of these turned up a race in the waiting itself: the write was marked done before it
  was made, so a keystroke arriving during a write's round trip would have waited for the next one; the write is now
  marked done after it is made, and starts another for what came in meanwhile.

### 2026-12-20 - A11.9 implemented (working tree)

- **What is typed is resized in the browser as it is typed.** `BitAiPromptInput` called `AiPromptInput.autoResize`
  from `OnAfterRenderAsync` whenever its text had changed - after every keystroke, the binding being `oninput`: a round
  trip per key under Blazor Server, with the box growing a line late. Now:
  - the composer registers an `input` listener on its textarea (`AiPromptInput.registerAutoResize`, keyed by its id),
    which resizes it as it is typed into, in the task of the event, and sizes it as it is registered - the text it was
    first drawn with; it registers again for another `MaxComposerRows`, and `unregisterAutoResize` (a teardown, in the
    script's `bit-lazy` comment) releases it as the composer goes;
  - a keystroke marks its text as resized, so the render after it calls nothing; a text set from code - a draft read
    back, a submission, dictation, a command, the app's own `Value` - is still resized from .NET once it is drawn.
  No API change.
- **Before / after (a temporary bUnit harness, deleted after; 200 keystrokes):** 199 `autoResize` calls (and one
  `InputFile.init`) before, no interop call at all after. With A11.8, typing into a composer with a `DraftKey` now costs a
  draft write every half second and nothing else.
- **A fix of A11.3, found by the trimming suite:** the script gained two exports, so the trimming suite was run, and two
  of its tests failed on what A11.3 had left (`TheScriptsShouldBeThoseTheRenderedComponentsCanReach`,
  `ATrimmedLazyAppShouldPublishTheModulesItCanReach`): an app rendering a copy button alone kept BitAiScrollStops.js,
  trimmed and lazy alike. A11.3 had put the report of a scrolling box on `BitAiComponentBase`
  (`ReportScrollBoxAsync`), so every AI component reached `BitAiScrollStops` and its interop identifier, which keeps the
  script. The report is now `BitAiScrollBoxReport`, a struct held as a field by the six views that draw such a box, and
  the base references nothing of the watch; both tests pass again, and they are what guards it.
- **Verified:** the unit suite (33,082; the lazy-script and asset-trimming contract tests among them, which resolve the
  two new identifiers and the new teardown), the AI E2E suite in both modes (623 each) and the trimming suite (65 of 89
  pass, 22 skipped as opt-in; the two Native AOT publishes fail on this machine, which has no Visual Studio C++ tools -
  `vswhere.exe not found` - before anything of the packages is compiled) pass. New tests:
  - `BitAiPromptInputResizeTests` (unit): what is typed is resized in the browser with no call from .NET (the listener
    registered once, with the composer's id and the row cap); a text set from code is resized once it is drawn, and the
    same text again asks for nothing; another row cap registers the listener again; the composer's dispose test now finds
    `unregisterAutoResize` too;
  - `BitAiPromptInputE2ETests` (browser, both modes): the text is resized in the very task of its input event, before
    .NET could have answered; a text set from code (a new `#pi-resize-fill` button) is resized once drawn; the text a
    composer is first drawn with (a new `#pi-resize-initial`) is sized as the listener is registered.

  Six mutations, each failing a test: a keystroke not taken as resized, a text set from code not resized, another cap not
  registered, the listener left registered (unit); no input listener, and no sizing as it is registered (browser).

### 2026-12-20 - A11.10 / S1.9 implemented (working tree)

- **The pulses of a running agent step and of a listening microphone are composited, not painted.**
  `BitAiAgentStepView` animated the spread of its running marker's `box-shadow`, and `BitAiVoiceInput` the spread of the
  `box-shadow` of the ring over its button - a repaint every frame for as long as a step ran (and several run at once) or
  the dictation lasted. Now each halo is drawn once, as a static `box-shadow` at the pulse's full extent on an `::after`
  of its own (the marker's new, the button's the one it had), and the pulse moves that layer's `opacity` and `transform`
  alone (0 and `scale(0.8)`, then 1 and `scale(1)`, then back), which the compositor animates without the main thread.
  The marker became the pseudo-element's containing block (`position: relative`). Reduced motion stops the animation
  and leaves the same static ring it showed before (the smaller spread); ForceAnimation keeps the pulse. Still on the
  motion tokens and the loop factor. No API change, and the public variables still color the halo.
- **Before / after (a temporary E2E harness, deleted after; Chromium, a trace of two seconds of the page - Paint,
  PrePaint and UpdateLayoutTree events counted; Server and WebAssembly alike):**

  | Page | Before | After |
  |---|---|---|
  | `/e2e/aiagentstepview`, six steps running | 852-866 Paint, 120-122 PrePaint | 14 Paint, 2 PrePaint |
  | The same, reduced motion (the ForceAnimation step still pulsing) | 252-254 Paint, 120-121 PrePaint | 14 Paint, 2 PrePaint |
  | `/e2e/aivoiceinput`, one microphone listening | 240-242 Paint, 120-121 PrePaint | 0 |
  | The same, not listening, or listening under reduced motion | 0 | 0 |

- **Verified:** the unit suite (33,082; the stylesheet contract tests among them - reduced-motion durations, private
  properties, state paint, right-to-left) and the AI E2E suite in both modes (625 each) pass; no demo page or API
  changed, so the MCP suite was not run, nor the trimming suite (no piece, export or `bit-trim` comment changed). Tests:
  - `BitAiAgentStepViewE2ETests`: the motion test reads the pulse off the marker's `::after` (a running step pulses, a
    completed one does not; reduced motion stops it and keeps the static halo; ForceAnimation keeps it), the halo is
    read there for its running color, and a new test finds the keyframes moving `opacity` and `transform` alone, with no
    `box-shadow` left on the marker;
  - `BitAiVoiceInputE2ETests`: a new test finds the listening ring's keyframes moving `opacity` and `transform` alone, and
    reduced motion stopping it with the ring left standing.

  Run against the stylesheets as they were (both files put back for the run), four of them fail - the two keyframe
  tests, the motion test and the halo's color.

### 2026-12-20 - A4 implemented for tables and quotes (working tree)

- **The rows of a table still being written are kept.** A table is one block, and no line of it is a stable point, so
  while it is the last one it was parsed again whole on every frame: every row split and its cells parsed inline. A row is
  built from its own line alone, so the row of a line the text has moved past - the header row too, once the delimiter
  row follows it - is now taken from the parse before, keyed on where the line starts and ends in the text; only the row
  being written is built again. A top-level table only: a table inside a list item or a quote is that block's text.
- **A quote the text ends inside reads its content on its own.** Its lines without their markers are a text of their
  own that grows as the quote does, so a top-level quote with nothing but blank lines after it hands that text to an
  incremental parser of its own - the same `BitAiIncrementalMarkdownParser`, kept from one parse to the next for the
  quote starting at that place - which keeps the quote's finished blocks as the document's parser keeps the document's
  (its lists' items and tables' rows included). It parses at the quote's depth and is handed the heading identifiers
  taken before the quote, so the content is what parsing it in place gives. A content holding a definition, or a line that
  kept a carriage return ("\r\r\n", which joining the lines would lose), is parsed in place as before, which tells the
  document's parse of the definition. A quote the text has moved past is parsed whole once more and then left to the
  stable prefix, as any block is.
- The internal `BitAiListItemReuse` became `BitAiBlockReuse`, which holds the items, the rows and the quote's parser; the
  parse context knows the depth of the parse's own lines (`TopDepth`), so a list or table in a quote read on its own keeps
  its items and rows too.
- **The view draws each row and each block of a quote through a host of its own** (`BitAiMarkdownBlockHost`, whose
  `Block` is now any parsed node), as A4 did for list items: a row is handed the view-wide version (its classes, the
  direction of its text), a block of a quote the caret (the last one of an open quote only) and the task items before it.
- **Before / after (a temporary Release harness, deleted after; the incremental parser fed 12-character deltas, then 20
  more words at the end; the view under a bare renderer counting what each render batch carried, 20 deltas; "before" is
  this working tree before this change):**

  | Text | Parse, whole stream | A delta at the end | 20 deltas drawn |
  |---|---|---|---|
  | A table of 200 rows (12.8 KB) | 598 MB, 153-490 ms | 1,135 KB, 258-682 us | 4,100 components, 218 edits, 32.8 MB |
  | - after | 40.7 MB, 27-57 ms | 69 KB, 37-39 us | 140 components, 98 edits, 2.2 MB |
  | A quote of 60 paragraphs (6 KB) | 68 MB, 19 ms | 273 KB, 62-106 us | 1,300 components, 100 edits, 7.4 MB |
  | - after | 20 MB, 8-9 ms | 78 KB, 25-46 us | 140 components, 60 edits, 1.8 MB |
  | A list of 200 items (A4's first half, for scale) | 34.6 MB | 75 KB | 140 components, 100 edits, 2.3 MB |

  A delta now costs a table or a quote what it costs a list: what is left is the walk over the block's lines, and for a
  quote the joining of its content.
- **bUnit:** 10 deltas in the last row of a 100-row table, or the last paragraph of a 100-paragraph quote: the 99 chips
  before it render 0 times (the baseline's constant). Before, the whole block was drawn again on every delta, every chip
  with it - the 200 and 65 components a delta of the harness above.
- **Verified:** the unit suite (33,102) and the AI E2E suite in both modes (625 each) pass; no demo page, API, script or
  piece changed, so the MCP and trimming suites were not run. New tests:
  - `BitAiIncrementalRegressionTests`: a long table (the delimiter row typed with its alignments, an escaped pipe, rows
    of fewer and more cells, a row without a leading pipe, a table in a list item) and a long quote (a heading the
    heading before the quote took, a task list, a fence with blank lines, a table, a nested quote, a lazy line, a quote
    after it) match a one-shot parse at every prefix, each with "\n" and "\r\n"; so do quotes holding a definition (the
    text before them citing it), a line with "\r\r\n", quotes inside a list item and after one another, lines that may
    yet become a list, a rule or a fence, and the nesting cut at `MaxNestingDepth`; 200 random documents of quotes and
    tables each way; the rows and the header the text has moved past are the same instances, and so are the blocks of
    a quote; the rows of a table inside a list item are built again.
  - `BitAiRenderGateTests`: the caret and the task ids follow the blocks of a streamed quote (a nested one included),
    and its markup is a one-shot view's; the finished rows' chips are not drawn again and the table is a one-shot
    view's; a kept row and a kept block of a quote draw a change of the view's classes and direction.
  - `AiRenderCountBaselineTests.Ai_StreamedLastRowOfATableAndParagraphOfAQuote` (table, quote).

  Eleven mutations, each failing a test: the quote's parser not handed the heading ids before it, parsing at the
  document's depth, used for a quote with text after it, kept for a content holding a definition, or for a line with
  "\r\r\n", or not used at all; the rows not taken again; the caret handed to every block of a quote; the task items of
  a quote's blocks not counted; a row's or a quote block's host not handed the view-wide version.
- **Open:** the WebAssembly long tasks; the frame clock (A7).

### 2026-12-20 - A7 frame clock implemented (working tree)

- **One timer for every component of a renderer.** `RequestRender()` gave each component a `BitAiRenderScheduler` of its
  own, so N components streaming at once - a reasoning part and the text, tool calls whose arguments stream side by
  side, an agent run and its steps, the steps' elapsed-time clocks - were N timers and N render batches every interval,
  each at its own phase. Now they all wait on one `BitAiFrameClock` (internal): one per service scope - a circuit, the
  browser app, a web view, a prerendered request, so one renderer - and interval. The first request of a quiet interval
  starts its timer; every request before it fires joins it; the tick draws them all on the dispatcher in the order they
  asked; what is asked for during a tick waits a whole interval from its end, so a component still draws at most once an
  interval and a slow renderer falls behind in renders, never in memory (the backpressure of the scheduler). The
  interval is still read per request, a clock per interval in force. `RenderNowAsync()` takes the component off the
  next tick and draws it at once; a disposed one is taken off. The public `BitAiRenderScheduler` is unchanged; the
  components no longer use it.
- **One `InvokeAsync` is not one render batch.** Found while building it (a probe on a bare renderer, deleted after):
  three `StateHasChanged` calls in one `InvokeAsync` are three batches, since a render asked for outside a batch is
  drawn there and then; asked for while a batch is being drawn, they join it (one batch). A component cannot reach its
  renderer or open a batch itself, so the tick asks the components one at a time, and each component that asks for
  renders calls `JoinFrame()` as its markup starts (the twelve that call `RequestRender()`: the agent run and step views,
  the artifact view, the chat, the message, the error view, the message actions, the message list, the part view, the
  prompt input, the reasoning view and the tool call view), which asks for the ones the tick has not drawn yet - so the
  first that draws carries the others in its batch. One that draws nothing (its `ShouldRender` says no) hands the turn
  on; one that did not call it would still be drawn, in a batch of its own. Each is drawn through its own `InvokeAsync`,
  which runs at once on its own dispatcher, so a component of another renderer in the same scope - none is known - would
  still be drawn right, only apart.
- **Before / after (a temporary harness, deleted after: a `BitAiChatMessage` under a bare renderer counting the batches it
  is handed, its parts appended to every 5 ms (a 16 ms sleep on Windows) for two seconds, the default 50 ms interval;
  three runs):**

  | Streaming at once | Batches in 2 s | Component renders |
  |---|---|---|
  | One text part (the browser scenario) | 28-29 → 27-28 | 140-145 → 135-140 |
  | A reasoning part, three tool calls and the text | 136-140 → 28-29 | 410-420 → 420-435 |

  On Blazor Server a batch is a message down the circuit, and in the browser a patch of the page and a pass of the
  scripts watching it. The browser scenario has one part streaming, so it would not show there; it was not run again.
- **Verified:** the unit suite (33,107) and the AI E2E suite in both modes (625 each) pass; no demo page, API, script or
  piece changed, so the MCP and trimming suites were not run. New tests:
  - `BitAiFrameClockTests` (a bare renderer counting batches, the five parts streaming): the parts asking together are
    drawn in one batch; a view asking three times before the tick draws once; a stream of ten intervals is drawn once an
    interval; a message taken off the page before its tick is not drawn, and nothing throws; the interval in force when
    a render is asked for is the one waited (an hour, then 10 ms).

  Six mutations: five fail a test - `JoinFrame` doing nothing, a component due twice in a tick, the requests of a tick's
  span not given a timer, one clock for every interval, the interval read once. The sixth, a disposed component neither
  taken off the clock nor skipped by it, survives: a render of a disposed component is dropped by the renderer, so both
  guards only spare the work.

### 2026-12-20 - The WebAssembly long tasks of the AI scenario located (no change yet)

- **Where they are.** `/perf/ai/60` in WebAssembly (Chromium, two runs alike, a temporary harness timing the long tasks
  against marks the page reached, deleted after): none while the answer streams; two as the turn starts, one as the code
  block closes, one as the turn ends.

  | When | Long task | What happens then (read off the timing, not profiled) |
  |---|---|---|
  | The click, before the question is on the screen | 130-133 ms | the question added; the session starts generating, which every finished message draws its actions from (A1) |
  | Right after | 75-77 ms | the reply added and started |
  | The code block closing, with the last text | 451-459 ms | the 300-line block highlighted and drawn as 3,300 token spans, the answer completed |
  | After the answer | 71-72 ms | the session stops generating: the finished messages again |

- **The code block's task, taken apart:** the same answer with a fence of no known language closes in 93-94 ms, so the
  highlighting is about 360 ms of it; the highlighter alone takes 34-45 ms over the 13.7 KB of code in the browser
  (2 ms on the server, a page button timing four runs). So about 320 ms is drawing the spans at once - building, diffing
  and applying some 10,000 frames - as the block stops streaming.
- **Ways out, not taken yet:** draw the code a line at a time behind hosts that draw a line once, and highlight it (a)
  in slices of lines after the block closes, a slice a frame, or (b) a line at a time while it streams, which changes
  what `BitAiCodeBlockView.Streaming` is documented to do ("holds the highlighting back until it is complete") and needs
  the core highlighter to scan from a line start. The turn's start and end come from the finished messages drawing
  their actions again for the generating state; drawing the actions alone would leave the messages out.

### 2026-12-20 - A long code block highlighted a slice at a time after it closes (working tree)

- **Way (a) of the entry above, as the maintainer chose.** A block that streamed into an interactive page and is longer
  than 1,500 characters is no longer highlighted and drawn whole the moment it closes. Its lines are drawn as they
  streamed, each behind a host of its own (`BitAiMarkdownBlockHost`, which draws it once), and highlighted over the
  frames after: the code tokenized in one render, then about 300 tokens' worth of lines in each, from the top. Each step
  is a render of its own on the frame clock (`RequestRender()`), and only the lines it highlights are drawn again; what
  every line reads beside its own text (the classes, the styles, the options) moves a version the hosts compare, so a
  change of it reaches every line. A shorter block, a block handed in whole and a prerendered page (no frames to come)
  are highlighted at once, as before. `Streaming` still holds the highlighting back until the block is complete; the
  class remarks say how a long block is then highlighted. No API change.
- **The drawn result is the same**, with one difference in markup: with the line numbers off, a token running over two
  lines (a block comment, a multi-line string) is drawn as a span on each line, as it already was with them on.
- **Before / after (`/perf/ai/60` in WebAssembly, Chromium; the long tasks timed against marks of the page by a
  temporary harness, deleted after, two runs each):**

  | When | Before | After |
  |---|---|---|
  | The click; the reply started | 130-133 ms; 75-77 ms | 130-131 ms; 75-78 ms |
  | The code block closing, with the last text | 451-459 ms | 109-112 ms (the block drawn as it streamed, a host a line) |
  | The turn's end | 71-72 ms | 110-111 ms: the turn's end and the tokenizing step, drawn by one tick of the frame clock |
  | The slices after it | - | none 50 ms or more; the block highlighted to its last line 0.9 s after it closed |

  `BitAiChatBrowserTests` (three runs): 428-434 ms of long tasks in four (52.5-53.3 ms per streamed second; 0.67-0.70 s
  at A7 step 1), 278-283 ms to the first token (262-264 then; 278-280 with the components back on a scheduler each, so
  not the frame clock: the tree has moved on since). Server: no long tasks, 15.0-15.2 frames/s, 70 KB/s.
- **Verified:** the unit suite (33,111) and the AI E2E suite in both modes (625 each) pass; no demo page, API, script or
  piece changed, so the MCP and trimming suites were not run. New tests in `BitAiCodeBlockViewTests`: a long block that
  streamed closes drawn as it streamed, is highlighted from the top (the first line before the last) and ends with the
  same text and the same text in each token class as a block handed in whole - the same markup with the line numbers on
  (both ways); a change of the line classes or of the line numbers reaches the lines already drawn; a long block handed
  in whole, or prerendered, is highlighted at once. Six mutations, each failing a test: never highlighting later, one
  slice for the whole block, no version for the lines, a token running on from the line before lost, a prerendered block
  sliced, a short block sliced.

### 2026-12-20 - A turn's start and end: the chat's options cascaded only when they change (working tree)

- **What the turn's two long tasks were.** Counted on a bare renderer (a temporary harness, deleted after: a chat of 60
  messages, a turn held open, the renders and edits of each component type): the chat renders as a turn starts and
  ends (its generating state, which the composer and the messages draw from), and the `CascadingValue<BitAiUiOptions>`
  around its content was handed its parameters with it. A cascading value that is not fixed tells every component
  reading it of a change each time, unless the value is of a type the framework knows to be immutable, which no class
  is - so every AI component in the chat had the options handed to it again, and each that draws on every pass did: at
  the turn's start 30 part views, 30 text part views, 30 streaming Markdown views, 30 message actions, 91 copy buttons
  and 186 buttons, nearly all of them drawing nothing new (the same again at its end). Made fixed for a run, the options
  cascade took them all to 1 and the buttons to 36; the services and the read-aloud cascades made no difference there.
- **`BitAiCascade<TValue>`** (internal, `Rendering/`): a cascading value that is handed its parameters only when the
  value is another instance, its content drawn by a component of its own inside it, which it draws again whenever it is
  handed its parameters with the same value - so the content renders as before, and the components reading the value
  hear of a new one only. The values cascaded through it are immutable or stand for their identity (`BitAiUiOptions`,
  `BitAiServices`, `BitAiReadAloud`). `BitAiChat` cascades all three through it (its markup now a template handed to a
  `Cascaded(...)` of its code-behind, since an internal component is no tag of a Razor file), and `BitAiOptionsProvider`
  its options, which a render of the page around it handed to every AI component in it the same way.
- **A message draws a turn starting or ending only where it draws from it** (`BitAiChatMessage.DrawsGenerating`): a user
  message (its edit), the newest message (its follow-ups), and one with an actions template or content of the app's,
  which may read anything. A reply the conversation has moved past no longer renders for it: the session's report is
  dropped, and its render gate leaves the state out of what it compares.
- **Before / after:**

  | | Before | After |
  |---|---|---|
  | Renders at the turn's start, bare renderer, 60 messages (both with the message change) | part views 30, copy buttons 91, buttons 186 | part views 1, copy buttons 1, buttons 36 (the 30 edits); messages 33 in both |
  | `Ai_StreamedTurnOverTwentyFinishedMessages`, the finished messages | 46-52 | 21 in every run (ceiling 60 → 24) |
  | `/perf/ai/60`, WebAssembly: the turn's start (before: the message change alone, which moved none of these) | 127-128 ms, then 77-78 ms | one task of 70 ms |
  | The code block closing and the turn's end | 104-121 ms and 81-111 ms | no long task, and 53 ms |
  | `BitAiChatBrowserTests`, WebAssembly (three runs) | 428-434 ms of long tasks in four (52.5-53.3 ms/s), 278-283 ms to the first token | 123-128 ms in two (15.5-16.0 ms/s), 164-166 ms to the first token |
  | The same, Server (two runs) | 15.0-15.2 frames/s, 70 KB/s, 148-149 ms | 14.7-15.1 frames/s, 68 KB/s, 148 ms |

  Against A7 step 1 (0.67-0.70 s of long tasks, 66-68 ms/s, 262-264 ms to the first token), with the code block's
  slices: a fifth of the long tasks, the first token 100 ms sooner.
- **Verified:** the unit suite (33,117; the BOM check run again once a harness left in the tree was deleted) and the AI E2E
  suite in both modes (625 each) pass; no demo page, API, script or piece changed, so the MCP and trimming suites were not
  run. New tests in `BitAiCascadeTests`: a turn draws none of the finished replies again (their parts, actions and copy
  buttons); a user message still takes its edit away and gives it back; an actions template is drawn again as a turn
  starts and ends, in a chat and on a reply drawn on its own; another options record reaches every component of the
  chat, whose content follows its parameters under the same options; an options provider hands its options down only
  when they are another record, and its content as it changes. Six mutations: five fail a test - the cascade drawn on
  every pass, its content not drawn under the same value, another value ignored, every message drawing the generating
  state, the user message's edit left out of it. The sixth, the actions template left out of what draws it, survives:
  a reply draws its template inside its actions, which render on their own as a turn starts (the message did not render
  - its ShouldRender was never asked), so the clause only backs that up.

### 2026-12-20 - X7.1 implemented (working tree)

- **A key the script reports tells it nothing.** In value mode `OnValue` stored the sequence of the value the script
  reported, and the sequence was part of `ScriptState`, so every key changed the state, moved the payload version, and the
  next render sent `update` with everything: every key of every layer, the dead keys, the strings. The value and its
  sequence are now part of the state only while the value is not the one the script last reported (a value set from
  code, one the parent held back) - which is when the script reads them (`setValue`).
- **The key table is sent only when it is another one.** An update carries the keys and the dead keys only when the
  keys' version moved since the script took a table (`_sentKeysVersion`); the script keeps the ones it holds otherwise
  (`update` takes a `BitVirtualKeyboardUpdate`, whose `keys` and `deadKeys` may be null). The layer names are still sent
  with every update: a few words, which follow the strings rather than the keys. The setup always carries the table.
- **Before / after (`BitInteractionsBrowserTests.BitVirtualKeyboard_20KeysInValueMode`, two runs each):**

  | | Before | After |
  |---|---|---|
  | Server: frames sent / received | 60 / 59 | 40 / 39 |
  | Server: bytes sent / received | 2.6 KB / 487 KB | 1.7 KB / 6.7 KB |
  | Server: elapsed | 930-948 ms | 930-933 ms |
  | WebAssembly: elapsed (no long tasks either way) | 1,452-1,500 ms | 1,297-1,372 ms |

  Left: a key still renders the keyboard once, from the bound value's parameter pass, with nothing to draw (40 frames are
  two a key); a gate of the keyboard's own would take it away.
- **Verified:** the unit suite (33,119) and the keyboard's E2E tests in both modes (25 each) pass; no export, `bit-trim`
  comment, demo page or API changed, so the trimming and MCP suites were not run. New tests: `BitVirtualKeyboardInteropTests`
  - five keys the script reports send it no update, and an update carries the keys and the dead keys only after another
  layout (not for an option, nor for a value set from code); `BitVirtualKeyboardE2ETests` - a value set from code and
  an option changed in one render, which the script takes without the table (it marks the option on its root), leave the
  keys typing on from the value set. Four mutations, each failing a test: the value always in the state, the keys sent
  with every update or never after the setup (unit), the script dropping its table for an update without one (five of
  the E2E tests).

### 2026-12-20 - X7.2 implemented (working tree)

- **The selection is reported once a frame, and only when it says something new.** `BitRichTextEditor.ts` sent the
  whole state (some 35 fields) to .NET on every `selectionchange` - every character typed, every arrow key, many a drag -
  and .NET rendered the editor and its toolbar for it, unconditionally, and raised `OnSelectionChange`. Now `reportState`
  asks for a frame, and the frame serializes the state and sends it only when it differs from the one sent last (the
  rectangle of the selection included, which the selection toolbar follows). A report asked for while the selection was
  in the editor is dropped when, by its frame, the selection has left it - into a panel opened for it, where a state read
  then says the selection is nowhere: found by the link panel's E2E test, whose Remove button went with the link that
  state did not see. The scroll handler's own frame is gone (`reportState` is the frame now).
- **The state is read with less work.** The seven marks are read off the selection's text once for them all
  (`BitRichTextEditorPendingMarks.activeOf` over the existing `BitRichTextEditorMarks.activeOf`, the marks pending at a
  caret first), and the four colors and fonts off one element with one `getComputedStyle` (`stylesAt`; `styleAt` reads
  through it): the selected text was walked about eleven times per report.
- **.NET renders for a new snapshot only.** `_OnSelectionChanged` renders and raises `OnSelectionChange` only when the
  snapshot is not `SameAs` the one it holds (every property compared; a test fails on one left out). `OnSelectionChange`
  is raised less often - only when the snapshot changes - which `BreakingChanges.md` (12.0.0) says, and its doc and the
  demo's row say.
- **A key a panel does not act on renders nothing.** Every key typed into a field of the link, image, media, table or
  find panel reached the field's keydown and the panel's, and each rendered the whole editor; now they call F1's
  `SkipEventRender()` for any key but the one they act on (Enter, a plain Escape). What a field binds still renders
  through its own event.
- **Left as it was:** the setup options are still built and compared per parameter pass - by value on purpose, since a
  sanitization policy or a shortcut map changed in place has to reach the script - and a parameter pass comes from the
  debounced content change, not from a key.
- **Before / after (a temporary scenario on `/perf/interactions/rich-text-editor`, deleted after: 20 characters typed 60
  ms apart, the caret moved 20 times and a selection extended 10 times, 30 ms apart; two runs each):**

  | Server | Before | After |
  |---|---|---|
  | 20 characters typed: frames / bytes sent | 45-46 / 14.7-15.4 KB | 5 / 1 KB |
  | Caret moved 20 times | 40 / 14.4 KB | 0 |
  | Selection extended 10 times | 20 / 7.2 KB | 0 |
  | `BitRichTextEditor_Type20` (typed at once) | 8 / 1.7 KB | 5 / 1 KB |

  WebAssembly had no long task either way; the gestures take the time their pauses take.
- **Verified:** the unit suite (33,124), the E2E tests of the editor, the block editor and the virtual keyboard in both
  modes (291 each) and the MCP suite (276, the demo's row of `OnSelectionChange` changed) pass; no export or `bit-trim`
  comment changed, so the trimming suite was not run. New tests: `BitRichTextEditorSelectionReportTests` - two snapshots
  are the same only when every property is (each set in turn), one the same as the last renders nothing and raises
  nothing while another does both, and a key the link, image or media panel does not act on renders nothing while a
  plain Escape still closes it; `BitRichTextEditorE2ETests.Events_ACaretMovingThroughTextFormattedAlike_ReportsNothing` - a
  caret moved through plain text neither calls .NET (counted on the reference the script calls) nor raises
  `OnSelectionChange`, a selection in bold does once, and the highlight of a marked word is read. Seven mutations, each
  failing a test: the script sending a snapshot equal to the last, reporting after the selection left the editor (the
  link test), leaving the pending marks out, not reading the background (E2E); .NET never taking two as the same,
  leaving a property out of the comparison, rendering for a panel's keys (unit).

### 2026-12-20 - F5.1 implemented (working tree)

- **A built-in icon's classes are read off a table.** `BitIconInfo.From(icon, name)?.GetCssClasses()` made an instance and
  interpolated a string on every call; the internal `BitIconInfo.GetCss(icon, name)` gives the same classes, the icon's
  own when it names a glyph, else those of the built-in glyph of the name from a static `ConcurrentDictionary` (capped at
  2,048 names; past it, a name put together from data, the classes are made as before). The 63 chained sites use it: the
  date picker (19), the date range picker (19), the calendar (14), the dropdown (8) and the menu button (3).
- **An instance keeps its classes.** `GetCssClasses()` keeps what it made until `Name`, `BaseClass` or `Prefix` is set
  (the properties now have fields behind them, the type staying public and mutable).
- **Beyond the plan's list:** the leaf components that called `From(...)` for nothing but the classes and whether there
  are any - Button, ActionButton, ToggleButton (its icon of the state and its check mark), Link, Badge, Tag (its icon,
  secondary, selected and dismiss icons), Message - take them from `GetCss` (null exactly where `From` is null).
- **Left:** the item helpers (`GetIcon(item)`) of Nav, MenuButton, Dropdown, Breadcrumb, ButtonGroup, ChoiceGroup and
  Timeline still hand each item an instance; their items render far less often since R2.
- **Before / after (a temporary Release harness, deleted after: the bytes and time of a parent re-render with a new
  `Styles` object, the mean of 200, two runs):**

  | | Before | After |
  |---|---|---|
  | `BitCalendar` | 38.3 KB, 136-139 us | 36.5 KB, 111-134 us |
  | `BitDatePicker`, closed | 41.1 KB | 38.6 KB |
  | `BitDateRangePicker`, closed | 44.3 KB | 41.8 KB |
  | 20 `BitButton`s with an `IconName` | 15.0 KB | 12.6 KB |
  | A closed `BitDropdown` of 20 items | 6.3 KB | 5.3 KB |

  With the cache alone (before the leaf components took `GetCss`), the 20 buttons allocated 15.1 KB: the instance
  `From` makes each render is a field larger and still made.
- **Verified:** the unit suite (33,134) passes; the E2E tests of the components changed and of every class the filter
  matched (2,413 each mode) pass but three, in both modes - `BitBadgeE2ETests.BaseParameters_...` (it expects an id on a
  badge with no `Id`, which #15783 took away), `BitHeaderE2ETests.CssVariables_DisabledTranslucentAndSkipLinkVariables`
  and `BitMessageBoxE2ETests.Prompt_Multiline_...` - which fail the same on a clean checkout of `e1d44412a4` (a
  temporary worktree, removed after), so not this change. No API, demo page or script changed, so the MCP and
  trimming suites were not run. New tests in `BitIconInfoTests`: `GetCss` gives what `From(...)?.GetCssClasses()` gives
  for an instance, a name, both, neither, an empty instance and a ligature set; a built-in name's classes are the same
  string again; an instance's classes follow `Name`, `Prefix` and `BaseClass` as they are set. Four mutations, each
  failing a test: `Name` keeping the old classes, the built-in classes misspelled, no table, an empty instance winning
  over a name.

### 2026-12-20 - F4 implemented (working tree)

- **A property of an item type is read through invokers made once.** `ObjectExtensions` caches, per `(Type, name)` and
  misses included, the `PropertyInfo` with a `MethodInvoker` of its getter and of its setter (`PropertyInfo.GetValue` /
  `SetValue` where one cannot be made), and per `(target, source)` type the `op_Implicit` invoker, misses included - the
  lookup ran uncached on every read of a value of another type. `GetValueFromProperty` works out the target type of `T`
  once per `T`.
- **A `NameSelectors` pair reads through a typed getter.** The internal `BitNameSelectorPair.GetValue(item, default)`
  replaces `item.GetValueFromProperty(NameSelectors.X.Name, default)` at all 200 call sites (Nav, NavBar, ButtonGroup,
  MenuButton, ChoiceGroup, Dropdown, Timeline, Breadcrumb, ListBox, Stepper, Extras' AccordionList). It keeps a
  `Func<TItem, TProp?>` made by `CreateDelegate` off the property's getter for the type of item last read - from a static
  cache per item type, pair type and name, so a `NameSelectors` written inline in markup finds it made - and reads by
  reflection, which converts, where none can be made: a property of another type than the pair's (a `bool` behind a
  `bool?` pair, an icon name behind a `BitIconInfo?` one), a static one, one declared on a subclass of `TItem`, a struct
  item. No `Expression.Compile`. Ten sites of Nav and NavBar whose pair is nullable and whose default is not added
  `?? <default>`, which the reflective read gave implicitly. `BitItemPropertyReadersContractTests` counts `.GetValue(`
  of a `NameSelectors` member or `selector` as a read by name.
- **Before / after:**

  | | Before | After |
  |---|---|---|
  | One read, `string` (micro, CoreCLR Release, median of 9 x 1,000,000) | 80-84 ns, 0 B | 3.3-3.4 ns, 0 B (the reflective read alone: 30-72 ns) |
  | One read, `bool` | 32 ns, 24 B | 3.3-3.4 ns, 0 B |
  | BitNav, 200 items of an app's type, first render (CoreCLR Release, bare renderer, mean of 40, three rounds) | 4.56-5.57 ms, 1,622 KB | 4.05-5.32 ms, 1,624 KB |
  | the same, re-render (`NameSelectors` kept) | 3.48-4.20 ms, 826 KB | 3.24-3.34 ms, 826 KB |
  | the same, WebAssembly interpreter (Chromium, median of 10) | first render 96.8 ms, re-render 70.9 ms | 87.6 ms, 67.4 ms |
  | the same, Server | 25.5 ms, 13.9 ms | 25.8 ms, 14.2 ms (noise) |
  | BitButtonGroup / BitChoiceGroup, 20 items, first render | 204-249 us / 204-226 us | 207-236 us / 201-230 us |

  The allocations do not move: a string read allocated nothing before either, and the bytes of an item render are its
  render tree, not its reads. What the change buys is CPU, ~9% of a long custom-item nav's first render on the
  interpreter. The micro-benchmark has the pair's rows now (`MicroBenchmarks.cs`, README).
- **Trimming:** ILLink reads a suppression on a method's lambda by the warning the lambda raises. The cached
  `op_Implicit` lookup reads its type off a tuple field (IL2080), not a parameter (IL2070), and the build's analyzer
  says nothing either way, so the first trimming run failed every trimmed publish with `IL2080` as an error. The
  suppression names IL2080 now, as the property lookup's always did.
- **Verified:** the unit suite (33,143) passes. The E2E tests of every component changed (Nav, NavBar, ButtonGroup,
  MenuButton, ChoiceGroup, Dropdown, Timeline, Breadcrumb, ListBox, Stepper, AccordionList; 1,479 each mode) pass on
  Server and WebAssembly. The trimming suite passes (59, then the six whose publish had failed on IL2080, again after the
  fix), but its two Native AOT tests, which fail here with "vswhere.exe not found" (the machine, as before). No demo page or
  API changed, so MCP was not run. New tests in `BitItemPropertyReaderTests` (9): a pair reads a property of its own type
  through a typed getter (string, bool, object), returns the default for a null value, a missing property or a null item,
  converts a property of another type as the reflective read does (and makes no typed getter for it), reads each type of
  item by its own property (a subclass hiding the property, read after the base type), follows a name changed after its
  first read, reads a struct item, a read-only property and a static one; the reflective read converts through an
  implicit operator on every read; the write sets a writable property and leaves a read-only or missing one alone;
  `HasProperty`. Nine mutations: seven fail a test (the pair not checking the type of item, not checking the name,
  returning a null value instead of the default, never making a typed getter; no `op_Implicit` cached; a read-only
  property written; misses not cached). Two survive harmlessly: without the property-type and static checks,
  `CreateDelegate` throws and the catch falls back to the reflective read (or, for a `string` property behind an
  `object` pair, binds covariantly and returns the same value).

### 2026-12-20 - R3.1, R3.2, R3.4, R3.5 implemented (working tree)

- **One helper for every closed popup.** The internal `BitPopupContent` (`Components/BitPopupContent.cs`) decides whether a
  popup's content is in the markup: while it is open (or always shown, as a standalone picker's is), and for a second
  from the first render that sees it closed - a responsive panel's exit transition, and a parent render on the close
  that comes before the script has hidden it - then gone with the first render after that. Its `RenderAsync`, awaited
  by each component's `ToggleCallout` before an opening, renders the content if the last render left it out and
  completes in `OnAfterRenderAsync`, so the callout is shown and placed around its content on every way of opening.
- **R3.1 DatePicker, R3.2 DateRangePicker:** the callout's group (grids, time pickers, presets, actions) is left out;
  the callout, the dialog and the header and footer templates stay.
- **R3.5 TimePicker:** the time inputs and the actions. **CircularTimePicker:** the toolbar, the numbers and hand of the
  dial and the actions; the dial element stays, empty, since `BitCircularTimePicker.ts` binds its pointer, key and wheel
  listeners to it on the first render, and it points at no number (`aria-activedescendant`) while empty.
- **R3.4 MenuButton:** the items of the Items API (with their submenus); the Options and ChildContent APIs keep their
  content, whose options register themselves from it.
- **Behaviour change** in `BreakingChanges.md` (12.0.0): a script, a test or an `@ref` reading the content of a closed
  picker or menu finds nothing. About 300 unit tests read a closed one's content and now open it first (`IsOpen`, or
  `open:` on their helpers, with a wide `getBodyWidth` where the opening fits the panes to the viewport); the prerender
  tests of DatePicker and DateRangePicker run closed and open; four E2E tests open each picker before reading its days.
- **Before / after (a temporary Release harness, deleted after: the first render's markup, and a parent re-render with
  a changed `Class`, the mean of 200, two runs; "components" is what the batch updated):**

  | | Markup before | Markup after | Re-render before | Re-render after |
  |---|---|---|---|---|
  | `BitDatePicker`, closed | 14.4 KB, 95 elements, 53 buttons | 1.0 KB, 9 elements | 37.9 KB, 167-196 us | 1.6 KB, 16 us |
  | `BitDatePicker`, `ShowTimePicker` | 13.6 KB | 1.0 KB | 33.0 KB, 128-132 us | 1.6 KB, 16-17 us |
  | `BitDateRangePicker`, closed | 15.9 KB, 94 elements | 0.9 KB | 40.9 KB, 150-153 us | 1.3 KB, 14 us |
  | `BitTimePicker`, closed | 3.1 KB, 23 elements | 1.0 KB | 4.5 KB, 23 us | 1.9 KB, 14 us |
  | `BitCircularTimePicker`, closed | 7.2 KB, 44 elements | 1.3 KB | 27.5 KB, 44-49 us | 1.6 KB, 13 us |
  | `BitMenuButton`, 20 items (5 with 4 children), closed | 16.6 KB, 163 elements | 0.9 KB | 67.4 KB, 258-263 us, 42 components | 1.6 KB, 13 us, 2 components |

  The opening, from the click to the callout shown with its content (Chromium, the E2E host, the median of 8 first
  openings; "before" emulated by drawing the content always and not waiting for the render):

  | | Before | After |
  |---|---|---|
  | `BitDatePicker`, Server | 10.7 ms | 9.9 ms |
  | `BitMenuButton`, Server | 15.9 ms | 16.4 ms |
  | `BitDatePicker`, WebAssembly | 506.9 ms | 133.3 ms |
  | `BitMenuButton`, WebAssembly | 51.9 ms | 57.1 ms |

  On Server the opening waits one round trip more (the render is acknowledged before the toggle is sent), which
  localhost does not show; on WebAssembly the menu's opening renders its items first and costs ~5 ms more. The date
  picker page re-renders its many other pickers on the click, which no longer rebuild their grids.
- **Verified:** the unit suite (33,158) passes. The E2E tests of the components changed and of those built on them
  (DatePicker, DateRangePicker, TimePicker, CircularTimePicker, MenuButton, ContextMenu, AiForm; 630 each mode) pass on
  Server and WebAssembly. No API, demo page or script changed, so the MCP and trimming suites were not run. New tests in
  `BitClosedPopupContentTests` (13): each component leaves its content out while closed and keeps its popup (and the
  circular picker its empty dial); a standalone picker and a menu of options keep theirs; an opening shows the callout
  only once the content is in (read inside the toggle call); a closed picker keeps its days through the close, drops
  them with a render after the grace and brings them back before showing again. `DatePicker_ParentRerenderOverAClosedDatePicker`
  is lowered to 0 day cells and 0 grid buttons. Twelve mutations, each failing a test: no wait, always drawn, no grace,
  never dropped, each component's toggle without the wait, the date picker without `AfterRender`, the dial's
  `aria-activedescendant` kept, a menu of options dropped while closed.

### 2026-12-20 - X1.2, X1.5, X1.1, X1.4 implemented (working tree)

- **X1.4 decided with the maintainer:** the BitDropdown rule (gate on the reference and count, a refresh for an edit
  in place) holds for BitDataGrid too.
- **X1.2 Cell and row handlers.** A cell binds click with `OnCellClick`, contextmenu with `OnCellContextMenu`, dblclick
  with `OnCellDoubleClick` or the Cell edit mode, and focusin and keydown with cell navigation - keydown also on the
  cells of the row being edited, whose Escape cancels the edit. A row binds keydown only as the keyboard toggle of its
  detail, and drop only while rows can be reordered. Each callback is made once per cell or row, and one left unbound is
  a default `EventCallback`, which writes no attribute.
- **X1.5 Search and filter boxes.** `DebouncedSearchAsync` and `OnFilterInputAsync` call F1's `SkipEventRender` in each
  part: the box shows what was typed already, and `SearchAsync` / `SetFilterAsync` render the grid when the term or
  the filter applies. Three keys typed in a burst render the grid twice (the refresh and its announcement) instead of
  five times.
- **X1.1 Rows and cells.** The grid keeps `RowsRenderVersion`, worked out as it renders: it moves when a record of
  everything rows and cells read of the grid changes (data view and count, a data version `RefreshAsync` and a
  committed edit move, the pending new row, visible columns and slots, the columns' version, the frozen offsets,
  `Disabled`, `Strings`, the row and cell class/style parts by value, the settings, the cell callbacks' presence, the
  edit under way, the sticky offsets, the cultures), and on a parameter pass while a template or selector draws part
  of a row (`RowClass`, `RowStyle`, `DetailTemplate`, `IsRowSelectionDisabled`, `RowHeightSelector`, a column's
  `Template`, `EditTemplate`, `CellClassSelector`, `CellStyleSelector`, `ColSpan`, `ValueText`). A row renders when the
  version moved or its own state did (selected, edited and the edit's state, detail and tree node, data and aria
  index, its tab stop, a focus request for it), its item compared by reference; a cell likewise (place, span, class,
  style, tooltip, edit, tab index, a focus request, the tree toggle of a first cell). The state is noted as the markup
  is drawn: `ShouldRender` is asked when a render is queued, so a row that queued its own render after an event and
  drew after the grid moved on would otherwise render once more for nothing - the mutation checks found it. The
  per-column precomputed class and style strings were not done.
- **X1.4 Client pipeline.** A client grid works its view out again when the `Items` reference or count changes, or a
  `ClientViewInputs` member (`Pageable`, `KeyField`, the tree's selectors and providers, the initial expansion and
  collapse, `Sortable`, `Filterable`, `Groupable`, `MultiSort`, `AllowUnsorted`, the cultures; delegates compared as
  `Equals` does); a sequence that is no collection is worked out again every time, as before. `Items` and
  `RefreshAsync` say so in their XML docs and on the demo page; `BreakingChanges.md` (12.0.0) has the entry. The
  per-item search-text cache was not done.
- **Before / after (a temporary Release harness, deleted after: a grid of 100 rows x 8 Field columns, not paged or
  virtualized; a parent re-render with a changed `Class`, the mean of 50, two runs):**

  | | Before | After X1.2 | After X1.1 + X1.4 |
  |---|---|---|---|
  | Handlers in the markup (defaults / cell navigation / `OnCellClick`) | 4,440 / 4,440 / 4,440 | 240 / 1,840 / 1,040 | same |
  | Parent re-render | 1,386 KB, 3.4-4.0 ms, 903 components | 1,156 KB, 3.4-3.9 ms, 903 | 37.5 KB, 0.24-0.25 ms, 3 |
  | Selection click, bound two-way (bUnit) | 100 rows, 800 cells | | 1 row, 0 cells |
  | Arrow key, cell navigation (bUnit) | 100 rows, 801 cells | | 2 rows, 2 cells |

  In the browser (Chromium, a 200 x 8 grid with a select column and cell navigation, the median of 24; "before" is
  `HEAD`'s grid):

  | | Server before | Server after | WebAssembly before | WebAssembly after |
  |---|---|---|---|---|
  | Parent re-render (.NET) | 14.1 ms | 10.4 ms | 213.6 ms | 10.3 ms |
  | Selection click, to the row shown selected | 32.5 ms | 31.7 ms | 216.4 ms | 15.3 ms |
  | Arrow key, to the next cell focused | 27.5 ms | 10.5 ms | 220.2 ms | 14.1 ms |

  The phase 0 browser rows (above): a 10k-row parent re-render no longer works the view out (Server 12.1-13.1 ms
  against 14.2; WebAssembly 20.6 / 44.1 ms and no long task against 24 / 57 ms and 56 ms of them; that page's
  `RowClass` renders its visible rows on every pass, by rule); typing 10 characters receives 16 frames and 53 KB
  instead of 51 and 153 KB; a selection click 5.8 KB instead of 9.8 KB.
- **Verified:** the unit suite (33,174) passes; the DataGrid E2E tests (212 each mode) pass on Server and WebAssembly;
  MCP (276) passes after the demo's `Items` and `RefreshAsync` rows changed. Tests changed: the two row-keyboard tests
  assert the row binds no keydown; the negative-debounce filter test renders before reading the box; the six in-place
  tests refresh after the change (`RenderAndRefresh`, two renamed "...OnRefresh"); the enum resource test switches the
  UI culture as an app would; `DataGrid_SelectionClickInAGridOfAThousandRows` is lowered to 1 row and 0 cells. New:
  `CellsAndRowsBindNoHandlerTheyHaveNothingToDoWith`, `ACellBindsTheHandlersOfWhatUsesThem` (5 rows),
  `TheCellsOfTheRowBeingEditedBindTheEscapeThatCancelsIt`, `ARowBindsTheDropOnlyWhileTheRowsCanBeReordered`, the two
  typing tests (renders counted), `AnItemEditedInPlaceShowsOnRefreshNotOnAParentRender`,
  `AnItemAddedToTheSameListShowsOnTheNextParentRender`, `AParentRenderWithTheSameItemsSortsNothingAndRendersNoRow`,
  `ATemplateColumnFollowsThePageOnAParentRender`, `AnArrowKeyRendersOnlyTheRowsAndCellsTheFocusMovesBetween`,
  `AServerGridsCellsFollowTheCultureOnAParentRender`. Mutations: the event-render skips removed (the typing tests
  fail: 5 renders instead of 2); of fifteen on X1.1 and X1.4, ten fail a test (always moving the version, a pass with
  a template not moving it, no culture, no data version on refresh, no edit-state version, the count ignored, the
  view always worked out, no tab stop, a row without its selection, a cell without its tab index). Five survive,
  covered by other inputs: a cell's editing flag and edit state (an edit opened or moved changes the grid-wide record;
  the built-in editor renders itself on each key), the focus request of a row and of a cell (every refocus I found
  comes with an edit or data change), the row's item reference (a refreshed item moves the data version).

### 2026-12-20 - J3.1 implemented (working tree)

- **A screen query sets up again only for what changed.** `BitMediaQuery.OnAfterRenderAsync` called
  `MediaQuery.setup` after every render of a `ScreenQuery`, with the breakpoints dictionary built and serialized each
  time, so that breakpoints changed elsewhere were picked up. It now calls it again for another query, element,
  cascaded `BitTheme` (by reference) or breakpoints (`SameBreakpoints`, by value: a theme re-valued in place counts);
  a custom `Query` is sent no breakpoints, which it never read.
- **The script watches the one case the render covered.** `BitMediaQuery.ts` already re-resolved its screen queries for
  a theme applied or switched on the document, the theme event and a stylesheet loaded. A scope around a query whose
  `bit-theme` attribute is switched in place, with no render of the query, is now watched as well: a second
  `MutationObserver` of that one attribute (`attributeFilter`) across the document, alive with the first.
- **Before / after (bUnit, 20 `BitMediaQuery` with `ScreenQuery="Md"` on a page; `HEAD`'s component for before):**

  | | Before | After |
  |---|---|---|
  | `MediaQuery.setup` calls on the first render | 20 | 20 |
  | ... over 10 page re-renders that change nothing | 200 | 0 |

- **Verified:** the unit suite (33,176) passes; the MediaQuery and theme E2E tests (277 each mode, 33 of them
  MediaQuery's) pass on Server and WebAssembly. Tests changed: `BitMediaQueryShouldRepeatJsSetupForScreenQueryOnRerender`
  becomes `...ShouldNotRepeatJsSetupForScreenQueryOnARerenderThatChangesNothing` (1 setup over three renders), and two
  comments that said "on every render" now say "for another element". New: `BitMediaQueryShouldSetUpAgainOnlyForBreakpointsThatChanged`,
  `BitMediaQueryShouldNotSetUpACustomQueryAgainForTheBreakpoints`, and the E2E
  `Breakpoints_AScopeSwitchedInPlaceReResolvesTheQueryInside` (a `[bit-theme]` scope re-valuing `--bit-bp-md`, switched
  on and off from the page's script). Mutations: setup on every render again, the breakpoints not compared, the
  scope observer left out - each fails a test. The script's exports and `bit-trim` comments did not change, so the
  trimming suite was not run (its contract tests in the unit suite pass).

### 2026-12-20 - J2 for Modal, Panel and Dialog implemented (working tree)

- **One call to open a surface, one to close it.** `Scripts/Utils.Surfaces.ts` (a piece of its own) adds
  `Utils.openSurface` and `Utils.closeSurface`, positional arguments only: the steps the components made one round trip
  each - `watchEscape` or `setupSurfaceEscape`, `storeFocus` (with its scope), `setupFocusTrap`, `lockScroll`,
  `forwardScroll`, the overflow taken (`lockScroll` without compensation, its offset returned), `focusFirstElement` (with
  a selector and a fallback); on close `unwatchEscape` or `disposeSurfaceEscape`, `disposeFocusTrap`, `unlockScroll`,
  `stopForwardScroll`, the overflow given back, `restoreFocus`. The functions stay, and the components still call them
  one by one for a change made while a surface is open. Drag stays a call of its own: it is opt-in, and naming DragDrop
  from the new piece would keep its 9.6 KB in every app that opens a surface. The wrappers are
  `BitUtilsOpenSurface<T>` (its reference annotated as `BitUtilsWatchEscape`'s, so a trimmed app keeps the callbacks)
  and `BitUtilsCloseSurface`.
- **Modal, Panel, Dialog** decide each step as their helpers did, record it as taken before the call, and make the one
  call: a close overtaking an open (or the reverse) takes back exactly what was taken, and the script runs each call whole
  in the order they arrive. An absolutely positioned surface keeps its render for the offset ahead of its focus (Modal,
  Panel) or of its trap and focus (Dialog), as calls of their own after it; a Dialog's own auto-focus button is focused
  from .NET after the call.
- **A behaviour the round trips used to keep.** A close made inside a keydown - Enter answered in a MessageBox prompt,
  which WebAssembly handles synchronously within the keydown - now handed the focus back to the Prompt button before the
  press was over, and the keypress of the same press clicked it: a second prompt opened (found by the MessageBox E2E tests
  on WebAssembly; the container log showed the first Modal closing and a new one opening). `closeSurface` hands the focus
  back a task later when it runs during a keyboard event.
- **Tests.** About 380 references to the separate calls kept working through `SurfaceSteps`
  (`Tests/.../Components/Surfaces/SurfaceSteps.cs`), which expands a recorded `openSurface` / `closeSurface` into the
  steps the script takes, with the arguments the separate calls had (it mirrors `Utils.Surfaces.ts`), and a
  `VerifyInvoke` over them; the Modal, Panel and Dialog test files read `SurfaceSteps.Of(Context.JSInterop)` where they
  read `Context.JSInterop.Invocations`. The stubs of the offset moved from `lockScroll` to `openSurface`. Two Dialog
  tests that parked on one step of an open or a close now park on its one call, and assert the order the calls were made
  in, which bUnit's `Invocations` does not keep across identifiers (it enumerates them grouped). New:
  `BitModalShouldOpenAndCloseInOneCallEach`, `BitPanelShouldOpenAndCloseInOneCallEach`,
  `BitDialogShouldOpenAndCloseInOneCallEach`.
- **Before / after (Chromium, `BitInteractionsBrowserTests.BitModal_OpenAndClose`, two runs each; "before" is `HEAD`'s
  `BitModal.razor.cs` measured alongside):**

  | | Server before | Server after | WebAssembly before | WebAssembly after |
  |---|---|---|---|---|
  | Open: frames sent / received | 11 / 12 | 7 / 8 | - | - |
  | Open: bytes received | 4.9 KB | 4.6 KB | - | - |
  | Close: frames sent / received | 12 / 11-12 | 9 / 8-9 | - | - |
  | Time to focus | 69-88 ms | 60-106 ms | 87-88 ms | 85-86 ms |

  Four round trips fewer on the open and three on the close, which localhost does not show as time; on a network each is
  one round-trip time.
- **Verified:** the unit suite (33,179) passes. The E2E tests of the surfaces (Modal, MessageBox, Dialog, Panel and
  NavPanel, the Escape and drawer tests; 948 each mode) pass on Server and WebAssembly but
  `Prompt_Multiline_KeepsEnterForNewLinesAndAnswersOnCtrlEnter`, which fails the same on `HEAD`. The browser tests the
  plan names (`BitModalBrowserTests`, `BitNestedSurfaceEscapeBrowserTests`, `BitTeardownBrowserTests`, the Escape-claim
  ones; 308 each mode) pass. The trimming suite passes (65; lazy scripts included) but its two Native AOT tests
  ("vswhere.exe not found", the machine). Mutations: a Modal without its trap, its restore unscoped or its focus; a Panel
  storing focus unscoped or not holding the page; a Dialog watching rather than setting up its Escape, not stopping after
  an overtaken close, or losing its focus fallback - each fails a test (1-16); the keyboard-event deferral was found by
  the E2E failure it fixes.
- **Left of J2:** the callout's open and close in one call each, and the Panel's first-render setup (transition end,
  Escape guard, swipes) deferred to its first open.

### 2026-12-21 - J2 finished: the callout in one call each way, the Panel's setup deferred (working tree)

- **One call to open a BitCallout, one to close it.** `Scripts/Callouts.Surface.ts` (a piece of its own, so the apps
  whose callouts are only a Dropdown's or a DropMenu's keep none of it) adds `Callouts.open` and `Callouts.close`. The
  open takes the steps that were each a round trip - `Callouts.setupKeyboard` (the focus origin first), `Callouts.toggle`,
  `Utils.lockScroll` of a modal one, `Utils.focusFirstElement` of the content or `Utils.focusClickedTrigger` of the
  anchor a click left unfocused, `Utils.syncAriaPopup` - and answers whether an origin was stored and whether the
  relationship landed on the trigger (bits 1 and 2). The close reads `Utils.containsActiveElement` before it hides
  anything, then `Callouts.disposeKeyboard` (the origin forgotten unless it is handed back to), `Utils.unlockScroll`, the
  toggle, the hand-back (`Utils.restoreFocus`, else the anchor's first element) and `Utils.syncAriaPopup`. The toggle's
  arguments come last, spread: `BitCalloutToggleArgs` (`CalloutsJsRuntimeExtensions`) puts them together for the toggle
  itself and for both calls, and the contract test pins the order of all three against the script.
- **BitCallout** decides each step as its helpers did and records it as taken before the call (`ShowCallout`,
  `HideCallout`); the separate `FocusCalloutIfNeeded`, `DisposeKeyboard`, `ReturnFocus`, `RestoreFocusOrigin`,
  `FocusAnchor` and `CalloutContainsFocus` are gone. An open that waits for a render (a lazy content) says it is open in
  its own call instead of one ahead of it, and its click still focuses the trigger at once. A callout another one takes
  over from releases what it held in one close call without the toggle. What stays separate: the changes made while it
  is open (trap, tab-out, lock), the move to a point, the aria sync of a render that only changes the kind of popup, and
  the teardown on dispose.
- **Three moments moved** (in `BreakingChanges.md`): the clicked trigger is focused before `OnToggle` / `OnOpen` rather
  than after them, whether the focus is the callout's to hand back is read after `OnToggle` / `OnDismiss` rather than
  before them, and a close made inside a key press hands the focus back once the press is over (as `Utils.closeSurface`
  does) - without it, an Enter that a field of the callout closes it on reopened it on WebAssembly through the keypress
  on the trigger (the new E2E test fails that way with the deferral taken out).
- **Tests.** `CalloutSteps` (`Tests/.../Components/Surfaces/Callout/CalloutSteps.cs`) expands a recorded open or close
  into the steps the script takes, as `SurfaceSteps` does, and the callout test files read it where they read
  `Context.JSInterop.Invocations`; it does not expand what the browser decides (whether the focus was inside), so the six
  tests of the hand-back now pin what .NET still decides - that the close hands the focus back, and to which anchor - and
  the E2E tests pin the rest. New: `BitCalloutShouldOpenAndCloseInOneCallEach`,
  `...ShouldFocusTheClickedTriggerInTheCallThatOpensIt`, `...ShouldNotFocusATriggerWhenNothingClickedIt`,
  `...ShouldSayItIsOpenInTheCallThatOpensItAfterARender`, `...ShouldReleaseWhatItHeldInOneCallWhenAnotherCalloutTakesOver`,
  `...ShouldReleaseNothingWhenItHeldNothingAsAnotherCalloutTakesOver`, `...ShouldTakeBackWhatAnOpenStillOnItsWayTookWhenItCloses`,
  `...ShouldRememberTheFocusOriginAnewEveryTimeItOpens`, `...ShouldNotNameAnAnchorToHandTheFocusToWithoutOneOfItsOwn`, the
  contract test `CalloutsOpenAndCloseShouldTakeTheirArgumentsInTheOrderTheBridgeSendsThem`, and the E2E
  `Binding_AnEnterThatClosesTheCalloutFromAFieldInside_HandsTheFocusBackWithoutReopeningIt` (and the Done button of
  `Binding_TwoWay_...` now checks the focus is back on the trigger).
- **Before / after (Chromium, Server, `/regression/callout-keyboard-handover?case=callout`, a temporary probe: a click on
  the anchor, then Escape, three times per run, two runs each; "before" is `HEAD`):**

  | | Before | After |
  |---|---|---|
  | Open: frames sent / received | 9-11 / 7-11 | 6-8 / 5-8 |
  | Open: bytes received | 1.5-1.6 KB | 1.2-1.4 KB |
  | Close: frames sent / received | 12-13 / 11-13 | 6-8 / 6-8 |
  | Click to the trigger saying it is expanded (and, trapped, the focus inside) | 11-19 ms | 14-18 ms |

  Three round trips fewer on the open, four to six on the close; localhost does not show them as time.
- **The Panel sets up nothing until it first opens.** It used to make three calls as it first rendered - `setupTransitionEnd`,
  `setupEscapeGuard`, `Swipes.setup` (a second `DotNetObjectReference` and ten listeners) - and three more as it was
  disposed, open or never opened. Now its first opening sets up the transition end and the Escape guard inside the
  `Utils.openSurface` call it makes anyway (two optional trailing arguments, set up ahead of the focus so the first press
  inside finds the guard; `SurfaceSteps` expands them), registers the swipe in one call after it, and a disposed panel
  takes back only what it set up. The swipe's re-registration on a change of its geometry waits for that first opening
  too. Safe for the guard and the swipe, as a closed panel is inert and off the screen. One exception: a panel whose
  consumer listens to `OnTransitionEnd` still sets the transition end up as it first renders - set up by the open call it
  would arrive a round trip after the render that starts the slide, and on a link slower than the slide the first
  `OnTransitionEnd(true)` would be lost. The C# wrapper `BitUtilsSetupEscapeGuard` went with its last caller.
- **Tests.** The 17 tests that waited for the setup on a closed panel now open it (two cascade tests too, one of which
  passed only because nothing was set up any more); the transition-end test pins the listened-to exception. New:
  `BitPanelShouldSetUpNothingUntilItFirstOpens` (closed, and through a change of the swipe's geometry; the setup on the
  first opening, none on the second, the swipe following its geometry from then on),
  `BitPanelShouldTearDownNothingWhenItNeverOpened`, `BitPanelShouldTearDownWhatItSetUpWhenItOpened`. The E2E
  `SwipeTrigger_ChangedTwiceInARow_LeavesTheGestureRegisteredOnce` changed the trigger twice on a closed panel and counted
  its registrations there; it now does so on the open panel, which is where the overlapping re-registrations it guards
  against happen.
- **Before / after (Chromium, Server, a temporary page of ten panels - one bound and opened, nine left closed - mounted,
  opened, closed with Escape, opened again, unmounted; three times per run, two runs; "before" is this change with the
  first-render setup put back):**

  | | Before | After |
  |---|---|---|
  | Mount ten closed panels: frames sent / received | 23-31 / 23-31 | 2 / 2 |
  | First open of one: frames sent / received | 7 / 7 | 8 / 8 |
  | Second open | 7 / 6-7 | 7 / 6-7 |
  | Unmount the ten | 43-51 / 44-50 | 9-16 / 9-16 |

  Three calls fewer per panel that is rendered, and three more per one that is disposed, for one call more on a panel's
  first opening (its swipe).
- **Verified:** the unit suite (33,190) passes. The E2E tests of the surfaces (`E2E.Surfaces` - Callout, Panel, Modal,
  Dialog, Tooltip and the rest - with MessageBox, NavPanel, the Escape, drawer, PopConfirm and ContextMenu tests; 1,173
  each mode) pass on Server and WebAssembly but two that fail the same on `HEAD`: `Prompt_Multiline_...` (as before) and
  `Prerender_TheServerHtml_ContainsTheTooltipAndTheRelationship`, whose regex wants the Tooltip's `id` before its
  `aria-describedby`, which its unchanged markup writes the other way round. The browser tests the plan names with the
  callout's (`BitCalloutKeyboard*`, `BitModalBrowserTests`, `BitNestedSurfaceEscapeBrowserTests`, `BitTeardown*`, the
  Escape-claim ones, `BitStickyTriggerCallouts*`, `BitDirResolved*`; 411 each mode) pass. The trimming suite passes (65;
  lazy scripts included) but its two Native AOT tests ("vswhere.exe not found", the machine). Mutations: eight of
  BitCallout (a hold not recorded before the call, the origin not forgotten on close, the deferred open's aria synced on
  its own, no trigger focused on a click, no anchor named for the hand-back, a release that never releases, the aria not
  recorded as said, the trigger's answer dropped) and nine of BitPanel (the swipe's geometry followed while closed, no
  swipe on the first opening, the setup made on every opening, a teardown of what was never set up, no guard, no
  transition end, the transition end set up on first render for every panel or never, or again on the opening) each fail a
  test (1-23); the callout's key-press deferral taken out fails the new E2E test on WebAssembly.
- **J2 is done.** MCP not run: no demo page or public API changed.

### 2026-12-21 - X6.5.1, X6.4.1, X5.6 and X7.3 implemented (working tree)

- **X6.5.1: the CodeEditor measures wrapped lines once.** `measure` (`BitCodeEditor.ts`) read a line's height and wrote
  its number's in one loop, so each read after a write laid the page out again - once per line, on every edit and resize
  while wrapping. It now reads every height, then writes the numbers whose height differs. The CSS grid gutter the plan
  offered as the other way was not needed.
- **X6.4.1: the BlockEditor's blocks render behind a gate.** `_BitBlockEditorBlocksGate` holds the blocks and renders them
  only when the key the editor gives it moves: the document, a host's text written again (`_revsVersion`), the selected
  blocks, the block menu on them, the dragged block, the parameters the blocks read (`Disabled`, `ReadOnly`, `Placeholder`,
  `Classes`, `Styles`, `Strings`, the types) and a count of the parameters passes but the echo of a typed report - an echo
  that counts all the same while an app's type has a view, which may read what the page changed for the report. Typing
  makes a new document per report, and the blocks drawn (and counted) for the one before stand for it, since the script
  holds the text (`SetText`); the blocks are counted once per document rather than on every render. So the echo of a
  report through a bound page, the toolbar over a selection, a panel's field, the slash filter and an announcement draw no
  block. The gate is opened from C#: written as a tag in the markup, an internal component written in C# is taken for an
  HTML element by the Razor compiler - which is what `_BitResourceTimelineRenderGate` is today: its rows sit in a
  `<_bitresourcetimelinerendergate>` element and nothing is gated (found here, left as it is: not this item's). The echo
  still renders the editor's chrome: skipping it needs the pass's parameters, which the generated `SetParametersAsync`
  keeps (a `SetParametersAsync` of the component's own turns the generator off, and the parameters are never set). Not
  done: a gate per block; a structural edit draws them all, as "block X of N" changes with it anyway.
- **X5.6: the MarkdownViewer renders only when what it draws from changes.** `ShouldRender` compares the document, the
  wiring of its task boxes, the address its in-page links are written against, its id, class and style strings, `Dir`,
  `AriaLabel`, `TabIndex` and a copy of the splatted attributes with what the last render drew from; a new source or
  pipeline parses a new document, and `Inline` is in the class. A viewer with a template renders on every pass (a
  template is a new delegate each time and may read the page), and `OnParsed`, which may rewrite the tree after an await,
  moves a version the key reads. `BreakingChanges.md` (12.0.0) says that a tree changed in place elsewhere shows with the
  next of those changes. Not done: the append path - every change still parses and draws the whole source.
- **X7.3: the MarkdownEditor.** Its preview is gated by X5.6; the word and character counts are kept by the text they were
  counted in (read twice per render before, each enumerating every rune); the script config is built and compared once
  per parameters pass and pushed after the render that follows, rather than built and stringified after every render;
  the text area's focus and blur, and a key the find or replace box does not act on, render nothing (F1's
  `SkipEventRender`). Not done: sending deltas or a default `ChangeDebounceTime` - open question 7 of PLAN.md.
- **Before / after.** Temporary scenarios, deleted after: a wrapped 500-line editor on the E2E host's
  `/e2e/code-editor-large` (kept, with its tests) timed around `measure`; `block-editor` and `markdown-editor` parts of
  `/perf/interactions`, with the time from each script call into .NET to its answer (render included) summed per method.
  Chromium, two runs each; "before" is `HEAD` for the component.

  | CodeEditor, 500 wrapped lines | Before | After |
  |---|---|---|
  | A resize rewrapping every line (9rem / 24rem): `measure` | 76 ms | 3.5 ms |
  | A keystroke that rewraps nothing: `measure` | ~1 ms | ~1 ms |

  | BlockEditor, 300 paragraphs, bound | Before | After |
  |---|---|---|
  | Six typed reports (21 keys, words): Server, received | 139 KB | 0.9 KB |
  | the same: Server, the reports' time | 33 ms | 19 ms |
  | the same: WebAssembly, the reports' time | 281 ms | 33 ms |
  | A mouse selection's report (the toolbar): Server, received | 52.8 KB | 7 KB |
  | the same: WebAssembly | 52 ms | 9.7 ms |

  | MarkdownEditor, 300 lines, Split, bound | Before | After |
  |---|---|---|
  | 20 caret moves (one report): WebAssembly | 20 ms | 2.5 ms |
  | 10 keys in the find box: WebAssembly, the events' time | 680 ms | 115-156 ms |
  | the same: Server, received / frames | 42 KB / 36-38 | 22 KB / 23-27 |
  | 21 typed reports: WebAssembly / Server | 2.59 s / 1.57 s | 2.36 s / 1.55 s |

  The typed reports of the MarkdownEditor are what is left: the preview parses and draws all 300 lines again for each,
  some 110 ms of the WebAssembly interpreter - the append path of X5.6.
- **Tests.**
  - `BitCodeEditorLargeFileE2ETests`: `FiveHundredWrappedLines_ResizedNarrowAndBack_KeepEachNumberAsTallAsItsLine_WithinAFrame`
    (the median `measure` of ten resizes under 16 ms, every number as tall as its line at both widths) and
    `AWrappedLineGrowingAsItIsTyped_TakesItsNumberWithIt`, on a new "500 wrapped lines" section of the page.
  - `BitBlockEditorRenderGateTests` (13): a typed report handed back through a bound page and a selection report draw no
    block; an edit of the blocks draws them with the text typed before (its revision unmoved); the block menu closing on
    its selection takes the expanded state off the handle; the page's own render draws them; a report draws an app's view
    again; and each parameter the page changes as it takes a report reaches the blocks (seven rows).
  - `BitMarkdownViewerRenderTests` (17): a page rendering with the same parameters draws nothing; each input draws once
    (twelve rows); a template draws on every pass, and one taken away leaves the viewer's own link; a tree `OnParsed`
    rewrites after an await is drawn; a new address redraws the in-page links.
  - `BitMarkdownEditorRenderTests` (3): focus and blur tell the page and draw nothing; a key the find panel does not act on
    draws nothing while a plain Escape closes it; the counts follow every change of the text.
  - Mutations, each failing a test: CodeEditor 2 (the old interleaved loop, the write never made); BlockEditor 15 (the
    typing carry, the echo bumping and never bumping, the view rule, the menu, the selection, the drag, each of the seven
    parameters, the gate always rendering); MarkdownViewer 15 (each part of the key, the attribute count and values, both
    versions, `ShouldRender` always true); MarkdownEditor 8 (focus, blur, the find and replace keys, both counts gone stale,
    the config never and always pushed). Survived: the BlockEditor's `_revsVersion`, kept as a guard - no path moves a
    revision without a new document.
- **Verified:** the unit suite (33,223) passes. The E2E tests of the CodeEditor (95 per mode) and of the BlockEditor,
  MarkdownEditor and MarkdownViewer (256 per mode, the BlockEditor's 92 among them) pass in Server and WebAssembly but
  for one, `BitMarkdownViewerE2ETests.Base_IdHtmlAttributesAndTabIndex_ReachTheRoot`, which fails at `HEAD` as well: it
  expects a viewer given no id to render one of its own, which the 11.2.0 change of #15783 took away. No demo page or
  public API changed, so the MCP suite was not run; no script export or `bit-trim` comment changed, so the trimming suite
  was not run. Row 12 of PLAN.md's priorities is done but for X5.6's append path and X7.3's deltas.

### 2026-12-21 - X2.1, X2.2, X2.3, X3.1 and X3.2 implemented (working tree)

- **X2.1: the Chart builds its scene only when what it is drawn from changes.** `OnParametersSet` built the whole scene -
  layout, scales, every element - on every parameters pass, the one its own `OnElementHover` and `OnZoomChange` cause
  included. It now keeps what the last scene was built from (`TakeInputs`): the `Config`, `Data`, `Options`, `Type` and
  `Strings` references and, of the data, the labels, the dataset list, each dataset with its `Hidden`, and each of its
  value lists, with their counts. A pass handing all of it back builds nothing; a change in place needs `Refresh()`, as
  its documentation already said - in `BreakingChanges.md` (12.0.0).
- **X2.2 in part.** `BitChartSvgPrimitive` draws again only for another node (`ShouldRender` on the reference). The
  handlers of every element and hit band are made once per scene (`EnsureHandlers`): a lambda written in the markup is a
  new delegate on every render, which the renderer takes for a new handler, so every hover re-registered all of them and
  sent them to the browser - the bulk of the 90 MB of the baseline's 60 hovers. An event sent to a handler a render had
  just replaced was lost, too: a sweep now reports more hovers (117 over the 60 markers, against 99), each far cheaper.
  The legend's enter, leave, focus and blur render only when the highlight changes (F1). Not done: the hover overlay and
  tooltip as a child component, and the hit-test in JS - a hover still renders the chart's markup, its thousands of
  element wrappers diffed to nothing (about 845 ms of the WebAssembly interpreter on 10k points).
- **X2.3 in part.** `BitChart.ts` sums the wheel's notches, the pinch's scale and the pan's moves and sends them once a
  frame, one call in flight: the notches through a new `OnWheelZoomSteps` (the factor raised to their number; the old
  `OnWheelZoom` stays, one notch, for whoever calls it). The drag box is drawn by the script on a rect the chart renders
  hidden for it (`.bit-cht-drg`, in the view box's coordinates), with no call per move; `OnDragMove` stays for whoever
  calls it. A zoom still rebuilds the scene: on WebAssembly, where that holds the main thread for about 2.6 s on 10k
  points, Playwright's wheel waits for each notch to be handled, so none arrives within the same frame and the ten
  notches take the time they took.
- **X3.1: the FullCalendar's week and day slots.** The slots heard `mouseenter` on every pass of the pointer and rendered
  the whole view for each, to change nothing outside a range selection; they now hear it only while a range is being
  picked, and so do the grid's own `mouseleave` and `mouseup`, which end one. A callback with neither a receiver nor a
  delegate is left out of the markup, where a null delegate is not: the first try bound a null one, and the sweep still
  sent 42 frames - then 121 once the grid's exit, crossed by the forced hovers under the sticky header, was what
  rendered. Each slot's seven handlers are made once (`SlotHandlersOf`, made again only for a column showing another
  day), and the slots' top and height are written once per render. The per-slot labels and `DescribeBackground` are
  left: with the hover gone they are paid on real renders only. Two tests fired `mouseenter` where no range had started;
  they now check that nothing listens there.
- **X3.2: the month's cells.** Every render of the month concatenated, sorted and positioned all the events, and each of
  its 42 cells went through all of them for its own. The month view now works its cells' events out once per change of
  its lists (new ones on every change of the calendar's state), month and settings (`CellEventsOf`), through the new
  `BitFullCalendarHelpers.GetMonthCellEventsByDay` - each event put into the days it shows on, each day's list what
  `GetMonthCellEvents` answers for it - and hands each cell its own (`_BitFcDayCell.CellEvents`; without it a cell still
  finds its own). `CalculateMonthEventPositions` leaves the events off the grid's days out before its sort; they took a
  row in no cell.
- **Before / after.** Chromium, two runs each, "before" the working tree without these changes. The Chart's numbers come
  from a temporary probe (deleted after) that lets the chart settle before it is timed: the existing tests start right
  after the first render, while the chart's first size report rebuilds the scene at its measured width, which their
  "parent re-render" counts both before and after (2.58 MB after, against 5.46 MB).

  | Chart, a line of 10k points (OnElementHover, X zoom) | Before | After |
  |---|---|---|
  | The page rendering again, same data: Server, received | 2.9 MB | 0.9 KB |
  | the same: WebAssembly | 5.0 s | 0.87 s |
  | 20 marker hovers: Server, received | 26-32 MB | 88 KB |
  | the same: WebAssembly | 92.6 s | 16.9 s |
  | 10 wheel notches (the existing test): Server, received / elapsed | 21.5 MB / 2.9 s | 6.3 MB / 1.2 s |
  | the same: WebAssembly | 26 s | 26.7 s |

  | FullCalendar, 5k events | Before | After |
  |---|---|---|
  | Week view, the pointer over 48 slots: Server, received | 86 frames / 4.78 MB | 0 |
  | the same: WebAssembly, long tasks | 5.4 s | 0 |
  | Month view, first render: server / WebAssembly | 197 ms / 1.49 s | 143 ms / 0.69 s |
  | Next month: server / WebAssembly | 84 ms / 2.27 s | 38-43 ms / 0.80 s |

- **Tests.**
  - `BitChartRenderTests` (13): a page rendering with the same inputs builds no scene (no primitive draws again); new
    data, a point added, other options, another type, a dataset hidden and other labels build it (six rows); a value
    changed in place shows once `Refresh` is called; the elements' handlers keep their ids from one render to the next; a
    primitive draws again only for another node; a legend changing nothing renders nothing, and one highlighting renders
    as the highlight changes; the wheel's notches summed zoom as far as the notches one by one.
  - `BitChartE2ETests`: `Zoom_WheelNotchesWithinAFrame_ZoomOnceByThemAll` (three notches in one task: one zoom, one
    `OnZoomChange`, 0.85 cubed of the span), and `Zoom_DragZoom_ZoomsToTheBoxDrawn` now reads the box the script draws -
    shown over the span the pointer crossed while dragging, hidden after.
  - `BitFullCalendarRenderTests` (7): a slot hears the pointer enter only while a range is picked, and the grid its exit
    (week and day); the slots keep their handlers from one render to the next (week and day); the cells' events worked
    out at once are what each cell finds for itself, on every day of a grid, at three capacities, with events across the
    month's ends, of no length, ending at midnight, ending before they start, crowding a day and far from the grid; events
    far from the grid take no row and move no other, and one starting long before it keeps its row; the month follows a
    change of how many rows a cell shows.
  - Mutations, each failing a test: Chart 13 (11 in .NET: every part of the inputs, the rebuild always made, the handlers
    made per render, the primitive always drawing, both legend skips, the notches not raised to their number; 2 in the
    script: a call per notch, no box drawn - E2E); FullCalendar 9 (the enter and the exit always heard, the week's and the
    day's handlers made per render, the day's enter always heard, a backwards event's end left out of its days, the days
    before the grid not clipped, the layout dropping events that start before the grid, the month's cells never worked
    out again). Survived: the month's capacity in the key of its cells, kept as a guard - a change of the settings makes
    the calendar build new lists, which the key reads already.
- **Docs.** `Refresh()`'s documentation and the demo page's row of it say what draws again on its own (another object,
  list or count) and what needs the call (a value, a color or an option changed in place).
- **Verified:** the unit suite (33,243), the E2E tests of the Chart and the FullCalendar (260 per mode) in Server and
  WebAssembly, and the MCP suite (276, the demo's row of `Refresh` changed) pass. No script export or `bit-trim` comment
  changed, so the trimming suite was not run. Row 13 of PLAN.md's priorities is done but for the Chart's hover overlay
  and hit-test in JS (X2.2) and the zoom's rebuild (X2.3).

### 2026-12-21 - S1.1, S1.3, S1.4, S1.8, S1.10 implemented; S1.2, S1.5, S2.1 measured and left (working tree)

- **The loops move by transform and translate.** Each looped by animating an inset, a size or a background position -
  laid out or painted on every frame for as long as something loads, on the main thread Blazor is busy on then. Now:
  - **S1.1, the progress sweep** (`BitProgress.scss`) sits at its start edge and moves by `translate`, from -203% to 303%
    of its own width (-67% to 100% of the track, the sweep being 33% of it); the vertical one likewise down the track.
    A translate is physical, so a right-to-left bar runs mirrored keyframes (`bit-prb-rtl-animation`), set by a rule
    reaching the sweep through child combinators as the segment mask's does, never on a vertical or disabled bar - a
    direction variable would have been one more private variable to reset.
  - **S1.3, the moving stripes** are a `::before` one stripe wider than the bar, translated back by one stripe a cycle;
    the bar isolates it under its readout and clips it to its corners. It is placed physically, as the background it
    replaces moved.
  - **S1.4, the loading bars** (`BitBarsLoading.scss`) keep the box of their tallest frame and scale to half about its
    center - where both ends of the old keyframes had it.
  - **S1.8, the calendar's loading sweep** moves by `translate` from -100% to 250% of its own width (-40% to 100% of
    the bar), mirrored right to left (`bit-bfc-loading-rtl`).
  - **S1.10, the grid placeholder's shimmer** is a band of its own (`::after`, the middle of the old gradient, 152% of
    the bar) crossing a plain bar from two bar widths before it to its end, as the background did; under reduced motion
    the band is hidden, leaving the plain bar the still background showed.
- **Not done, each a decision of what the reader sees:**
  - **S1.2, the progress fill.** The readout of a bar set to show its percentage inside rides inside the fill, so a
    scaled fill scales the text, and the fill's width is its inline style, which an app's `Styles.Bar` reaches. A
    transition runs only as the value changes.
  - **S1.5, the ripple.** A scaled ring scales its stroke - thin as it appears, at its brightest, thick as it fades -
    and a constant stroke needs an SVG ring with a non-scaling stroke: a change of markup, which the compositor does not
    animate either. It still lays out and paints every frame (120 / 352 in two seconds).
  - **S2.1, the NavBar's drawer queries.** Grouping them by the six screen ranges, with the five gaps of a fraction of a
    pixel between them for the queries covering both sides, left 11 blocks of the drawer for 22 - the queries each
    block lists were right - but took the chunk from 72,478 to only 71,543 bytes (5,656 to 5,326 gzip): with no nesting
    in the compiled CSS, each of the drawer's nine rules repeats the whole `:where()` list of the queries covering its
    range, up to eleven of them. What the plan counted on needs the markup to name the ranges a query covers instead
    of the query (a class per range and per gap), about 20 KB: a change of the classes on every prerendered navbar's
    root and of the unit tests reading them, left to the maintainer. The Sass was put back, the chunk byte for byte
    what it was.
- **Before / after (a temporary E2E page and probe, deleted after - the page kept as `/e2e/css-animations`; Chromium,
  Server, a trace of two seconds per part through the DevTools protocol, two runs alike):**

  | Two seconds of | Before: Layout / Paint / UpdateLayoutTree | After |
  |---|---|---|
  | Progress sweep, left to right / right to left | 121 / 242 / 121; 121 / 365 / 121 | 0 / 0 / 0 |
  | Progress sweep, vertical | 121 / 0 / 121 | 0 / 0 / 0 |
  | Progress moving stripes | 0 / 240 / 120 | 0 / 0 / 0 |
  | Bars loading | 80 / 239 / 121 | 0 / 0 / 0 |
  | Ripple loading (not changed) | 120 / 352 / 120 | 120 / 349-352 / 120 |
  | Calendar loading sweep, left to right / right to left | 121 / 242 / 121; 120 / 240 / 120 | 0 / 0 / 0 |
  | Grid placeholder shimmer | 0 / 242 / 121 | 0 / 0 / 0 |

- **Tests.** `CssAnimationsE2ETests` (9) on the new `/e2e/css-animations`: every keyframe of the page's loops sets
  transform, translate, scale, rotate or opacity alone; and, each animation paused at the start and the end of its
  cycle, the progress sweep runs from two thirds of the track before its start to its end (both directions) and the
  vertical one from two thirds above to its bottom, the bars shrink to half about their centers, the calendar's sweep
  runs from its own width before the start to the end (both directions), the shimmer crosses from two widths before the
  bar to its end, and the stripes move back by one stripe on a layer one stripe wider than the bar. Mutations, each
  failing a test: each of the four stylesheets put back as it was, either right-to-left rule removed, the vertical
  keyframes at -200% / 300% and the horizontal at -200% (a third, not 33%, of the track).
- **Tests that read the old mechanism.** `BitProgressStylesheetTests.BitProgressHorizontalSweepShouldMoveAlongTheLogicalAxisOnly`
  pinned the inset (a translate being physical) and is now
  `BitProgressHorizontalSweepShouldMoveByTranslateAndBeMirroredRightToLeft`: the keyframes, their mirror and the rule
  that runs it, never on a vertical or disabled bar. Four E2E tests read the old properties: the sweep's `left` and the
  stripes' `background-position-x` (`BitProgressE2ETests`), now its drawn box and the stripe layer's translate; the
  skeleton's own animation (`BitDataGridDataE2ETests`, the shimmer and the reduced-motion test), now its band's, which
  reduced motion hides and ForceAnimation keeps.
- **Verified:** the unit suite (33,243) and the E2E tests of the Progress, the loadings, the DataGrid, the FullCalendar,
  the host's pages and the new animations (622 per mode) pass in Server and WebAssembly. No demo page or API changed,
  so the MCP suite was not run; no stylesheet's `bit-trim` comment and no script changed, so the trimming suite was not
  run. Row 14 of PLAN.md's priorities is done but for S1.2, S1.5 and S2.1, each left to the maintainer above.

### 2026-12-21 - Quick wins: J4.2, the Pivot's `@key`, S1.13 and X3.5 (working tree)

- **J4.2: a call given a timeout is cancelled when it passes.** The `TimeSpan` overloads of `FastInvokeVoid` and
  `FastInvoke<T>` returned the call's task from inside the `using` of their `CancellationTokenSource`, which was disposed
  - its timer with it - before the call ended: the timeout never fired, while the token handed on still turned the
  runtime's own default timeout off, so on Server or Hybrid such a call could wait forever. They now await the call
  inside the `using`, as the framework's own extensions do. The documentation always said what they now do, so no entry
  in `BreakingChanges.md`. `IJSRuntimeFastExtensionsTests` (3), over a runtime that answers only by being cancelled:
  both overloads are cancelled at 50 ms, and an infinite timeout leaves the call waiting; against the code at `HEAD` the
  first two are still waiting at ten seconds.
- **The Pivot's kept panels belong to their tabs.** A `KeepMounted` or `MountAll` panel was rendered by position, so a
  tab going away before it, or a reorder, handed its content - and the state the components in it held - to another
  tab's panel. The panels are keyed by their tab now. Found on the way: an unselected tab going away did not render the
  pivot, so its panel stayed in the page, hidden and its content alive, until something else rendered it; it now renders
  when the tab had a panel. `BitPivotTests.BitPivotKeepMountedShouldKeepWhatAPanelHoldsWithItsTabWhenATabBeforeItGoes`
  (a count kept in each panel, `BitPivotKeepMountedTest.razor` and `BitPivotPanelCounter`); without the key, or without
  the render, it fails.
- **S1.13: the footer declares no `will-change`.** A permanent `will-change: transform` kept a compositor layer for the
  footer and made it the containing block of every fixed element inside it - a NavBar's drawer and overlay confined to
  its box - which the header's stylesheet already says, and avoids. The slide composites once it starts.
  `BitFooterStylesheetTests.BitFooterShouldDeclareNoWillChange`, which fails on the stylesheet at `HEAD`.
- **X3.5: the FullCalendar's drag handlers.** The month cell bound `dragover` to an empty method - a round trip and a
  render of the cell about every 50 ms of any drag over it; it keeps `@ondragover:preventDefault` alone. The timeline
  views' cells (day, week, month) hear `dragenter` only while one of the calendar's events is dragged, as their handlers
  already returned at once otherwise: another app's drag, or a file, rendered the whole timeline for every cell it
  crossed. A drag of an event renders the views as it starts, so its cells are heard from then on; on Server the first
  `dragenter`, sent while that render is on its way, is not, so the drop preview shows from the next cell entered (the
  drop itself is always bound). `_BitFcDroppableArea`, used nowhere, is left: a public type, whose removal is an API
  break. 20 `dragover` events dispatched over a month cell (a temporary probe on `/perf/full-calendar`, deleted after;
  the existing drag test's synthesized drag fires too few to show it): 40 frames sent and 38 received (7.6 KB) over
  Server before, none after; no long task on WebAssembly either way. Tests: `BitFullCalendarRenderTests` - a month cell
  binds no `dragover` and does bind the drop, and a timeline cell (day, week, month) hears no `dragenter` until an event
  is dragged, then every one does; `BitFullCalendarTimelineMonthViewTests` - the drag test checks the cells listen during
  the drag and not after, and the drop-without-a-drag test that nothing listens (it fired a `dragenter` there).
- **Mutations, each failing a test:** the Pivot without its key, without its render (2); each timeline view binding
  `dragenter` always, the month cell's `dragover` put back (4); the J4.2 and S1.13 tests against `HEAD` (3).
- **Verified:** the unit suite (33,252) and the E2E tests of the Pivot, the Footer and the FullCalendar (313 per mode) pass
  in Server and WebAssembly. No demo page, public API or script changed, so neither the MCP nor the trimming suite was
  run. Quick wins left: R5.1, R5.12, F5.4, the Slider marks cache, MenuButton's `ShowCheckColumn`, R1.19-R1.22.

### 2026-12-21 - Quick wins: R5.1, R5.12, F5.4, the Slider's marks, the MenuButton's check column, R1.19-R1.22 (working tree)

| Measured (bUnit; a temporary probe for the Slider, MenuButton and debouncer, deleted after) | Before | After |
|---|---|---|
| Nav: a navigation that leaves the selection where it was | 1 render | 0 |
| ColorPicker inputs-mode switch / Pivot arrow key / ButtonGroup arrow key / Chart legend click, the app's callback yielding | 3 / 7 / 12 / 3 renders | 2 / 5 / 9 / 2 |
| A burst of 1,000 debounced calls (and 1,000 throttled ones through the rate limiter) | 1,997 cancellations thrown | 0 |
| Slider of 100 steps, labelled marks: a parent render | 207 formatter calls | 4 |
| MenuButton of 50 items, one checkable: a parent render | 2,600 checkable reads | 100 |
| A click of a plain link, a button of no handler, a non-clickable image; the load of an avatar nothing waits on | 1 dispatch and 1 render each | none (no handler bound) |

- **R5.1: the Nav renders on a navigation only when its selection moves.** `OnLocationChanged` called `StateHasChanged`
  after `SetSelectedItemByCurrentUrl`, which already renders when the selection changes; nothing else the nav draws
  reads the address. `BitNavTests.BitNavShouldRenderNothingForANavigationThatLeavesTheSelectionWhereItWas`.
- **R5.12: no render after the app's callback.** The Pivot's arrow key and menu keys, the ButtonGroup's arrow key, the
  ColorPicker's inputs-mode switch, the FileInput's remove button and the Chart's legend click each called
  `StateHasChanged` at their end, right before the render the event makes as it completes; none of these components turns
  that render off. `BitTrailingRenderTests` (3) and `BitChartRenderTests.ALegendClickShouldNotRenderAgainAfterItsCallback`
  pin the counts with a callback that yields; the FileInput's remove needs files selected through its script, so it is
  covered by the same change, not by a test of its own.
- **F5.4: the debouncer and the throttler throw nothing.** A superseded or reset wait ends through
  `ConfigureAwaitOptions.SuppressThrowing` (the context kept, so the function still runs where the call was made); the
  debouncer makes a token source only for a run and a `Cancel` with nothing pending does nothing, the throttler makes one
  only after a `Reset`; `BitInputRateLimiter` passes its state to an internal `Do<TState>` through static lambdas instead
  of a closure per keystroke. `BitRateLimitTests` (2 more), counting the cancellations thrown by the test's own work.
- **C1: the Slider's marks follow what they are drawn from.** The marks, their values, each mark's place (now built with
  them) and the value labels' width went on every parameter set. They go when a key of the scale and its formatting
  changes, or the marks handed in do - taken once per parameter set and compared field by field, so a mark edited in
  place and handed back in the same list still shows, with no behaviour change. `BitSliderMarksCacheTests` (10).
- **C2: the MenuButton reads its check column once.** The menu's render reads it once for its items instead of once per
  item; the options keep it until an option gains or loses its mark, or comes or goes. Found on the way, and fixed: an
  option made checkable (or given a `RadioGroup`) through its parameters, or a checkable one joining or leaving the top
  level, did not render its siblings - their own parameters had not changed - so they kept the column they had until
  something else rendered them; the old code fails the same tests. `BitMenuButtonCheckColumnTests` (4,
  `BitMenuButtonCheckColumnTest.razor`).
- **R1.19-R1.22: events bound only where answered.** The Image's click and keys while clickable; the Link's click with an
  `OnClick`, an in-page href, `PreventDefault`, `StopPropagation` or in a subclass; the Button's and ActionButton's with
  an `OnClick`, `AutoLoading`, `StopPropagation` or a suppressed default (and the ActionButton in a subclass); the
  Persona's load with `ShowInitialsUntilImageLoads` or `OnImageLoad`. Blazor applies `preventDefault` and
  `stopPropagation` only while a handler for the event is bound in the page, which is why those keep one beyond the
  plan's conditions; the Persona's two explicit renders were duplicates of the event's own. `BitHandlerBindingTests`;
  the tests that clicked a disabled image or link, or a plain link, now check it has no handler, and the two Persona load
  tests give it an `OnImageLoad`. In `BreakingChanges.md` for bUnit tests clicking such an element.
- **Mutations, each failing a test:** each trailing render put back, the Nav's included (5); each throwing wait put back
  (2); the Slider resetting always, comparing marks by reference, without `Vertical` or `MarkStep` in its key (4); the
  MenuButton without its hoist, without its sibling render, with a stale cache, without the join render, without the
  leave render (5); the Image and the Link and Persona binding always, the Link without its subclass or `PreventDefault`
  condition, the Button without its suppressed default, the ActionButton without its subclass condition (7).
- **Verified:** the unit suite (33,302) passes. The E2E tests of the touched components - Nav, Pivot, ButtonGroup,
  ColorPicker, FileInput, Chart, Slider, MenuButton, Image, Link, Button, ActionButton, Persona, TextField, SearchBox,
  the Dropdown's search (1,343 per mode) - pass in Server and WebAssembly but for 11 of `BitColorPickerE2ETests`, the same
  11 in both: they read the picker's root `id` to find its parts (`[id='-alpha']`), which a picker given no `Id` has not
  rendered since #15783 (fb63cfcffe, in `HEAD`); this change touches nothing of that. No demo page, public API or script
  changed, so neither the MCP nor the trimming suite was run. The quick wins are done; the MenuButton's items 1, 3 and 4
  stay open with C2.

### 2026-12-21 - C2 MenuButton finished: the current rows, the per-row icon and name; R2.4's dictionaries (working tree)

| Measured (bUnit, an open menu of 10 x 10 x 5 items, the leaves matching the URL; a temporary probe, deleted after) | Before | After |
|---|---|---|
| A parent render: current-URL checks (`IsCurrent`) | 1,600 | 610 (one per item) |
| A parent render: allocated, the whole render | 4,647 KB | 4,263 KB |
| A parent render: time (Debug, noisy) | 13.3 ms | 11.4-13.5 ms |
| 48 items of an app's own type, a parent render: `Match` reads through the name selectors | 225 | 84 |

The walk alone, measured by turning it off, was about 195 KB and 2-3 ms of each render; the rest of the saving is the
dictionaries.

- **Item 1: one walk finds the current rows.** Every submenu row walked everything below it through nested `yield`
  iterators on each render, and every leaf matched itself again; the submenus are rendered (hidden) whenever the menu is,
  so a menu of three levels asked each leaf three times. Now one depth-first walk with the way down in a list keeps the
  current items and the rows above them in two reference sets, and each row asks them (`IsCurrentRow`). It walks again on
  the next row's question after a navigation, a render of the menu (which reads its items again, so an item edited in
  place shows), an option given parameters (as it joins, too), and a nested option leaving its submenu, whose row
  stays. One difference: a row rendering alone (its submenu opening) after an item was edited in place, with no render of
  the menu since, reads the walk of the menu's last render; it read the item itself before. The next render of the menu
  catches it up, as it already did for every other row, and for `HasSubmenus`.
- **Item 3: the per-row name and glyph.** `GetCheckIconCss` takes the radio group the row has already read (the glyph's
  classes were cached by F5.1); the name of a row with a description is the text and the secondary text put together
  directly, not through an array, a `Where` and a join, and the text is read once for the name and the label.
- **R2.4, the dictionaries.** The row's pointer and key handlers (`onmouseenter`, `onkeydown`, `onmouseleave`) were three
  new dictionaries and callbacks per row per render in a menu with a submenu; each is made once per row now. The per-row
  render gate and the positional keys stay open.
- **Item 4** is R2.4, F5.2 and F5.3 (R3.4 and F4 are done).
- **Tests:** `BitMenuButtonCurrentRowTests` (5, `BitMenuButtonCurrentRowTest.razor`): every row on the way down three
  levels, and following a navigation; the reads per render; an item edited in place, marked on the menu's next render; a
  submenu marked while an option of the app's own component is in it, and no more once it leaves; a submenu row rendering
  on its own after an option was pointed at the current page.
- **Mutations, each failing a test:** no clear on the menu's render, on an option's parameters, on a nested option
  leaving, or on a navigation (4); the walk never kept (1); the two sets swapped (1); the name's parts swapped (1); the
  key handler left off a submenu row (1). Three clears beside `_hasMatches` survived theirs and were taken out: the
  render, the options' own parameters and the leaving cover them, and a top-level option leaving takes its row with it.
  The clear on a nested option joining went the same way: its first parameter set follows the registration.
- **Verified:** the unit suite (33,307) passes. The E2E tests of the MenuButton and the NavPanel (226 per mode) pass in
  Server and WebAssembly. No demo page, public API or script changed (the methods touched are internal), so neither the
  MCP nor the trimming suite was run.

### 2026-12-21 - F5.2 and F5.3: the attribute lists joined without LINQ, the bools and enums written without lowering (working tree)

| Measured (the component allocation benchmark, Release, 1,000 instances x 15 samples; the rebuild pass, a parent render with a new `Class` and `Style`; bytes per instance, the same in two alternated runs of each build) | Before | After |
|---|---:|---:|
| BitButton | 4,083 | 3,995 |
| BitActionButton | 4,155 | 4,067 |
| BitToggleButton | 4,043 | 3,923 |
| BitMenuButton (closed, two items) | 5,289 | 5,169 |
| BitTextField | 4,218 | 4,106 |
| BitTextField with a description, an `AriaDescription`, `SpellCheck` and `InputMode` | 4,426 | 4,282 |
| BitNumberField | 4,746 | 4,626 |
| BitCheckbox | 2,988 | 2,876 |
| BitToggle | 3,780 | 3,668 |
| BitSearchBox | 4,426 | 4,322 |
| BitTagsInput | 4,138 | 3,962 |
| BitSlider | 6,305 | 6,209 |
| BitRating | 18,332 | 18,236 |
| BitFileInput | 3,572 | 3,484 |
| BitDatePicker | 5,593 | 5,489 |
| BitTimePicker | 5,881 | 5,769 |
| BitTag (a toggle) | 2,740 | 2,684 |
| BitPersona | 2,683-2,739 | 2,571 |
| BitPersona with a lazy image | 3,076-3,132 | 2,908-2,964 |
| BitImage | 4,724 | 4,668 |

The scenarios past the benchmark's 22 leaf components were added for the measurement and taken out after. The times
moved within the run-to-run noise. On its own, the LINQ join of two parts cost 88 bytes and of five (two set) 144 bytes
on top of the value; a lowered bool 32 bytes, a lowered enum 56 (a Debug micro-loop, deleted after).

- **F5.2: `BitStringJoin.Join(separator, params ReadOnlySpan<string?>)`** (internal, `Utils/BitStringJoin.cs`) joins
  the parts that have a value (`HasValue`, as the `Where` did) with the separator between them and gives null for none:
  the parts are a span on the caller's stack, nothing enumerates them, a single part is handed back as it is, and the
  value is put together in a stack buffer (up to 256 characters). `JoinTokenLists` in `BitComponentBase` takes any
  number of parts now and calls it. Converted: the describedby of the four buttons, the checkbox and 14 inputs (the
  plan's twelve, DateRangePicker and TagsInput), of the country, phone and time zone pickers and of the code editor
  (23); the per-item and per-render class, style and name lists of the same shape in ChoiceGroup (the item's name),
  ListBox, Stepper, NavBar, Pivot, TagsInput (the chip), Breadcrumb, Persona, Kanban, AppShell, ErrorBoundary,
  ThemeSwitcher, AccentColorSwitcher, BlockEditor, the FullCalendar's body and `BitFullCalendarAttendee.FullName` (28).
  A method that returned a string still does (`?? string.Empty`, or a `!` where a literal leads), so no markup changes.
- **F5.3:** the bools of the MenuButton and its rows, ToggleButton, TagsInput, TextField, Breadcrumb, Tag, Dialog,
  Modal, Chart and RichTextEditor are written as `"true"` / `"false"` (23 sites); `BitHtmlEnumValues.ToHtmlValue()`
  (internal, `Utils/BitHtmlEnumValues.cs`) reads `BitInputMode`, `BitEnterKeyHint`, `BitImageLoading`,
  `BitImageDecoding` and `BitImageFetchPriority` off tables (NumberField, OtpInput, SearchBox, TagsInput, TextField,
  PhoneInput, Persona, Card, Image), the MarkdownViewer's `Dir` goes through `ToHtmlDir`, and the CommandPalette's
  `data-kind` and the MarkdownEditor's mode class have tables of their own - 38 sites. A value outside an enum keeps its
  lowered name. Left as they were: the NavBar's drawer query class (the first render only), BitText's variant class
  (already cached), the values handed to interop calls (AppShell, CodeEditor, Map, the Extras' scroll helpers) and the
  Markdown renderers' alert kind, link target and heading slug.
- **Tests:** `BitStringJoinTests` (8): the order, the empty parts left out wherever they are, a single part handed back
  as it is, null for none, a part kept as written, a value past the stack buffer, the allocation (the value alone, and
  nothing for one part or none), and a guard against a `string.Join` of an array through `Where` in any package.
  `BitHtmlEnumValuesTests` (4): every member against its lowered name, null for none, a value outside the enum, and a
  guard against a `.ToString().ToLower` in a markup attribute. `BitPivotShouldMarkThePanelOfADisabledTabBesideItsOwnClasses`
  and `TheCellsOfSwimlanes_TakeTheColumnsClassesAndStyles_AndTheirOwn`, for the two mutations nothing caught. Both new
  utilities are compile-linked into the test project, as the other internals there are.
- **Mutations, each failing a test:** the joiner keeping empty parts, building a new string for a single part, or
  sizing the value one character long (3); a table entry changed (1); the MenuButton's `aria-expanded`, the
  ToggleButton's `aria-pressed`, the TagsInput's cancel flag and the Dialog's `aria-modal` turned around (4); the
  Checkbox's own `AriaDescribedby` dropped, the Button's describedby parts swapped, the TextField's count id dropped
  (3); the NavBar's selected class, the Persona's picture class and the Image's `decoding` dropped (3); the Pivot's
  `disabled` panel class dropped and the Kanban cell's classes joined with a semicolon (2, caught by the two tests
  added for them).
- **Verified:** the unit suite (33,321) passes. The whole E2E suite (8,634 tests per mode) passes on Server and
  WebAssembly but 19 tests, the same in both modes, which fail the same way on a clean checkout of `e1d44412a4` (run in
  Server mode in a temporary worktree, removed after), so not this change: the four noted before
  (`BitBadgeE2ETests.BaseParameters_...`, `BitHeaderE2ETests.CssVariables_...`, `Prompt_Multiline_...` and
  `Prerender_TheServerHtml_...`), `BitHeaderE2ETests.Translucent_...` (the same `backdrop-filter`),
  `BitMarkdownViewerE2ETests.Base_IdHtmlAttributesAndTabIndex_...` (an id on a viewer with no `Id`, as the badge's),
  ten of `BitColorPickerE2ETests` (they find the inputs by an id built from the picker's own, which a picker with no
  `Id` no longer has) and the `Params_...` tests of the AppShell and the AccentColorSwitcher (a cascaded class kept
  beside the component's own). No API, demo page, script or `bit-trim` comment changed, so the MCP and trimming suites
  were not run.

### 2026-12-21 - F5.5: a mask parsed once, and a masked field's value laid out once per value (working tree)

| Measured (the component allocation benchmark, Release, 1,000 instances x 15 samples; bytes per instance, the same in two runs of each build) | Before | After |
|---|---:|---:|
| BitTextField, no mask: created / a parent render | 7,869 / 4,105 | 7,877 / 4,105 |
| BitTextField, `Mask="(###) ###-####"` and a value: created / a parent render | 12,909 / 8,713 | 8,405 / 4,105 |
| BitTextField, `Mask="AA-####-**"` and a value: created / a parent render | 11,805 / 7,609 | 8,397 / 4,105 |

| Measured (`BitMask` alone, Release, 100,000 calls, the best of 5 rounds) | Before | After |
|---|---:|---:|
| A TextField keystroke on a laid-out text (strip, then lay out) | 1,384 B, 319 ns | 104 B, 136 ns |
| A TextField keystroke on a raw text | 1,376 B, 365 ns | 56 B, 184 ns |
| The same, `AA-####-**` | 1,096 B, 251 ns | 88 B, 118 ns |
| The raw value of `MaskRawValue` (a strip) | 680 B, 278 ns | 48 B, 66 ns |
| A PhoneInput keystroke, `### ### ####` | 1,232 B, 257 ns | 88 B, 100 ns |

The two masked scenarios were added to the benchmark for the measurement and taken out after, and the micro-loop was a
throwaway console app compiling `BitMask.cs` in (deleted after). The benchmark's times moved within its noise.

- **As written: the layout of a mask is kept** per mask, token set and escape (`BitMask.GetLayout`, a static table
  capped at 1,024 masks; a mask made at run time past that is parsed for its call alone, as before). The layout also
  holds what the tokens accept as an array, so the check of a character against every token no longer enumerates the
  dictionary's values through the interface (a boxed enumerator per call).
- **Beyond the plan:**
  - The layout used last on the thread is checked first, by reference. Hashing the three-part key cost more than the
    walk over the text did: with the table alone the times hardly moved (319 to 297 ns), with the check they halved.
  - The text is put together in a stack buffer (up to 256 characters) rather than a `StringBuilder`, and a text that
    comes out the same as the one it was made from (a raw value with nothing to strip, a mask of slots alone) is
    handed back as it is.
  - **BitTextField keeps the layout of its last value** (`FormatValueAsString`, one field holding a small object made
    the first time a mask is used): every render read the value laid out over the mask (`ElementValue`), stripping and
    laying it out again, which is what the 4.6 KB of a masked field's parent render was. A field with no mask carries
    the one empty field (8 bytes).
- **Tests:** `BitMaskTests` (6): `Apply` (with and without the overflow) and `Strip` against the engine as it was (the
  mask parsed on every call, a `StringBuilder`) over 11 masks, 19 texts, both token sets and both escapes, twice so the
  second pass reads the kept layouts; a mask told apart from the same mask under the other token set and without its
  escape, and the same mask as another string; 1,500 masks made at run time, past the cap; a text that comes out the
  same handed back as it is; a text past the stack buffer; and what a keystroke allocates (the texts it makes, nothing
  for a strip that changes nothing). `BitTextFieldMaskTests`: every new value from outside laid out, and the same value
  laid out again when the mask changes and shown as it is when the mask goes. `BitMask.cs` is compile-linked into the
  test project, as the other internals there are.
- **Mutations, each failing a test (11):** the last layout taken whatever its token set or its escape, the table's key
  without the escape (3); every text made anew, and a text of the same length handed back for its source (2); the
  buffer sized for the mask or the text alone (1); the any-token check never true, or reading the first token alone
  (2); the buffer always an array (1); the TextField's kept layout taken whatever the mask, or whatever the value (2).
- **Verified:** the unit suite (33,329) passes. The E2E tests of the TextField and the PhoneInput (268 per mode) pass
  in Server and WebAssembly. No API, demo page, script or `bit-trim` comment changed (the types touched are internal,
  the TextField's new member private), so neither the MCP nor the trimming suite was run.

### 2026-12-22 - F2, F3, F5.6, F5.7 and F6: what every instance and every parameter pass costs (working tree)

| Measured (the component allocation benchmark, Release, 1,000 instances x 7 samples; bytes per instance) | Created before | Created after | Rebuilt before | Rebuilt after |
|---|---:|---:|---:|---:|
| BitButton | 5,405 | 2,653 | 3,995 | 1,915 |
| BitButton with a `Color` and a `Size` | 5,796 | 2,702 | 4,139 | 1,964 |
| BitIcon | 3,909 | 2,269 | 2,683 | 1,691 |
| BitText | 3,772 | 2,116 | 2,515 | 1,523 |
| BitStack | 3,428 | 2,388 | 2,004 | 1,652 |
| BitTextField | 7,878 | 6,510 | 4,106 | 3,642 |
| BitCheckbox | 5,907 | 4,699 | 2,876 | 2,412 |
| BitCircleLoading | 5,551 | 4,175 | 3,588 | 2,908 |
| BitDropdown, 200 items | 551,142 | 499,845 | 44,779 | 1,115 |
| BitNav, 200 items | 2,044,935 | 1,518,524 | 1,333,732 | 825,107 |
| BitChoiceGroup, 200 items | 701,614 | 649,934 | 463,613 | 419,421 |
| 200 BitButtons under one `BitParams` whose value changes | 1,523,347 | 944,571 | 883,818 | 423,346 |
| BitThemeProvider, one token set (against the build before F5.7) | 58,838 | 17,432 | 58,219 | 3,812 |
| BitThemeProvider, a seed theme (against the build before F5.7) | 147,246 | 90,656 | 146,629 | 18,836 |

The rest of the 22 components of the baseline are in its "After" column. The rebuild of the 200 buttons under a changing
`BitParams` takes 946 µs instead of 1,911, the unchanged theme's 5 µs and 13 µs instead of 64 and 95. The other times moved
within the noise of the machine or down with the bytes.

- **F2.1, F2.2, F2.4 (the generator):** a pass with no `[CallOnSetAsync]` returns the base's task instead of awaiting it;
  the parameters the markup set are bits of `ulong` fields; a class right on ComponentBase walks the view itself, and runs
  the lifecycle written into it instead of `ComponentBase.SetParametersAsync`, whose setters by reflection each closed
  generic item type paid for on its first render.
- **F2.3:** `[Flags]` enums of their own for BitInputBase, BitTextInputBase and BitLoadingBase.
- **F3.1:** the builders keep their first three registrars in fields and make a list only past that. The parts every
  component shares are asked of the component itself, at the same place in the order.
- **F3.2:** the pass's dictionary is one a thread keeps, taken by a pass and given back emptied; a pass that starts while
  another holds it, of the same component or another one, gets its own.
- **F3.3:** `HtmlAttributes` is made on its first write or read; the markup splats the internal `SplattedHtmlAttributes`,
  null while there are none. BitElement alone splats an empty list instead: handing the render tree builder null also
  leaves its removal of repeated attribute names off, which BitElement needs for an event named twice.
- **F3.4 - F3.7:** as written.
- **F5.6:** the scripts found are kept by package and name; a script nobody has is looked for again, as before.
- **F5.7:** the provider keeps the values of the theme's tokens (`BitThemeSnapshot`) and compares them on each render, so a
  theme changed in place is still noticed, and merges, maps and joins nothing while none changed. Beyond the plan: a
  theme with every branch is no longer copied to be read, the cascaded fragment is kept, and attributes without a
  `style` are splatted as they are.
- **F6.1:** the reflection was in asking every parameter of the map whether the object supplies it, for each component.
  A merged copy never changes, so the answer is kept with it. **F6.2:** `IsCopy` asked once per params object.
  **F6.4, F6.6:** as written.
- **Dropped, with the reason on the checklist:** F2.5, F6.3, F6.5, and the reset half of F6.2.
- **Tests:** every case of `BitComponentBaseLifecycleTests` now also holds a class the generator writes the lifecycle into
  to what ComponentBase does; `BitParameterPassTests`: 130 parameters answered each for itself over two passes, every
  parameter of the three hand-written bases, and a pass awaiting in one component while another component passes;
  no dictionary made by nine components given no attribute; a merged params object read for two closed types of one
  component and put back; 11 tests of the theme provider and one of the script loader.
- **Mutations, each failing a test (22):** 12 of the theme provider, 10 of the rest (the dictionary not given back, not
  emptied, or left with the thread while held; the empty dictionary splatted; the third registrar or the list skipped;
  any params object taken for a copy, or a copy's answer for another type; the dropped parameters not put back; a size
  class out of the color table).
- **Verified:** the unit suite (33,357) passes. The browser suites pass in both render modes: Button, MenuButton, Stack,
  Text, Element, Tag, Theming, MediaQuery, ScrollablePane and Collapse (650 tests), and TextField, SearchBox, TagsInput,
  Dropdown, Loading and ChoiceGroup (579; one failed on Server while the host was being built again under it, and passed
  in the run of the next entries). No public
  API, demo page, script or `bit-trim` comment changed.

### 2026-12-22 - R1 finished: events nobody answers are not bound, and those that change nothing render nothing (working tree)

R1.3-R1.18, R1.23-R1.26, R1.28 and R1.29, in 21 components; R1.27 dropped.

| Scenario (own renders of the component) | Before | After |
|---|---:|---:|
| TextField: focus, 10 characters typed, blur (34 events) | 35 | 13 |
| Closed Callout: 10 pointer passes | 20 | 0 |
| A tooltip shown after a delay, then hidden | 6 | 2 |
| A callout or drop menu opened by the hover | 3 | 1-2 |
| The pointer leaving a spin button (NumberField and four pickers) | 1 per element crossed | 0 |
| A key typed in the content of an open Modal, Panel or Callout, or on a slide of a Swiper | 1 | 0 |
| The focus moving to another Nav item | the item's whole branch | 0 |

- **Two tools.** An event no parameter answers is not bound (`cond ? EventCallback.Factory.Create<T>(this, Handler) : default`,
  which leaves no attribute); one that has to be heard but changed nothing calls `SkipEventRender()`. BitTooltip renders
  itself in the one place its state changes (`RendersAfterEvents` off), ahead of its callbacks, so a slow `OnShow` no longer
  holds the tooltip back.
- **A handler that undoes another stays bound while there is something to undo:** the leave of a Swiper, a SnackBar item or
  a Rating while its enter is recorded, so an option turned off under the pointer leaves nothing stuck.
- **Beyond the plan:** NumberField binds its click, key-up, focus and blur the way TextField does; the focusin alone now
  notes that the browser swapped the plain number in.
- **Not as written:** R1.23 keeps `mouseover` - the icons inside a button take no pointer events, so it hardly repeats, and
  an `mouseenter` on both the button and its half segments would report twice. R1.24 keeps the pointer-down and the key-up
  bound on every item, since they tell a dismiss button that was clicked from one that was pressed, which decides where
  the focus goes. In R1.17 the keys are heard with `ShowOnClick` or while the tooltip is shown: `HideOnClick` alone does
  nothing for a hidden one.
- **Tests:** `Performance/BitEventRenderTests` (78): each binding on and off, the renders each event costs, and the cases
  where a stale state would show. Tests that raised an event to prove it does nothing now assert it is not bound
  (`TestEventBinding.AssertDoesNotHear`).
- **Mutations, each failing a test (26):** every condition above loosened or tightened.
- **Verified:** the unit suite (33,435) passes. The browser suites ran in both render modes (2,162 tests): they
  caught the ghost text of the TextField, fixed since (see the last entry), and one expectation of the Tooltip's
  prerendered markup, rewritten; both pass in the later run. `BreakingChanges.md` has an entry for bUnit tests. No public API,
  demo page, script or `bit-trim` comment changed.

### 2026-12-22 - The rest of phases 2 to 5 and 7: items behind gates, calls that repeat, what is worked out per render (working tree)

Every item still open was implemented, or dropped with the reason on its line above. What was built:

- **Item gates (R2, R5.2, R5.3).** A nav item, a choice, a timeline item, a file row and a slide render only when what they
  draw changed; a selection moved through a nav renders the two items it moved between, and a navigation that keeps a
  navbar's selection renders nothing. In Extras one shared gate, `BitItemGate` (`Utils/`), holds an item and a version of
  everything else it shows: the pages of an InfiniteScrolling, the rows of the three pickers, the cards of a Kanban, the
  tiles of a TileLayout. A parameters pass of the page always draws them all, since a template may read the page.
- **A closed Dropdown leaves its items out (R3.3)**, as the pickers do; its opening waits for the render that adds them.
- **Calls that repeat (J1.5, J3, J5, J7).** The pivot measures its header only once something it is laid out from changed;
  the carousel lays out for another size alone, and waits for its calls together; a number field registers its keys and
  its wheel in one call; a wheel over a PDF sends one call at a time with its notches summed; a resource timeline reports
  its views only while something hears them; a text rotator stops while its page is hidden.
- **What is worked out per render (C1-C4, X1, X2).** The days of the three calendars, the patterns of a nav, the initials
  of a persona, the pieces of a code block; in the grid the columns' markup (run with the grid's parameters only), the
  operand of a filter, the frozen styles, the row numbers of a batch.
- **Beyond the plan:** the edits of many carets are put together in one pass (X6.5.6); the words of all the changes of a
  comparison share one budget (X6.6.1).

| Allocated per instance (create / parent render) | Before | After |
|---|---:|---:|
| BitNav, 200 items | 1,518,524 / 825,107 B | 1,325,014 / 12,000 B |
| BitChoiceGroup, 200 items | 649,934 / 419,421 B | 678,268 / 15,392 B |
| BitDropdown, 200 items, closed | 499,845 / 1,115 B | 7,082 / 1,065 B |
| BitCalendar | 63,484 / 69,948 B | 60,259 / 48,066 B |
| BitDatePicker, standalone | 67,816 / 71,784 B | 64,497 / 48,897 B |
| BitDateRangePicker, standalone | 69,363 / 73,260 B | 65,657 / 49,555 B |
| BitListBox | 183,238 / 129,242 B | 155,550 / 101,554 B |
| BitCircularTimePicker, standalone | 34,778 / 29,940 B | 12,295 / 7,457 B |
| BitColorPicker, 24 presets | 40,439 / 31,422 B | 40,847 / 28,494 B |
| BitNumberField | 6,003 / 1,592 B | 5,771 / 1,360 B |
| BitOtpInput | 9,200 / 6,534 B | 9,288 / 6,054 B |
| BitTagsInput | 52,299 / 57,032 B | 52,083 / 56,816 B |

The two builds run in turn, three times each: the ListBox is created in 442-471 us for 727-758 and rendered again in 533-579
us for 805-843; the times of the others are level within the noise of the machine.

- **Found on the way:** the ghost text of a TextField did not come back after a key that reports nothing, a regression of R1
  the browser suite caught (`BitTextField.ts`, with a test of its own); an infinite grid whose first batch came before any
  row numbers threw (caught by the unit suite before it left the working tree); and a second Escape pressed right after
  one closed a nested callout was lost on Server, a regression of J2: the one call that hides the callout goes out before
  the render that takes `data-bit-esc` off its anchor, so the key was still claimed for it. The script now releases the
  claim as the callout closes (`Utils.releaseEscapeClaim`), until Blazor writes the attribute again. The test that showed it
  failed its first try in 3 of 24 runs, none of 24 since; one that presses the key in that very gap failed in all of 3
  runs without the fix.
- **CSS.** The OTP input's loading sweep moves by `translate` (S1.6), pinned at both ends of its cycle in both directions
  by `CssAnimationsE2ETests`; the calendar's resize names no size in `will-change` (S1.14). S2.2, S2.3, S3.1, S3.2 and
  S4 were measured and dropped, with the numbers on their lines.
- **Tests:** `BitItemRenderGateTests`, `BitExtrasRenderGateTests`, `BitInteropSavingsTests`, `BitRenderCacheTests` and
  `BitComponentCacheTests` (`Performance/`), and tests beside the Kanban's, TileLayout's, Map's, Diff's,
  ResourceTimeline's and PdfViewer's own. `BitColorPickerE2ETests` finds a field by the end of its id, since the root of a
  picker given no id carries none (#15789): the 11 tests failing since then pass.
- **Mutations:** 48. Those that survived and could be seen got a test (a rotator on a hidden page, the selected number of
  a dial, a code block turned into a terminal, the click of a phone input); three change nothing that can be seen (a list
  copied that nobody else holds, a version bumped where the list is emptied first, a selection that always moves the
  active row too).
- **Left to the maintainer, and decided in the next entry:** R3.6-R3.8, S1.2, S1.5, S1.7, S2.1, S2.4, BasicList's `ItemKey`.
- **Verified:**
  - The unit suite (33,533), the MCP suite (276) and all six packages in Release with no `error CP`.
  - The browser suites of the components touched, some 4,500 tests in each render mode, a failed test being tried again as
    the suite does. What failed a first try and passed the second, with six shards at once: a search that finished before
    the next letter superseded it, a rotator caught mid-fade by axe, and an Escape pressed before an event overlay of the
    Calendar held the focus (none of 24 runs when repeated). One shard hung in Chromium's `NewPageAsync` and was run again.
    `BitAppShellE2ETests` expected a shell's own `Classes` to replace the cascaded ones, which merge since #15839: the test
    says so now.
  - The browser regression and performance suite (940), `BitReducedMotionBrowserTests` reading the grid skeleton's shimmer
    off its band since S1.10.
  - The trimming suite (83, its browser runs included; the package tests are opt-in) but its two Native AOT tests
    ("vswhere.exe not found", the machine, as before). With the linker check turned off (`IlcUseEnvironmentalTools`), ILC
    compiles both of their apps without a trim or AOT warning about the packages; the link, and so a run of them, is left
    to CI.
  - `BreakingChanges.md` has entries for the closed dropdown, the grid's columns, the Kanban's search, the events bUnit
    tests raise and `_BitNavChild.Key`, a parameter of an internal part that was public.

### 2026-12-22 - The maintainer's questions decided (working tree)

The maintainer asked for the open decisions to be taken from the docs and the code; `PLAN.md` has each with its reason.

- **`BitPopConfirm` and `BitNotificationCenter`** turn `LazyRender` on for their popup, whose content is their own. A
  `BitPopConfirm` (200 instances): 13,227 B to create and 8,766 B to render again before, 5,714 B and 1,520 B now. The
  first opening waits for the render of the content, as every lazy callout's does.
- **`BitBasicList.ItemKey`**, as `BitInfiniteScrolling`'s: the `@key` of a row, in the plain, `Virtualize` and `LoadMore`
  modes. A key is matched among siblings and a fragment is a region of its own, so the key is on a component around the
  row (`_BitBasicListRow`), which adds nothing to the page; a list without a key renders as before. The component is
  public because Razor writes a tag of an internal one as an element.
- **`_BitFcDroppableArea`** and the style only it used are deleted. The Extras' `CompatibilitySuppressions.xml` needs no
  entry: the type is not in the baseline (10.6.2) under this name.
- **Unchanged:** the `LazyRender` defaults of the DropMenu, Callout and Tooltip (their demos say how to turn it on for a
  whole list), S1.2, S1.5, S1.7, S2.1 and S2.4.
- **Verified:** the unit suite (33,540), the MCP suite (276), and the browser suites of BitPopConfirm, BitNotificationCenter,
  BitBasicList and BitFullCalendar on Server and WebAssembly pass; the trimming suite passes but its two Native AOT tests
  (no C++ linker on the machine, as before); the core, the Extras and the AI package build in Release with no `error CP`.
