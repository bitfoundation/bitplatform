# Phase 2 - Render scoping

The single biggest source of wasted work. A render is wasted when it produces the same output, or output nobody can
see. This phase removes six kinds:

- renders and round trips after events that changed nothing (R1);
- item re-renders for a change elsewhere (R2);
- closed popups rendering their content (R3);
- forms re-rendering every input on any validation change (R4);
- explicit renders that double the automatic one (R5);
- cascades that re-render every subscriber on every render of their provider (R6).

Mostly independent of phase 1; the rows marked "F1" need `SkipEventRender()`. Paths are relative to
`src/BlazorUI/Bit.BlazorUI/Components/` unless they start with `X/` (`src/BlazorUI/Bit.BlazorUI.Extras/Components/`).
Line numbers are from `e1d44412a4`.

---

## Two framework facts every row depends on

**A. Leaving a handler off the element.** Use `default`, never `null`:

```razor
@{ var onKeyUp = OnKeyUp.HasDelegate ? EventCallback.Factory.Create<KeyboardEventArgs>(this, HandleOnKeyUp) : default; }
<input @onkeyup="onKeyUp" />
```

- A default `EventCallback` has no receiver and no delegate, and `RenderTreeBuilder.AddAttribute` writes nothing for it.
- `@onkeyup="@(cond ? Handler : null)"` compiles to `EventCallback.Factory.Create(this, null)`, which carries the
  component as its receiver (`RequiresExplicitReceiver`), so the attribute is still written and the event still
  dispatches.
- Precedents: `Utilities/Icon/BitIcon.razor:83-86`, `Inputs/ChoiceGroup/_BitChoiceGroupItem.razor:72-73`,
  `X/Flag/BitFlag.razor:105-110`, `X/Sortable/BitSortable.razor.cs:719`. `Utilities/CodeBlock/BitCodeBlock.razor:61`
  caches the callback in a field (`.razor.cs:52, 72`), which also saves the per-render delegate - prefer that.
- `Tests/Bit.BlazorUI.Tests/Performance/EventCallbackBindingTests.cs` pins it (phase 0): `: null` writes `blazor:onclick` and a click
  on it still renders the component; `: default` writes nothing.
- `@onX:preventDefault` and `@onX:stopPropagation` are attributes of their own and keep working with no handler bound
  (`X/FullCalendar/Views/DayWeekView/_BitFcWeekView.razor:128`, `X/DataGrid/_BitDataGridRow.razor:12`).

**B. When an explicit `StateHasChanged()` costs a render of its own.** Without `IHandleEvent`:

- called before the handler's first real `await`: merged with the automatic render - free;
- called after a real `await` (`await X; StateHasChanged(); }`): an extra render - the handler already renders at its
  first yield and when it completes;
- called on the parent from a child's handler (`_BitDropdownItem` → `BitDropdown.HandleOnItemClick`,
  `BitDropdown.razor.cs:1312`; `_BitDataGridCell` → `Grid.HandleCellKeyDownAsync`, `BitDataGrid.razor.cs:4888`): the
  child is the receiver, so that call is the parent's only render. **These stay.**

**C. Never make the end of a gesture conditional.** A `pointerup` / `pointercancel` bound only "while pressed" races the
render that binds it - a handler that awaits interop before the render loses the up, and a hold-to-spin never stops
(`BitNumberField.razor.cs:2031-2036` explains it). Bind the move conditionally; keep the end bound.

---

## R1. Bind a handler only when it is needed; skip the render when it changed nothing (H)

Two tools, in this order: don't bind (fact A); bind but skip (F1). Where `@onfocus` + `@onfocusin` (or `@onblur` +
`@onfocusout`) both run the same code on the same element, keep one and raise both callbacks from it.

