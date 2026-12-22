# Phase 3 - JS interop and scripts

On Blazor Server every interop call and every .NET event is a network round trip; on WebAssembly each is a JSON marshal
and a promise. This phase:

- stops the calls nobody needs (a no-op receiver, a handler with no listener);
- coalesces the ones that are needed (one per frame, one in flight, only on a change);
- folds per-instance setup into one call or a delegated listener;
- removes forced layouts in the scripts.

Independent of phase 2. Every script change keeps the contracts of `src/BlazorUI/CLAUDE.md`: interop identifiers are
literals; `bit-trim` / `bit-lazy` comments stay right; calls go through `InvokeVoid` / `Invoke` / `FastInvoke*`; a
script adds its page-level listeners as it loads and the manifest lists them; one Escape does one thing. Run
`BitAssetTrimmingContractTests`, `BitLazyScriptsContractTests` and the escape-claim contract tests after each one. A
payload type follows `src/CLAUDE.md`, "JS interop payloads" (Native AOT included).

Paths are relative to `src/BlazorUI/Bit.BlazorUI/` unless they start with `X/` (`Bit.BlazorUI.Extras/Components/`).
Line numbers are from `e1d44412a4`.

**Templates done right**: Splitter (`notifyResize` gate, one measure per move, rAF - `Components/Surfaces/Splitter/BitSplitter.ts:160-205, 405-418`);
PullToRefresh (rAF, one call in flight, de-duplicated, the last value never dropped - `BitPullToRefresh.ts:581-614`);
Sortable (sends only on an index change, one in flight - `X/Sortable/BitSortable.ts:1086-1122`); Virtualize; Dashboard
(reports only a breakpoint band change); Stickies (a flip only, rAF, a `report` flag); ScrollablePane (signature
de-dup); delegated markup listeners (`BitTag.ts:8-15`, `Timelines.ts:6-13`).

---

## J1. Pointer moves: report only when asked, at most once per frame (H on Server)

| # | Where | Today | Fix |
|---|---|---|---|
| J1.1 | `Scripts/Swipes.ts:117, 218, 355, 373` | `OnStart`, `OnMove` (awaited on every move) and `OnEnd` always called; the receivers are `=> Task.CompletedTask` in Dropdown (`.razor.cs:1112`), DatePicker (`:1266`), DateRangePicker (`:1279`), TimePicker (`:908`), CircularTimePicker (`:632`), DropMenu (`:490`), Callout (`:634`); Panel only forwards to `OnSwipeStart`/`Move`/`End` (`BitPanel.razor.cs:618-637`) | report flags in `Swipes.setup` (`SwipesJsRuntimeExtensions.cs:21`), set from Panel's `HasDelegate`s and false for every other caller; moves coalesced to one call per rAF, never awaited in the handler; `OnClose`/`OnSnap` stay |
| J1.2 | `Scripts/Draggables.ts:65, 88, 122-148` | `OnDragStart` (a no-op receiver, `BitButton.razor.cs:437-441`) and `OnDragging` on every move, whose receiver only sets `_dragging = true` (`:443-451`); `OnDragEnd` then waits 100 ms (`:459`); `moveBy`/`move` read `offsetLeft` + `getComputedStyle` after writing, two layouts per move | drop `OnDragStart`; send one call when the threshold is first crossed, or swallow the click that ends a drag in JS (`swallowNextClick`, `Swipes.ts:376-383`) for zero calls per drag; read sizes once at pointerdown |
| J1.3 | `Components/Utilities/SwipeTrap/BitSwipeTrap.ts:57, 182, 251, 334, 362` | `Throttle` defaults to 0 (`BitSwipeTrap.razor.cs:231`) and `Utils.throttle(0)` calls every time, so every move calls `OnMove`; .NET invokes `OnMove` without a `HasDelegate` gate (`:152-155`) | pass the three `HasDelegate`s to setup (`BitSwipeTrapJsRuntimeExtensions.cs:18`); 0 means one call per frame with one in flight, as PullToRefresh |
| J1.4 | Carousel drag (`BitCarousel.razor:177-182`) | moves go through Blazor `@onpointermove` (R1.1); `registerPreventPointerDown` measures threshold and axis at click time only (`Scripts/Utils.Input.ts:241-312`) | detect the drag in JS and send one call per swipe with its direction; the interim fix is R1.1 |
| J1.5 | `Components/Inputs/NumberField/BitNumberField.razor.cs:1039-1047` | `preventWheel` depends on `_hasFocus`, so every focus and blur re-registers (2 calls each) | the JS wheel listener checks `document.activeElement === element` (`Utils.Input.ts:120-136`); merge the keys and wheel registrations into one call |
| J1.6 | Extras | DataGrid column resize, Chart pan/zoom/pinch/drag box, FullCalendar resize (`BitFullCalendar.ts:159-175, 293`), TileLayout resize metrics, PdfViewer pinch and resize, RichTextEditor `selectionchange`, ResourceTimeline `OnViewChanged` | see `05-extras.md`: X1.3, X2.3, X3.7, X6.3, X7.4, X7.2, X5.3 |