| # | Component | Where | Today | Fix |
|---|---|---|---|---|
| R1.1 | Carousel | `Lists/Carousel/BitCarousel.razor:108-111, 177-182`; `.razor.cs:2115-2250` | wheel, pointermove/leave/up/cancel, mouseenter/leave and focusin/out always bound: every hover move and wheel tick over a carousel is a SignalR message plus a render (the handlers return early, `:2117, 2155`) | wheel only when `Wheel && !Disabled`; mouseenter/leave only when `AutoPlay && PauseOnHover`; pointermove only while `_isPointerDown`, ending the drag on `e.Buttons == 0`; **keep** pointerup/leave/cancel bound (fact C); focusin/out stay (`_focused` drives the buttons, `:769, 1653, 1663`) but skip their render (F1). The real fix is J1.4 |
| R1.2 | NumberField | `Inputs/NumberField/BitNumberField.razor:163`; `.razor.cs:2091-2097` | `@onwheel` always bound; acts only on Shift+wheel while focused, so page scrolling over a form of number fields round-trips per tick | bind only while `_hasFocus && !NoMouseWheel && !ReadOnly && !Disabled` (`_hasFocus` flips in a handler that renders); JS already blocks the default (`registerPreventShiftWheel`, `:1047`) |
| R1.3 | NumberField spin buttons | `BitNumberField.razor:109-111, 246-347`; `.razor.cs:2086` | pointerout/up/cancel on every hover exit, including onto the icon child | `pointerleave` instead of `pointerout`; keep up/cancel bound (fact C); skip the render in `HandleOnPointerUpOrOut` (F1) - `BitSpinPress` has no visible state |
| R1.4 | Spin buttons of DatePicker, DateRangePicker, TimePicker, Calendar | `BitDatePicker.razor:744-885` (`.razor.cs:3726`), `BitDateRangePicker.razor:718-923` (`:4175`), `BitTimePicker.razor:200-351` (`:2081`), `Inputs/Calendar/BitCalendar.razor:623, 654, 671, 701` (`:2752`) | same as R1.3: every hover exit re-renders the whole picker | same as R1.3 |
| R1.5 | Modal | `Surfaces/Modal/BitModal.razor:25`; `.razor.cs:1037-1048` | root `@onkeydown` only reports `OnEscapeKeyDown`; dismissal already goes through JS `watchEscape` → `OnEscape` (`:1067`). Every key typed in a form inside re-renders the modal | bind only when `OnEscapeKeyDown.HasDelegate \|\| ModalParameters?.OnEscapeKeyDown.HasDelegate` - **not** `_params.OnEscapeKeyDown`, which is always the composed callback (`:696`); call `_escapeVerdict.Reset()` when the binding turns on (an untaken verdict is overwritten by the next press, `Utils/BitEscapeVerdict.cs`) |
| R1.6 | Panel | `Surfaces/Panel/BitPanel.razor:21`; `.razor.cs:963-987` | the .NET keydown **is** the dismissal (through `setupEscapeGuard`), so it cannot simply go | now: bind only while `IsOpen && !Disabled && (!NoDismissOnEscape \|\| OnEscapeKeyDown.HasDelegate)`, skip the render for other keys (F1), drop the trailing `StateHasChanged()` at `:986` (fact B). Then: Modal's split - JS `OnEscape` dismisses, `@onkeydown` only reports - moving `setupEscapeGuard`'s `defaultPrevented` and IME checks (`Utils.EscapeSurfaces.ts:324-349`) with it; touches `BitEscapeClaimContractTests` and `BitSurfaceKeyPropagationContractTests` |
| R1.7 | Callout | `Surfaces/Callout/BitCallout.razor:19, 86`; `.razor.cs:919-952` | root and content `@onkeydown` always bound: every key typed in an anchor (a TextField) round-trips while the callout is closed | root: bind only when `EscapeClaim is not null` (`:915`) - the binding then appears in the same render as `data-bit-esc`, so claim timing is unchanged; content: only when `EscapeClaim is not null && !_escapeRegistered`; drop the trailing renders at `:931, 948` |
| R1.8 | TextField | `Inputs/TextField/BitTextField.razor:63-69, 106-112`; `.razor.cs:1483-1562` | click, keyup, keydown, focus+focusin, blur+focusout always bound; click and keyup only forward | click/keyup only with a delegate; keydown only when `OnKeyDown`/`OnEnter`/`OnEscape` has a delegate or `ClearsOnEscape` (`:1306`); one focus and one blur handler raising both callbacks |
| R1.9 | SearchBox | `Inputs/SearchBox/BitSearchBox.razor:65-67`; `.razor.cs:1167, 1181, 1188` | click, keyup, focus forward only; focus and focusin both bound | as R1.8 |
| R1.10 | Checkbox, Toggle | `Inputs/Checkbox/BitCheckbox.razor:98-101` (`.razor.cs:739-745`); `Inputs/Toggle/BitToggle.razor:51-55` (`:756-762`) | four focus/blur handlers that only forward | only with a delegate |
| R1.11 | DatePicker, DateRangePicker, TimePicker, CircularTimePicker | field input binds focus and focusin, both setting `_hasFocus` and resetting the builders: `BitDatePicker.razor:56, 61` (`.razor.cs:1892, 1912`), `BitDateRangePicker.razor:51, 53` (`:1971, 1991`), `BitTimePicker.razor:64, 68` (`:1207, 1227`), `BitCircularTimePicker.razor:40, 44` (`:935, 955`) | two renders per focus | one handler |
| R1.12 | DateRangePicker hover | `Inputs/DateRangePicker/BitDateRangePicker.razor:342, 406`; `.razor.cs:3663-3675` | pointerenter on every day cell, pointerleave on the grid | bind only while a preview is possible (`StartDate` set, `EndDate` null); skip when `_hoveredDate` is unchanged, and the leave when it is already null |
| R1.13 | TimePicker, CircularTimePicker wheel | `BitTimePicker.razor:225, 280, 333` (JS already filters Shift/focus/enabled, `TimePicker/BitTimePicker.ts:51-60`); `BitCircularTimePicker.razor:273-275` | wheel on every page scroll; dial focus/blur render although only the wheel handler reads `_clockHasFocus` (`.razor.cs:2007`) | TimePicker: bind wheel only when `_focusedUnit == unit && IsWheelSpinEnabled`; Circular: wheel only when `_clockHasFocus && IsWheelSpinEnabled`, focus/blur only when `IsWheelSpinEnabled` |
| R1.14 | OtpInput | `Inputs/OtpInput/BitOtpInput.razor:100, 102`; `.razor.cs:966-1001` | one render per focusin/out without focused styling, two with it and `Sequential` | focusin only when `HasFocusedStyling \|\| OnFocusIn.HasDelegate \|\| (Sequential && !IsReadOnly)`; focusout only when `HasFocusedStyling \|\| OnFocusOut.HasDelegate`; reset `_inputFocusStates` when `HasFocusedStyling` flips |
| R1.15 | Callout hover | `BitCallout.razor:20-21, 87-88`; `.razor.cs:954-992` | mouseenter/leave always bound; an opening hover renders three times | bind only when `OpenOnHover` (not `HoverDriven`, which resolves later); drop the explicit renders at `:970, 991` |
| R1.16 | DropMenu hover | `Navs/DropMenu/BitDropMenu.razor:8-9, 104-105`; `.razor.cs:814-853` | mouseenter/leave always bound | only when `OpenOnHover`; drop the trailing renders at `:811, 830, 852` |
| R1.17 | Tooltip | `Surfaces/Tooltip/BitTooltip.razor:18-24, 48-51`; `.razor.cs:636-1015` | 6 + 2 handlers per tooltip; a delayed show renders three times | now: no root handler while `IsControlledExternally` (`:90`); keydown only when `ShowOnClick \|\| HideOnClick \|\| Shown`. Real fix: J6 (show/hide in JS) |
| R1.18 | Swiper | `Lists/Swiper/BitSwiper.razor:23-27` | keydown always bound (every key typed in an input on a slide round-trips); mouseenter/leave and focusin/out without the autoplay options that read them | keydown only when `!NoKeyboard && !Disabled`; mouse only when `AutoPlay && PauseOnHover`; focus only when `AutoPlay && PauseOnFocus` |
| R1.19 | Image | `Utilities/Image/BitImage.razor:25-27, 33-35` | click, keydown, keyup always bound (both images) | only when `_isClickable` (`.razor.cs:102`); load/error/animationend stay |
| R1.20 | Link | `Utilities/Link/BitLink.razor:110, 135`; `.razor.cs:453` | `@onclick` on every link: one dispatch and a link render per click (navigation itself is not delayed) | only when `OnClick.HasDelegate \|\| isHash` |
| R1.21 | Button, ActionButton | `Buttons/Button/BitButton.razor:169, 193` (`.razor.cs:908`); `Buttons/ActionButton/BitActionButton.razor:105, 129` | `@onclick` always bound | only when `OnClick.HasDelegate \|\| AutoLoading \|\| (Draggable && (Float \|\| FloatAbsolute))` (ActionButton: the delegate) |
| R1.22 | Persona | `Notifications/Persona/BitPersona.razor:92-93`; `.razor.cs:1392-1416` | `@onload` on every avatar, plus explicit renders | only with `ShowInitialsUntilImageLoads \|\| OnImageLoad.HasDelegate`; drop the explicit renders at `:1397, 1413` |
| R1.23 | Rating | `Inputs/Rating/BitRating.razor:98, 162`; `.razor.cs:937-995` | bubbling `mouseover` per child; returns early with no preview and no listener (`:952`) but renders | not bound when `Disabled \|\| ReadOnly \|\| (NoHoverPreview && !OnHoverChange.HasDelegate)`; `mouseenter` per item; skip when `_hoverValue` is unchanged |
| R1.24 | SnackBar | `Notifications/SnackBar/BitSnackBar.razor:58-65`; `.razor.cs:1724-1849` | `HandlePointerDown` only sets `_pointerInput`, which no markup reads; hover start returns when `!PauseOnHover` | keyup/pointerdown only when `IsClickable(item)`; pointerenter only when `PauseOnHover`; the rest with R2.8 |
| R1.25 | Nav focus | `Navs/Nav/_BitNavChild.razor:190`; `.razor.cs:114` | focusin sets `Nav._focusedItem`, which no markup reads; re-renders the focused child's subtree | skip the render (F1); check `_BitNavBarChild.razor:10, 36` for the same |
| R1.26 | TagsInput drag | `Inputs/TagsInput/BitTagsInput.razor:164-168`; `.razor.cs:2644-2763` | dragenter fires for any drag passing over, files included | dragenter only while `_draggingTagIndex >= 0`; drop only when `AllowReorder` |
| R1.27 | Accordion | `Surfaces/Accordion/BitAccordion.razor:150-151` | render already skipped (`.razor.cs:18, 652-659`); only the focusin/out round trip per Tab is left | ask JS `contains(document.activeElement)` at collapse time instead |
| R1.28 | DatePicker time inputs | `BitDatePicker.razor:763, 815, 868`; `.razor.cs:3576-3580` | `@onfocus` only resets a typing counter the markup never reads | skip the render (F1) |
| R1.29 | Pivot tabs | `Navs/Pivot/BitPivotItem.razor:24` | dragenter on every tab | only when `_IsReorderable` |
| R1.30 | Extras | DataGrid cells and rows, FullCalendar slots and cells, CommandPalette rows, Chart elements and legend, PhoneInput | see `05-extras.md`: X1.2, X3.1, X3.5, X5.1, X2.2, X7.8 | |