---

## J2. One call to open an overlay, one to close it (H on Server)

Calls made today, default parameters:

| Component | Open | Close |
|---|---|---|
| Modal (`Components/Surfaces/Modal/BitModal.razor.cs:897-998`) | 5 in series: `WatchEscape`, `StoreFocus`, `SetupFocusTrap`, `LockScroll`, `FocusFirstElement` (`ForwardScroll`/`ToggleScroll` instead of `LockScroll`; `SetupDrag` when draggable: up to 6-7) | 5: `UnwatchEscape`, `DisposeFocusTrap`, `UnlockScroll`, `RestoreFocus`, `WaitForAnimations` (`RemoveDrag` after the animation) |
| Panel (`BitPanel.razor.cs:848-905`) | 4: `StoreFocus`, `LockScroll`, `SetupFocusTrap`, `FocusFirstElement` | 3: `DisposeFocusTrap`, `UnlockScroll`, `RestoreFocus` |
| Dialog (`BitDialog.razor.cs:849-927`) | 4: `StoreFocus`, `SetupSurfaceEscape`, `SetupFocusTrap`, `FocusFirstElement` (or `FocusAsync`) | 3: `DisposeFocusTrap`, `DisposeSurfaceEscape`, `RestoreFocus` |
| Callout, anchor click (`BitCallout.razor.cs`) | 4: `SetupKeyboard` (`:1383`), `ToggleCallout` (`:1142`), `FocusClickedTrigger` (`:888`), `SyncAriaPopup` on the next render (`:804` → `:1326`) | 4-5: `ContainsActiveElement` (`:1058` → `:1463`), `DisposeKeyboard` (`:1414`), `ToggleCallout`, `TryRestoreFocus`/`FocusFirstElement` when the focus was inside (`:1440, 1451`), `SyncAriaPopup` |

**Change.**

- `Utils.openSurface(containerId, rootId, dotnetObj, options)` and `Utils.closeSurface(...)` in a new
  `Scripts/Utils.Surfaces.ts` (a piece of its own, per the `Utils` namespace rule). Options are flags: `storeFocus`,
  `trap`, `lock` (selector/element, compensate), `forward`, `drag`, `focusFirst`, `watchEscape`. `closeSurface` returns
  what close needs. It restores focus, so it is **not** a `bit-lazy: teardown` function.
- The existing functions stay; the new ones call them.
- The callout folds `SetupKeyboard`, the scroll lock and the focus into the toggle, and closes in one call that checks
  containment before hiding, disposes the keyboard, toggles, restores focus and writes aria.
- In lazy mode the first open today imports `Utils.EscapeSurfaces`, `Utils.FocusRestore`, `Utils.FocusTraps`,
  `Utils.Scroll` one after another; a module importing them loads them in parallel.

**Panel first render (`BitPanel.razor.cs:820-827`).** `SetupTransitionEnd`, `SetupEscapeGuard` and `SetupSwipes` (a
second `DotNetObjectReference`, `:1286`, and 10 element listeners, `Swipes.ts:502-511`) run while the panel is closed.
Defer all three to the first open - safe for the guard, since a closed panel is inert and hears nothing
(`Utils.EscapeSurfaces.ts:335-340`).

**J2 status (2026-12-21): implemented in the working tree, not merged** - Modal, Panel and Dialog on 2026-12-20, the
callout and the Panel's deferred setup on 2026-12-21 (see PROGRESS.md). `Scripts/Utils.Surfaces.ts` has `Utils.openSurface` and
`Utils.closeSurface` with positional arguments (no payload type to root): the Escape watched or set up as a surface's, the
focus stored (with a scope), the trap, the hold or the forwarding, the overflow taken (the offset returned), the content
focused (with a selector and a fallback); and on close each taken back and the focus restored. Drag stays a call of its
own (opt-in, and naming DragDrop would keep its 9.6 KB in every app with a surface). Each component decides every step as
its helper did and records it as taken before the call, so a close overtaking an open (or the reverse) takes back exactly
what was taken; the script runs a call whole, in the order the calls arrive. An absolutely positioned surface still renders
for its offset before its focus (Modal, Panel) or its trap and focus (Dialog), which stay calls of their own after that
render; a Dialog's own auto-focus button is focused from .NET after the call. One behaviour had to be kept by the script:
a close made inside a keydown - an Enter answered in a field, handled synchronously on WebAssembly - hands the focus back a
task later, or the keypress of the same press activated the button that opened the surface and opened it again (the round
trips used to delay it). A Modal open on Server sends 7 frames instead of 11 and receives 8 instead of 12; its close 9 and
8-9 instead of 12 and 11-12.

The callout has `Callouts.open` and `Callouts.close` of its own, in `Scripts/Callouts.Surface.ts` (a piece of its own, so
an app whose callouts are a Dropdown's keeps none of it): the keyboard handed over (the focus origin first), the toggle,
the hold of a modal one, the focus moved (into the content, or onto the trigger a click left unfocused) and the trigger
marked expanded; on close whether the focus is inside read before anything is hidden, the keyboard and the hold taken
back, the toggle, the focus handed back (the origin, else the anchor) and the trigger marked collapsed, a close inside a
key press handing it back once the press is over as `closeSurface` does. The toggle's arguments come last, put together
once by `BitCalloutToggleArgs` for the toggle and both calls. A callout open on Server sends 6-8 frames instead of 9-11,
its close 6-8 instead of 12-13.

The Panel sets nothing up until it first opens: that opening sets up its transition end and Escape guard inside its
`openSurface` call (two optional arguments) and registers its swipe after it, and a disposed panel takes back only what it
set up. A panel whose consumer listens to `OnTransitionEnd` keeps setting the transition end up as it first renders, or the
first `OnTransitionEnd(true)` could arrive after the slide on a slow link. Ten closed panels mounted on Server exchange 2
frames each way instead of 23-31, and unmounted 9-16 instead of 43-51; a panel's first opening makes one call more (the
swipe).

**Tests.** The focus-trap, escape-claim, scroll-lock and nested-surface tests (unit and browser): `BitModalBrowserTests`,
`BitNestedSurfaceEscapeBrowserTests`, `BitCalloutKeyboardBrowserTests`, `BitCalloutKeyboardHandoverBrowserTests`,
`BitTeardownBrowserTests`.

---

## J3. Interop that repeats on every render (H)