**R1.19-R1.22 status (2026-12-21): implemented in the working tree, not merged** (see PROGRESS.md). Image as written.
Link, Button and ActionButton also keep the handler where `PreventDefault`, `StopPropagation` or a suppressed default
asks for one - Blazor applies those directives only while a click handler is bound in the page - and Link and
ActionButton in a subclass, which may override the protected handler; the drag condition of the Button changes nothing
without an `OnClick`, so it is left out. Persona as written; its two renders were the event's own render already.
Recorded in `BreakingChanges.md` for bUnit tests clicking such an element.

**R1.3-R1.18, R1.23-R1.26, R1.28, R1.29 status (2026-12-22): implemented in the working tree, not merged; R1.27 dropped**
(see PROGRESS.md for the reason and for where R1.17, R1.23 and R1.24 differ from the table). R1.6's second half, the
dismissal moved to the script, is not made.

**Tests.** Per row, a bUnit `RenderCount` for the event, both binding states (bound / not bound, fact A), and the
existing behaviour tests. Escape rows also run `BitEscapeClaimContractTests`, `BitSurfaceKeyPropagationContractTests`,
`BitEscapeClaimBrowserTests` and `BitNestedSurfaceEscapeBrowserTests`.

---

## R2. Item sub-components render only when their item changed (H)