| # | Where | Fix |
|---|---|---|
| J3.1 | MediaQuery: `Components/Utilities/MediaQuery/BitMediaQuery.cs:333, 348, 356, 537` - a `ScreenQuery` re-invokes setup after every render, and the breakpoints dictionary is rebuilt and serialized each time | re-setup only when the query key, the element or the breakpoint **values** change (a cached copy). The comment's reason - picking up breakpoint changes - holds with a value compare |
| J3.2 | NavBar drawer: `Components/Navs/NavBar/BitNavBar.razor.drawer.cs:178-215` (`SyncScreenListener` from `OnAfterRenderDrawer`, a new dictionary each time) | the same: cache the last breakpoint and dictionary sent |
| J3.3 | Pivot: `Components/Navs/Pivot/BitPivot.razor.cs:609-610, 678-685`; `BitPivot.ts:332-335, 377-414` | `BitPivotRefresh` on every render once set up - also for a pivot that is only reorderable, where `update()` returns at once; `updateMenu` interleaves `classList.add` with `offsetWidth` reads (a layout per overflowed item) and 3 `getComputedStyle` per item. Refresh only when the tab set, labels or visibility changed, never without Menu or Slide; measure all, then write |
| J3.4 | TextField ghost text: `BitTextField.razor.cs:1039-1043` (`GhostText.HasValue() \|\|` makes it every render); JS clears it on every input (`BitTextField.ts:429-431`) | keep the suggestion in JS and re-show it there; push from .NET only when `GhostText` or `Value` changed |
| J3.5 | Auto-height: TextField multiline `AdjustHeight` on every `Value` change (`BitTextField.razor.cs:973-977`) though JS resizes on input (`BitTextField.ts:39-41`); AI PromptInput `AutoResize` likewise (`BitAiPromptInput.razor.cs:578-586`) | resize in the JS input listener; call from .NET only for a value set from code |
| J3.6 | Carousel: `_OnResize` takes the rect (`BitCarousel.razor.cs:805-818`) then `ResetDimensionsAsync` measures again (`:1251-1257`); the first render makes about 7 sequential calls (`:1022, 1026, 1033, 1049, 1109, 1118, 1124`) and measures twice (the observer fires on observe, `Observers.ts:110`); `Observers.registerResize` also reports height-only changes (`:88-108`), so every image loading in a slide re-lays out | pass the rect in; one setup call returning rect, rtl and reduced motion; merge the three `Register*` calls; report width changes only |
| J3.7 | Pivot `UpdatePreventedKeys` (`BitPivot.razor.cs:797-815`) | interop already compared (done); left: a `List` and a joined string per render - compare the flags |

**J3.1 status (2026-12-20): implemented in the working tree, not merged** (see PROGRESS.md). A `ScreenQuery` sets up
again only for another query, element, cascaded `BitTheme` (by reference) or breakpoints (by value, so a theme re-valued
in place counts); a custom `Query` is sent no breakpoints. What re-values the `--bit-bp-*` tokens on the page without a
render was already watched by the script (a theme on the document, a stylesheet loaded); the one case the per-render
setup still covered - a scope's `bit-theme` attribute switched in place - is now watched too, by a second observer of
that one attribute across the document (`BitMediaQuery.ts`). Twenty screen queries over 10 page renders make 0 setup
calls instead of 200.

**J3.2-J3.7 status (2026-12-22): done in the working tree or dropped, not merged** (see PROGRESS.md, whose lines give the reason of each drop). The pivot reads whether its header changed off one number made of everything it is laid out from; a header of the page's own is measured at every render, as before.

---

## J4. Interop infrastructure (M)

| # | Where | Today | Change |
|---|---|---|---|
| J4.1 | `Extensions/JsInterop/UtilsJsRuntimeExtensions.cs:9, 42, 49, 58, 126, 132, 138` | the side-effect-free synchronous reads (`getBodyWidth`, `isRtl`, `isRtlArrow`, `getBoundingClientRect`, `containsActiveElement`, `prefersReducedMotion`, `isHoverDevice`) go through async `Invoke`; `FastInvoke` (in-process on WASM) has one caller (`BitMediaQueryJsRuntimeExtensions.cs:26`) | route them through `FastInvoke`. `isRtlArrow` runs on every horizontal arrow key (29 `IsRtlArrowAsync` sites in 16 files). An in-process `isRtl(el, true)` still throws `ARROW_KEY_OVERTAKEN`, which `IsRtlArrowAsync` catches as a `JSException` (`BitComponentBase.cs:921`): semantics hold. `BitDirResolvedBrowserTests` is the guard |
| J4.2 | `Extensions/JsInterop/IJSRuntimeFastExtensions.cs:30-33, 104-107` | **bug**: `using var cts = new CancellationTokenSource(timeout)` and the `ValueTask` returned directly - the CTS is disposed before the call ends, so the timeout never fires; and a cancellable token suppresses JSRuntime's default timeout, so on Server/Hybrid such a call can hang forever. Public API; no internal caller | `async`/`await` inside the `using`, or `WaitAsync(timeout)` |
| J4.3 | `Extensions/JsInterop/IJSRuntimeExtensions.cs:220, 236-240, 247-251` | every call does `RuntimeInvalidProbes.GetOrAdd(jsRuntime.GetType(), ...)`, then a `PropertyInfo.GetValue` (Server) or `FieldInfo.GetValue` (Hybrid) | a static last-(Type, probe) fast path and a getter delegate |
| J4.4 | `Utils/Scripts/BitScriptLoader.cs:66-69` | lazy mode: a `ConditionalWeakTable` lookup plus `Ready.ContainsKey` per call | cache the last (runtime, state) pair |

**J4.2 status (2026-12-21): fixed in the working tree, not merged** (see PROGRESS.md). Both timeout overloads await the
call inside the `using` of their token source, as the framework's own do; a call that never answers is cancelled once
its timeout has passed, where it waited forever (the tests time out at ten seconds against the code at `HEAD`).

**Not to do.** Caching `IsRtlAsync`'s answer: `src/BlazorUI/CLAUDE.md`, "A direction Dir does not name is read, never
assumed", requires .NET to ask at the moment it acts. Make the round trip cheap (J4.1) instead.

**J4.1, J4.3, J4.4 status (2026-12-22): done in the working tree or dropped, not merged** (see PROGRESS.md, whose lines give the reason of each drop).

---

## J5. Forced layouts and global listeners in the scripts (M)

| # | Where | Problem | Fix |
|---|---|---|---|
| J5.1 | `Scripts/Callouts.ts:320, 351-397, 705-717, 945-993` | a probe appended to and removed from `<body>` per `position()`; style writes then rect reads; `reposition` per open callout; `recordAnchor` reads after writes | one persistent hidden probe; a read phase for all callouts, then a write phase |
| J5.2 | `Scripts/Stickies.ts:173-207, 212, 237, 270, 283-293` | per sticky: a window resize listener, a `ResizeObserver` that also observes `<html>`, a `MutationObserver`; `layoutHandler` resolves scroller and parent synchronously per event (evaluation is already rAF-coalesced, `:129-134`) | one shared listener and observer dispatching to entries; the work in rAF |
| J5.3 | `Scripts/Headers.ts:298-325`; `Scripts/Footers.ts:274-301, 286` | synchronous relayout on resize; Footers calls `observe()` straight from the observer callback where Headers defers it | rAF; `scheduleObserve` in Footers (L: one header and footer a page) |
| J5.4 | `Scripts/Callouts.ts:1742-1751, 2074`; `Scripts/Utils.ts:53-62` | with no callout open the scroll handler still builds a `matchMedia` per event (`isTouchDevice()`) and repositions an empty stack | `if (Callouts._stack.length === 0) return;` after updating `_lastScroll`; cache the `MediaQueryList`s at load (L) |
| J5.5 | `Scripts/Utils.Focus.ts:54-73, 111-151`; `Utils.FocusTraps.ts:105, 157` | every Tab runs `checkVisibility` + `getComputedStyle` on every focusable of the trap | scan from each end, stop at the first focusable |
| J5.6 | `Scripts/Utils.Tooltips.ts:115-119, 181-190` | a document-wide `querySelectorAll` on every pointerdown while any tooltip is registered | a `Set` of shown click-opened tooltips; return when empty (L) |
| J5.7 | `Utils/Theme/BitTheme.ts:718, 724-726, 744` | `includes` inside loops in `applyTheme` | `Set` (L; not hot) |
| J5.8 | `Utils/Theme/BitTheme.ts:1174-1205` | the opt-in `ThemeColorMeta` observer schedules a read on every body `style` change, every scroll lock included | keep the last custom-property signature of `body.style` and skip when unchanged (L) |

**Before moving any listener**: `BitEscapeClaimContractTests` pins the claim as the first keydown listener of the window,
and the manifest lists each script's listeners. A listener moved between scripts changes both.

**J5 status (2026-12-22): done in the working tree or dropped, not merged** (see PROGRESS.md, whose lines give the reason of each drop).

---

## J6. One delegated listener instead of a call per instance (M on Server page load)

A page of 100 tooltipped buttons, icons with keys, cards or lazy blocks makes 100 setup round trips at load.