**Pattern.** The item takes the parent and the `TItem` (reference types, always "changed") and has no `ShouldRender`,
so every parent render re-renders every item. Give the parent a version (`_itemsVersion`, `_selectionVersion`, or one
`_renderVersion`) bumped wherever item-visible state changes; pass it with per-item primitives (`IsSelected`,
`IsDisabled`, `IsActive`, an index); the item's `ShouldRender` compares them and records them as it renders. Precedents:
`X/Sortable/_BitSortableItem.cs:27-37` (item + template + version), `X/Dashboard/_BitDashboardWidgetGate.cs:83-106`
(a bare `IComponent` gate, tested by `BitDashboardTests.cs:179` with `RenderCount`),
`X/ResourceTimeline/_BitResourceTimelineRenderGate.cs:14-31`. Where the item classes derive from `ComponentBase`, F2.4's
light base is their home.

| # | Item component | Notes |
|---|---|---|
| R2.1 | `Inputs/Dropdown/_BitDropdownItem.razor(.cs)` | No `@key` in the loop (`BitDropdown.razor:760-763`; Virtualize templates `:787, 802`): add `@key="item"`. **Worse than the draft said:** with the Options/ChildContent API, `OnParametersSet` calls `RefreshOptions()` (`BitDropdown.razor.cs:1248-1258`, from `:1945`), pushing a render into every option on every dropdown pass - run it only when something the options render from changed. Pass `isSelected`, `isDisabled`, `isCommitTarget` in; `GetItemWrapperCssClasses` (`:1315-1337`) recomputes them with a `StringBuilder` per item - an overload taking the three flags returns one of 8 constant strings. See also C1 Dropdown (caches dropped per pass) |
| R2.2 | `Navs/Nav/_BitNavChild.razor(.cs)` | `.razor.cs:19-31`. Recursive: only the old and new selection, their ancestors and the toggled branch need to render |
| R2.3 | `Inputs/ChoiceGroup/_BitChoiceGroupItem.razor(.cs)` | `.razor.cs:9-14`; key `$"{UniqueId}-{i}"` (`BitChoiceGroup.razor:82`) is positional and allocates, though options reorder (`.razor.cs:449`): `@key="item"` |
| R2.4 | `Buttons/MenuButton/_BitMenuButtonItem.razor` | per-item attribute dictionaries and `EventCallback`s allocated per render whenever the menu has a submenu (`:79-96`) - create them once per item instance; recursive children keyed by `i.ToString()` (`:256`); with R3.4 |
| R2.5 | `Lists/Timeline/_BitTimelineItem.razor(.cs)` | `BitTimeline.razor:26` falls back to `$"{UniqueId}-{i}"` (`.razor.cs:314-317`): use the item as the key |
| R2.6 | `Inputs/FileUpload/_BitFileUploadItem.razor.cs` | `:28-29`. Progress renders are already throttled to 300 ms (`BitFileUpload.razor.cs:37, 1199-1206`), but each tick renders every row, finished ones included: snapshot status, uploaded size and message |
| R2.7 | `Buttons/ButtonGroup/_BitButtonGroupItem.razor` | lambdas per render at `:25-26, 45-46` → method groups / cached callbacks |
| R2.8 | SnackBar items (inline, `BitSnackBar.razor:58-65, 112`) | extract an item component so an event re-renders one item |
| R2.9 | Carousel/Swiper slides | `ChildContent` under `<CascadingValue IsFixed>` re-renders every slide on each root render (`BitCarousel.razor:203-205`, `BitSwiper.razor:129-131`): host it in a tiny internal component that renders only when the fragment reference changes. (The `InternalIsCurrent` setters already defer to the parent's batch, `BitCarouselItem.razor.cs:70-131`.) |
| R2.10 | `Navs/NavBar/_BitNavBarItem.razor.cs:15-17` | new: no `ShouldRender`; `BitNavBar.razor:19, 21` uses `_items.Select((item, idx) => ...)` and `idx.ToString()` keys; `_BitNavBarChild` / `_BitNavItemContainer` take `ChildContent` |
| R2.11 | `Inputs/TagsInput` chips | new: no `@key` (`BitTagsInput.razor:135-178`) though chips reorder and are removed; removing the first chip re-renders every later chip and moves each `@ref`. `@key=tag` when `Duplicates` is false, else (tag, occurrence); the focus restore relies on `_tagRefs[index]` (M risk) |
| R2.12 | Extras | DataGrid rows/cells (X1.1), AccordionList items (X5.2), Chart primitives (X2.2), CountryPicker/TimeZonePicker rows (X5.5), PdfViewer page slots (X7.4) - see `05-extras.md` |

**Tests.** A parent re-render with nothing changed renders 0 items; a selection change renders exactly the old and the
new item.

**R2.4 status (2026-12-21): the dictionaries implemented in the working tree, not merged** (see PROGRESS.md). A row's
pointer and key handlers are three dictionaries made once per row rather than on each render. The per-row gate and the
`i.ToString()` keys are open.

**R2 status (2026-12-22): done in the working tree or dropped, not merged** (see PROGRESS.md, whose lines give the reason of each drop). A gate compares what the item draws: the item, its flags and a version of the parameters of the list, so a template that reads the page is drawn with each of the page's renders.

---

## R3. Popups render their content only while open (H)

Keep the container element and its id; leave out only its children. The aria references of Dropdown and DatePicker
already point at the popup only while it is open (`BitDropdown.razor:108, 154, 311-313, 610-612`;
`BitDatePicker.razor:50, 76`), so nothing dangles. **Render the content before the JS toggle** that positions it, as
`BitCallout` does (`NeedsContentRender`, `BitCallout.razor.cs:1022, 1216, 1505-1509`). Precedents for dropping content
after close: `BitCollapse.razor.cs:130`, `BitDialog.razor.cs:1374`, `BitModal.razor.cs:1256`.

| # | Component | Where | Today | Fix |
|---|---|---|---|---|
| R3.1 | DatePicker | `Inputs/DatePicker/BitDatePicker.razor:162-440`; `ShowDayPicker` (`.razor.cs:4101`) ignores `IsOpen` | day grid, time picker, month/year grids always rendered | render the grid while `IsOpen \|\| Standalone`, or during the close transition |
| R3.2 | DateRangePicker | `BitDateRangePicker.razor:144, 207`; `.razor.cs:4222` | 84+ cells always | same |
| R3.3 | Dropdown | `Inputs/Dropdown/BitDropdown.razor:496, 760-763` | every item while closed | keep `#_scrollContainerId`, drop its children. **Blocked first (found 2026-12-17):** `OpenCallout` calls `Callouts.toggle` right after setting `IsOpen`, with no render between them when nothing it awaits yields, so the script would size and place the callout around an empty list. Move the toggle after the render that adds the items (`OnAfterRenderAsync`), then drop them while closed. The Options API cannot drop its `ChildContent`: the options register themselves from it |
| R3.4 | MenuButton | `Buttons/MenuButton/BitMenuButton.razor:211-238`, `_BitMenuButtonItem.razor:256` | the whole menu and submenu tree | same; with R2.4 |
| R3.5 | TimePicker, CircularTimePicker | `BitCircularTimePicker.razor:296-343`; TimePicker's spin inputs | new: callout and dial rendered while closed (12-24 number spans) | same |
| R3.6 | DropMenu | `Navs/DropMenu/BitDropMenu.razor.cs:254, 1101-1106` | `LazyRender` false by default, and it means "render on first open, then keep" - it never drops content | default lazy, and drop after the close transition unless kept mounted |
| R3.7 | Callout | `Surfaces/Callout/BitCallout.razor:101`; `.razor.cs:297, 1505` | `LazyRender` false by default; content kept after close | default `LazyRender` true, or drop after close unless kept mounted (Panel's `KeepMounted`) |
| R3.8 | Tooltip | `Surfaces/Tooltip/BitTooltip.razor:56`; `.razor.cs:236, 521` | `LazyRender` false by default | default true |
| R3.9 | Extras | NotificationCenter's closed panel (X7.9), PhoneInput's country list (X7.8), PopConfirm (negligible) | see `05-extras.md` | |

**Behaviour change.** R3.6-R3.8 change a default: content of a closed DropMenu, Callout or Tooltip is not in the DOM;
an input inside keeps no state across closes and `@ref`s are null while closed. Entry in `BreakingChanges.md` (11.3.0
section, or the next major), maintainer sign-off (`PLAN.md`, open question 2). R3.1-R3.5 change no public default, but
check every test that queries popup content while closed.

**R3.1, R3.2, R3.4, R3.5 status (2026-12-20): implemented in the working tree, not merged** (see PROGRESS.md). One
internal helper, `Components/BitPopupContent.cs`, does it for all five components: the markup asks `Draw(open)` around the
content, `OnAfterRenderAsync` calls `AfterRender()`, and the `ToggleCallout` of each awaits `RenderAsync` before an
opening, which renders the content if the last render left it out and completes once that render is in the page - the
render-before-toggle of the plan, for every way of opening (a click, a key, `IsOpen` from outside, `OpenAt`). A closed
popup keeps its content for a second from the first render that sees it closed (a responsive panel's exit transition,
and a parent render on the close that comes before the script has hidden the popup) and drops it with the first render
after that. Left out while closed: the DatePicker's and DateRangePicker's group (grids, time pickers, presets, actions),
the TimePicker's time inputs and actions, the CircularTimePicker's toolbar, the numbers and hand of its dial and its
actions - the dial element itself stays, empty and pointing at no number, since its script listens on it from the first
render - and the items of a MenuButton of the Items API (the Options and ChildContent APIs register their options from
their content, so it stays). The callouts, dialogs and menus stay with their ids; the header and footer templates stay.
A parent re-render of a closed picker or menu costs 1.3-1.9 KB instead of 4.5-67 KB. An opening waits for its render on
Server - one round trip more before the callout shows, unmeasurable on localhost. Entry in `BreakingChanges.md`: a
script, a test or an `@ref` that reads the content of a closed one finds nothing.

**R3.3 status (2026-12-22): done in the working tree or dropped, not merged** (see PROGRESS.md, whose lines give the reason of each drop). The items are added by the render that opens the callout, and the script places it after that render. R3.6-R3.8: the defaults stay (`PLAN.md`, question 2); `BitPopConfirm` and `BitNotificationCenter` turn `LazyRender` on for their own content.

---

## R4. Forms and validation (H for large forms)

1. **`Inputs/BitInputBase.cs:696-701` - `OnValidateStateChanged` renders unconditionally.** With
   `DataAnnotationsValidator`, every field change raises it, so a 30-field form re-renders 30 inputs per change (per
   keystroke for immediate fields). The change detection already exists: the `ValueInvalid` setter (`:358-368`), the
   `FieldValidationMessage` setter (`:397-408`), `UpdateFieldCssClass` (`:765-776`) and the aria-invalid add/remove
   (`:727-741`) each return early when nothing changed. Set a `_validationRenderNeeded` flag in those four places and
   render only when it is set.
2. **`BitInputBase.cs:713, 719` - messages enumerated twice** (`.Any()`, then `string.Join` over `.Where`), and again on
   every parameter pass (`:301`). One pass with a first-hit check.
3. **Per pass and per render.** `UpdateValidationAttributes` also runs every pass (`:301`); `ShouldRender` calls
   `UpdateFieldCssClass` → `EditContext.FieldCssClass` (`IsModified` + `GetValidationMessages`) every render
   (`:349-353`, deliberate: `MarkAsUnmodified` raises no event). Keep the per-render read, but skip it when
   `EditContext` is null or `NoValidate`, and avoid the iterator allocations.
4. **Splatted-attribute scans (L).** `TryFindAttribute` (`BitComponentBase.cs:607-640`) now returns at once for a null
   or empty dictionary, so the common case is free. With attributes splatted, Checkbox scans 14 times per render
   (`BitCheckbox.razor:11-77`), NumberField 10, TextField 6: an `OrdinalIgnoreCase` lookup keyed on the dictionary
   reference plus `Count`, keeping "last spelling wins".

**Tests.** A form of 20 inputs: one field change renders one input (`RenderCount`). The validation tests and
`BitFormInputsBrowserTests` stay green.

**R4.3, R4.4 status (2026-12-22): done in the working tree or dropped, not merged** (see PROGRESS.md, whose lines give the reason of each drop). Both dropped.

---

## R5. Redundant renders (M)

| # | Where | Fix |
|---|---|---|
| R5.1 | Nav `OnLocationChanged` (`Navs/Nav/BitNav.razor.cs:697-705`) | `SetSelectedItem` (`:569-579`) already renders on a change; drop the trailing `StateHasChanged()` (`:704`), which re-renders the whole nav on every navigation |
| R5.2 | NavBar `OnLocationChanged` (`Navs/NavBar/BitNavBar.razor.cs`, `SetSelectedItemByCurrentUrl` `:868-885`) | have it return whether anything changed; drop the trailing `RefreshOptions(); StateHasChanged();` otherwise |
| R5.3 | Nav `RefreshOptions` (`BitNav.razor.cs:850-859`, from `OnParametersSet` `:445` and 6 more sites) | an option whose parameters are all primitives is **not** re-rendered by the new `ChildContent` (the comment at `:443-444` is right); call it from `OnParametersSet` only when a nav-level parameter the options read changed (snapshot or version) |
| R5.4 | Carousel navigation (`BitCarousel.razor.cs:1856-1858, 1931`) | the `Task.Delay(50)` is what gives the slide transition its starting frame - do **not** just remove it. One JS call that places the slides, forces layout and sets the end transforms; failing that, an `OnAfterRenderAsync` continuation instead of the timer (on Server 50 ms does not even guarantee separate frames) |
| R5.5 | CircularTimePicker drag (`.razor.cs:665-676, 1743`) | JS is already one call per frame (`BitCircularTimePicker.ts:24-27`); make `UpdateTime`/`SetX` report a change and render only then |
| R5.6 | DropMenu `Open()`/`Close()`/`Toggle()` (`.razor.cs:421-458`) | render only when the state flipped |
| R5.7 | Dialog dismiss shake (`Surfaces/Dialog/BitDialog.razor.cs:1231-1255`) | two renders around a `Task.Delay`; alternate the class 1↔2 as Modal's `Bounce()` does (`BitModal.razor.cs:1160-1163`), or clear it from JS `animationend` |
| R5.8 | Splitter drag start/end (`Surfaces/Splitter/BitSplitter.razor.cs:532-588`, class `:716`; JS toggles it, `BitSplitter.ts:961-973`) | call .NET only with `OnResizeStart`/`OnResizeEnd` listeners. Caveat: `_isDragging` in the builder is what stops a .NET render mid-drag from overwriting the class JS added - keep it in the builder, drop only the renders |
| R5.9 | SearchBox open delay (`Inputs/SearchBox/BitSearchBox.razor.cs:1965, 1221, 1244`) | a pending flag, render, open from `OnAfterRenderAsync` |
| R5.10 | Header/Footer reveal (`Layouts/Header/BitHeader.razor.cs:522-564`, `BitFooter.razor.cs:380-416`) | one render per transition (JS reports transitions only). Without `OnRevealChanged`/`OnScrolledChanged`, let JS toggle the class - same overwrite caveat as R5.8 |
| R5.11 | Icon `OnClick` with `[ResetClassBuilder]` (`Utilities/Icon/BitIcon.razor.cs:228-229`) | a capturing lambda in the parent is a new delegate per render, so the classes rebuild on every parent render: drop the attribute and reset in `OnParametersSet` only when `HasDelegate` flips |
| R5.12 | Explicit `StateHasChanged()` after an `await` in the component's own handler (fact B): `Navs/Pivot/BitPivot.razor.cs:1364` (an arrow key renders four times) and `:1742`, `Buttons/ButtonGroup/BitButtonGroup.razor.cs:965`, `Inputs/ColorPicker/BitColorPicker.razor.cs:1579`, `Inputs/FileInput/BitFileInput.razor.cs:864`, `X/Chart/BitChart.razor.cs:1186`, plus the Panel, Callout and DropMenu lines in R1.6, R1.7, R1.15, R1.16 | remove the trailing call |

**R5.1, R5.12 status (2026-12-21): implemented in the working tree, not merged** (see PROGRESS.md). R5.1 as written: a
navigation that leaves the selection where it was renders the nav no more. R5.12 as written for the six lines named
(the Panel, Callout and DropMenu ones go with their R1 rows): with a callback that yields, the ColorPicker's switch
renders 2 times instead of 3, the Pivot's arrow key 5 instead of 7, the ButtonGroup's 9 instead of 12, the Chart's
legend click 2 instead of 3.

**R5.2-R5.11 status (2026-12-22): done in the working tree or dropped, not merged** (see PROGRESS.md, whose lines give the reason of each drop).

---

## R6. Cascades that notify on every render (M-H)

A `CascadingValue` that is not `IsFixed` notifies every subscriber whenever the provider renders and the value "may
have changed" - always, for a class. So a provider render re-renders every subscriber, however deep.

| # | Where | Fix |
|---|---|---|
| R6.1 | `Utilities/CascadingValueProvider/BitCascadingValue.cs:63-67` - the overloads default `isFixed` to false; `BitCascadingValueProvider.cs:67-87, 150-195` collects values and builds a closure per value on every render | default service-like values to fixed, or document it prominently; cache the nested fragment chain. A default change goes in `BreakingChanges.md`. Precedent for skipping a re-cascade: `Utils/Params/BitParams.cs:101-108` |
| R6.2 | `X/FullCalendar/BitFullCalendar.razor:4`, `.razor.cs:428-440` | cascades `State`, `Strings`, the notifier, the color scheme and `Settings` unfixed, plus a new `BitFcParts` each render, so every calendar render re-renders every `_BitFc*` view, cell and event block. Mark the stable objects fixed, cache `BitFcParts`, notify the parts that changed (X3.6) |
| R6.3 | `X/AppShell/BitAppShell.razor:28` | same check |
| R6.4 | `Bit.BlazorUI.AI/.../Chat/BitAiChat.razor:7-9` | see `06-ai.md`, A1 |

**R6 status (2026-12-22): done in the working tree or dropped, not merged** (see PROGRESS.md, whose lines give the reason of each drop).