| # | Where | Change |
|---|---|---|
| J6.1 | Tooltip: `BitTooltip.razor.cs:573` (setup + aria already merged into one call), 6 + 2 .NET handlers (R1.17) | show/hide and the delays in JS: toggle a class, call .NET only on a real transition and only when `OnShow`/`OnHide`/`OnToggle` or a bound `Shown` needs it; register on first `pointerenter`/`focusin` through the document listeners `ensureTooltipListeners` installs, keyed by a `data-` attribute. Keep the tooltip escape rules and `Utils.Tooltips.ts`'s claim behaviour |
| J6.2 | Prevent-keys and button-keys registrations: `BitCard.razor.cs:855`, `BitIcon.razor.cs:472`, `X/Flag/BitFlag.razor.cs:922`, `BitImage.razor.cs:952`, `BitDropdown.razor.cs:2018`, `BitMenuButton.razor.cs:883`, `BitSearchBox.razor.cs:937`, `_BitTimelineItem.razor.cs:42` (Timelines.ts already delegates Space) | a delegated document listener reading `data-*` markup, as `BitTag.ts` and `Timelines.ts` do; the owner calls `EnsureScriptAsync` in lazy mode (free after the first load). Needs `// bit-trim: markup ...` or owners, and manifest entries; document keydown listeners do not touch the window claim |
| J6.3 | Callout: `SyncAriaPopup` at load (`BitCallout.razor.cs:804` → `:1326`); `IsHoverDevice` per `OpenOnHover` callout (`:792`) | write the aria from the markup where it can be; cache the hover-device answer once per runtime |
| J6.4 | Observers: `Scripts/Observers.ts:18-57, 88`; BitLazy (`Utilities/Lazy/BitLazy.razor.cs:215-240, 281, 371`) makes a register call, an `IntersectionObserver` and a `DotNetObjectReference` per instance, plus an unregister call after reveal | one `IntersectionObserver` per `rootMargin` (a map from element to id) and one `ResizeObserver`; `OnIntersect` returns whether to keep observing so JS drops the registration itself |

**J6 status (2026-12-22): done in the working tree or dropped, not merged** (see PROGRESS.md, whose lines give the reason of each drop). All dropped: each is structural or low, and what is left travels in the batch of a component's first render.

---

## J7. Shared listeners and smaller items (L)

| # | Where | Change |
|---|---|---|
| J7.1 | Per-instance document listeners: Chart keydown with a `querySelector` and `:hover` match per keydown (`X/Chart/BitChart.ts:55`); RichTextEditor `selectionchange` and `fullscreenchange` (`X/RichTextEditor/BitRichTextEditor.ts:162, 171`); MarkdownEditor `selectionchange` and pointerdown capture (`X/MarkdownEditor/BitMarkdownEditor.ts:279, 303`); FileUpload's 8 document/window drag and paste listeners even with drop off (`BitFileUpload.ts:404-413`); CircularTimePicker's lifelong document pointermove (`BitCircularTimePicker.ts:102`); ResourceTimeline's `<head>` `MutationObserver` (subtree, characterData) and window resize per instance (`X/ResourceTimeline/BitResourceTimeline.ts:~478-495`) | one listener per script dispatching to registered instances, registered at setup (not as the script loads), or attached only while needed |
| J7.2 | Image hydration: `BitImage.razor.cs:1116-1169` - one `GetImageProgress` call plus a render per prerendered image | batch through a shared JS queue |
| J7.3 | Carousel cursor: `BitUtilsSetStyle` at `BitCarousel.razor.cs:2195, 2212` while `BitCarousel.scss:113` has `cursor: grab` | an `:active` rule or a class the JS drag toggles (goes away with J1.4) |
| J7.4 | TextRotator: the reduced-motion preference read through interop on every tick of every instance (`X/TextRotator/BitTextRotator.cs:254-266, 323-345`); the timer keeps ticking in a hidden tab | cache it and let JS notify on a `matchMedia` change (keep the per-tick read only while a `ForceAnimation` ancestor can flip it, `:331-334`); pause while hidden (`BitPageVisibility`) |
| J7.5 | AppShell scroll persistence: `JSON.stringify` of every position plus a `sessionStorage` write per scroll frame (`X/AppShell/BitAppShell.ts:346-373`) | a 150-250 ms trailing debounce; the `pagehide`/`visibilitychange` flush exists (`:400-401`) |

**J7 status (2026-12-22): done in the working tree or dropped, not merged** (see PROGRESS.md, whose lines give the reason of each drop).
