# Phase 4 - Core component work items

What remains per component once phases 1-3 are in: per-render recomputation to cache, algorithms to fix, allocations to
drop. Items covered by R1-R6 or J1-J7 are referenced, not repeated. Most items are an afternoon; group them by
component into one PR.

**How the builders work now.** `ElementAttributeBuilder` caches its value until `Reset()`, and every core component
registers one `BitCssParts` method per builder. So "class/style built per render" items of the draft are done; what is
left is per-render work **outside** the builders - helper methods called from markup, per item.

General rules for this phase:

- **Compute once per render, not per item.** Hoist values that are the same for every item (today, the selection, the
  min/max dates, the active item, the chevron icon CSS) into locals before the loop or into fields set when their
  inputs change.
- **Cache derived data on input change** - reference, version or count, or `[CallOnSet]` (the generator compares by
  `EqualityComparer<T>.Default`, `ComponentSourceGenerator.cs:278-293`) - never in every `OnParametersSet`.
- **No LINQ in markup loops; no `List<string>` + `string.Join` per item.** A fast path returning null or a constant
  string when no custom `Classes`/`Styles` are set; one builder otherwise.
- **O(1) lookups.** A `HashSet`/`Dictionary` instead of `List.Contains`, `Any`, `FirstOrDefault`, `IndexOf` per item.
- **Pass flags into helpers.** A helper called per item that re-derives `IsSelected`/`IsDisabled` (often through F4's
  reflection) takes them as arguments instead.

Paths are relative to `src/BlazorUI/Bit.BlazorUI/Components/`. Line numbers are from `e1d44412a4`. Impact: **H**, **M**,
**L**.

**Precedents to copy**: `EnsureValuesLookup`, `EnsureItemMaps`, the search cache by text and `_optionsVersion` and the
commit-target cache in `BitDropdown.razor.cs:1375-1530, 3170-3200, 4240-4256`; `BitDropdownOption.cs:113-140` (snapshot
compare before invalidating); `[CallOnSet]` lookups in `BitDateRangePicker.razor.cs:384-431`; `BitOtpInput.razor.cs:782,
875-879, 919` (precomputed ids, null fast paths); `BitChoiceGroup.razor.cs:29-34` (`field ??=` lazy ids); the static
variant cache in `BitText.cs:768-776`; `_AriaCurrentMap` in `_BitNavChild.razor.cs:238`; `_hasSubmenus` cached on items
change (`BitMenuButton.razor.cs:718, 831`); `MarkSelectionDirty` (`BitNav.razor.cs:589-592`); the current URL normalized
once per navigation (`Navs/BitNavUrlMatcher.cs:167-189`); memoized attributes and stable callbacks in
`BitModal.razor.cs:76-93`.

---

## C1. Inputs

### Calendar, DatePicker, DateRangePicker (H)

1. **Time-zone work per day cell.**
   - DatePicker (`BitDatePicker.razor:400-414`): `IsSelectedDate` (`.razor.cs:3075`) converts; `GetDayButtonCss`
     (`:2938-2994`) converts again, calls `IsInRenderedMonths` twice (a loop over every rendered month with
     `Calendar.GetYear`/`GetMonth`) and `GetToday()` (`DateTimeOffset.Now` + a convert, `:3109-3117`); `IsDayDisabled`
     (`:3092-3106`) reads `Min/MaxSupportedDateTime` and runs `IsWeekDayOutOfMinAndMaxDate` (two more converts,
     `:2859-2874`). The razor computes `today` once (`:189`) and the helpers ignore it.
   - Calendar (`BitCalendar.razor:236-276`): `IsInMonth` three times per cell (`:237, 247`, `.razor.cs:1903`); `GetToday`
     per cell (`.razor.cs:1924, 2041`).
   - DateRangePicker (`BitDateRangePicker.razor:399-413`): `IsBetween`, `IsStart`, `IsEnd` each convert
     (`.razor.cs:3947-3970`), and `GetDayButtonCss` repeats them (`:3780+`).
   - **Fix:** before the grid, a render-scoped struct holding today, the selection in the local zone, the hover range,
     the min/max bounds and the pane's first and last day; the helpers compare plain `DateTime`s.
2. **Per-cell strings and handlers.** `GetDayAriaLabel` (`BitDatePicker.razor.cs:3066`; `BitCalendar.razor.cs:2634-2647`
   with a `string.Join` over LINQ for events; inline in DateRangePicker `:412`), `GetDayButtonId` (`:3153`), two
   `StringBuilder`s in `GetDayButtonCss`, two closures per cell (three in DateRangePicker). **Fix:** cache labels and ids
   per displayed month, rebuilt when the view, culture or events change; optionally one delegated keydown on the grid
   reading the cell from a `data-` attribute.
3. **Lookups rebuilt every pass.** `BitCalendar.razor.cs:825-832` (`BuildEventsLookup`: `GroupBy`/`OrderBy`/`ToDictionary`,
   `:2011-2019`) and `BitDatePicker.razor.cs:1376-1383`. **Fix:** `[CallOnSet(nameof(BuildDatesLookups))]` /
   `[CallOnSet(nameof(BuildEventsLookup))]` on `Events`, `DisabledDates`, `HighlightedDates`, `DisabledDaysOfWeek`, as
   DateRangePicker already does.
4. **Icons (L).** 14 `BitIconInfo.From(...).GetCssClasses()` per render in Calendar, 19 in DatePicker
   (`BitDatePicker.razor:5-23`), 20 in DateRangePicker: compute when the icon parameters change (or F5.1).
5. **`style="@style @Styles?.DayButton"`** per cell (`BitDateRangePicker.razor:413`): fold `Styles.DayButton` into
   `GetDayButtonCss` as DatePicker does (`BitDatePicker.razor.cs:2990`).
6. **Side note (correctness).** Calendar (`BitCalendar.razor.cs:2021-2026`) and DateRangePicker (`:3036-3041`) convert
   `DisabledDates`/`HighlightedDates` through the time zone; DatePicker deliberately does not (`:3082-3089`). Align them
   while doing 1-3.

Plus R1.4, R1.11, R1.12, R1.28, R3.1, R3.2.

### TimePicker, CircularTimePicker (M)

- **Dial numbers** (`BitCircularTimePicker.razor:296-343`; `.razor.cs:1161-1243`): per number a `StringBuilder` + a
  `FormattableString` transform (`GetNumberStyle`), a `StringBuilder` class (`GetNumberClass`), an id interpolation, and
  `IsSelectable` up to three times. **Fix:** a static `string[12]` of transforms, one `IsSelectable`/`IsSelected` per
  number, null fast paths.
- Plus R1.4, R1.11, R1.13, R3.5, R5.5.

### Dropdown (H)

1. **Item caches dropped on every pass (new, H).** `OnParametersSet` calls `ResetItemCaches()` unconditionally
   (`BitDropdown.razor.cs:1238-1246, 1942-1955`) - the search result, positions, display items, commit target - and
   sets `_valuesLookup = null`, so every parent render re-runs the search (maybe an app's `SearchFunction`),
   `EnsureItemMaps` and the `HashSet`. `BitDropdownOption.OnParametersSet` (`BitDropdownOption.cs:113-140`) compares
   fields precisely to avoid exactly that. **Fix:** reset only when `Items` (reference or count), `SearchFunction`,
   `SearchMode`, `SearchIgnoreDiacritics`, `NameSelectors`, `HideSelectedItems` or `ValueComparer` change; rebuild the
   values lookup when `Values` changes (reference or count). Risk M: an in-place mutation keeping the count is missed -
   keep a count check and document it.
   **Done in the working tree (2026-12-17)**, with the maintainer's decision on in-place edits:
   - `ItemsInputs` decides when the caches reset, `ItemsRenderInputs` when the items render (with R2.1).
   - `RefreshItemsAsync()` re-reads `Items`/`Values`.
   - A `Values` that is not a collection is still re-read every pass.
   - `BreakingChanges.md` 12.0.0 has the entry.
   - Tests: `BitDropdownItemGateTests`.
2. **Diacritics per render.** `GetHighlightIndex` (`:3140-3162`) calls `RemoveDiacritics` per visible item per render;
   `IsItemTextMatch` (`:3123`) per item per search. Cache the folded text per item per options version.
3. **Search keystroke** (`HandleOnSearchBoxInput`, `:2853-2866`; bound with `@bind-value:get/:set`, `BitDropdown.razor:552-554`):
   skip the render (F1) unless the clear button (`_searchInputText.HasValue()`, `:566`) or the min-length hint flips;
   the debounced search renders.
4. **Small (L).** `_selectedItems.Take(...)` in markup (`BitDropdown.razor:182`) and LINQ in `GetOverflowItemsText`
   (`:4278-4281`); `GetItemCheckIconCss()` per option per render (`BitDropdownOption.cs:158`, `:1213-1216`) - once per
   render, passed in (or F5.1).
5. Plus R2.1, R3.3, F4.

### ListBox (M)

1. `IsSelected` (`Inputs/ListBox/BitListBox.razor.cs:403-409`) runs `Values?.Any` per item, again inside `TabStopIndex`'s
   `FindIndex` (`:390-399`): O(n·m) twice → a `HashSet<TValue>` per `Values` reference, like `EnsureValuesLookup`.
2. (L) `GetItemClass` (`:539-554`: a `List` + join), `GetItemStyle` (`:557-559`: an array + LINQ + join), `GetOptionId(index)`
   and a click closure per item (`BitListBox.razor:60-63`) → a fast path and one delegated handler.
3. (L) `RegisterOption`/`UnregisterOption` copy the list (`:288-302`); `SetItems` builds a LINQ key set (`:347-357`);
   `ReorderOptions` scans (`:319-340`) → append in place, rebuild the key set lazily, reorder through an id → item map.

### NumberField (M)

- About 10-17 formats per render: `GetInputValueAsString` (`.razor.cs:1335`), `GetPlainText` (three formats each,
  `:1367-1374`, from `.razor:171`), `GetAriaValueNow` (`:1268`), `GetAriaValueText` (re-running both, `:1299-1310`),
  `HasVisibleText` (`:1418`); `FormatValueAsString` boxes through `Convert.ToX` (`:1401-1411`). **Fix:** one cache keyed
  on `CurrentValue`, `_hasFocus`, `_uncommittedImmediateText`, `_plainTextSwappedInBrowser`.
- `RegisterPreventKeys` runs every `OnAfterRenderAsync` (`:979`) and allocates a `List` plus a joined string to compare
  (`:1016-1042`) → compare a flags tuple first (with J1.5).
- Plus R1.2, R1.3, F5.2.

### TextField (L-M)

`DescribedBy` → F5.2. Ghost text and auto-height → J3.4, J3.5. Mask → F5.5 (done 2026-12-21, with the layout of the
last value kept, which every render had made again). Plus R1.8. (The char count, R5.7 of the
draft, now renders only on a real change - dropped.)

### SearchBox (M)

1. `Highlight` folds every item per row per render (`.razor.cs:2152-2183`, `.razor:406`); the term is already cached
   (`FoldTerm`, `:1668-1679`) → fold per item when the suggestions or the term change.
2. Filtering folds every item per keystroke (`:1651-1662, 1830`) → cache folded items per `SuggestItems` reference.
3. `OnParametersSetAsync` re-filters the whole list just to `SequenceEqual` it (`:889-894`) → compare reference and count
   first.
4. (L) `_viewSuggestedItems.Select((t, i) => (t, i))` in markup (`.razor:373`) → a `for` loop.
5. Plus R1.9, R5.9.

### OtpInput (M)

`GetInputAriaLabel` does two `Replace` and two `ToString` per input (`.razor.cs:866-873`, `.razor:119`) → cache per
length; `GetAriaInvalid()` (`:847-852`) and `GetInputAriaDisabled()` give one answer for all inputs (`.razor:120, 123`) →
hoist. (Ids and the style/class fast paths are done.) Plus R1.14, S1.6.

### TagsInput (M)

- `GetSuggestions` per render (`.razor.cs:1432-1467`): copies the tags (`GetTags()`, `:1379`), builds a `HashSet`, runs a
  LINQ chain → cache per `Suggestions` reference, tags version and input text.
- `BuildTagClass` (`:1838-1874`): a 10-element array + LINQ + join per chip → a fast path. 10 delegates per chip
  (`.razor:158-170`) → cached callbacks.
- Plus R1.26, R2.11, F5.3.

### ChoiceGroup (M)

Per item: `GetItemContainerCssClasses` (`.razor.cs:949-994`, a `List` + join), `GetItemLabelCssClasses` (`:999`), two
style builders (`:921-946, 1194-1206`), the accessible name through LINQ (`:1028`); 28 `ChoiceGroup.GetX` calls per
item in `_BitChoiceGroupItem.razor`. **Fix:** F4, R2.3, and a per-item resolved-data cache refreshed when `Items`
changes.

### Slider (M)

The marks cache is cleared on **every** `OnParametersSet` (`_marks = null`, `.razor.cs:719-720`), so every parent render
rebuilds the marks with LINQ (`:1037-1067`), and every mark builds a 4-part style per render (`.razor:157-161, 382-387`).
**Fix:** invalidate only when `Marks`, `Min`, `Max`, `Step`, `ShowMarks`, `ShowMarkLabels` or the formatter change
(`[CallOnSet]`); precompute each mark's position style at build time.

**Status (2026-12-21): implemented in the working tree, not merged** (see PROGRESS.md). The caches go when a key of the
scale and its formatting changes (`Min`, `Max`, `Step`, `MarkStep`, `ShowMarks`, `ShowMarkLabels`, the template's
presence, `Vertical`, `GetValueText`, `ValueFormat`, the culture) or the marks handed in do, compared field by field so
a mark edited in place still shows - no maintainer decision needed. The value labels' width (`_valueChars`, up to 100
formatter calls) goes with them. A parent render of a 100-step slider with labelled marks: 207 formatter calls before,
4 after.

### FileUpload, FileInput (L-M)

- `IsFileTypeNotAllowed` re-normalizes the extensions per file (`BitFileUpload.razor.cs:1528-1533`, from `:1764`) →
  once per selection, as FileInput (`BitFileInput.razor.cs:1109-1111`).
- `HandleItemRemove` does `ToList` + `IndexOf` (`:1468-1469`); `GetFileByUploaderIndex` is O(n) per progress callback
  (`:1610-1614`, from `:1190, 1219`) → an index → file dictionary.
- `Files.Any`/`Where` in markup (`.razor:72, 82`); four `_files.Any` scans for the batch flags per render (`:1505-1526`);
  `GetAnnouncementText` about six passes (`:2429-2450`) → one pass per render.
- `GetAcceptValue` (LINQ join) per render in both (`BitFileInput.razor.cs:951-956`, `.razor:98`; `BitFileUpload.razor:68`)
  → cache per `AllowedExtensions` reference. FileInput's per-file helpers (`GetFolder`, `GetFileStem`, `Humanize`,
  `GetFileIcon`, `.razor:124-175`) per render → per file once.
- Plus R2.6, S1.7.

### ColorPicker (L-M)

The draft's "no change needed" was wrong: every drag frame re-renders the presets, with a style interpolation and a
`string.Format` over `preset.Color.ColorDescription` (recomputing HSL) per swatch (`BitColorPicker.razor:344-359`;
`BitInternalColor.cs:200`); `_ChannelFields` allocates a tuple array of formatted values (`.razor.cs:1001-1040`) and an
interpolated key per field (`.razor:226`). **Fix:** store the description and aria label in the `_Presets` tuple when the
palette is built (`:1267-1281`) and precompute the `--bit-clp-prt-clr:...` part. Plus J4.1 (`IsRtlArrowAsync` per arrow
key), R5.12.

### Checkbox, Toggle, Rating

R1.10, R1.23, R4.4, F5.2.

**C1 status (2026-12-22): done in the working tree or dropped, not merged** (see PROGRESS.md, whose lines give the reason of each drop). The three calendars share the days they draw (`BitDayCells`), worked out per culture, time zone and month.

---

## C2. Buttons and Navs

### Nav (H/M)

1. **`SyncItems` every pass** (`Navs/Nav/BitNav.razor.cs:439, 709-729`): `SequenceEqual`, `Flatten(_items).ToHashSet()`,
   `SetEquals` → return early when the `Items` reference, count and a cheap fingerprint (sum of child counts) are
   unchanged.
2. **`Flatten`** (`:687`, used at `:224, 632, 725, 776`): lazy `SelectMany`/`Concat`, O(n·depth) → a stack walk into a
   reusable list; a `FindFirst` for `:632`.
3. **Option disposal** (`BitNavOption.razor.cs:294-310`): every disposed option runs `InvalidateSelectedAncestors()` and
   `SetSelectedItemByCurrentUrl()`, which checks `IsDisposed` but not `IsDisposing` (`BitNav.razor.cs:627-636`) - O(m·n)
   on teardown → return when `Nav.IsDisposing`, else `MarkSelectionDirty()` (`:589`).
4. **Per item** (`_BitNavChild.razor:18, 25`; `.razor.cs:151-235`): `isSelected` is computed once in markup, but the four
   class/style builders call `Nav.IsSelected(Item)` again and build `List<string>` + join; the chevron `BitIconInfo` is
   built per item → pass the flags in, null fast paths, the chevron CSS once on the Nav.
5. **Keys** (`BitNav.razor:26`, `_BitNavChild.razor:378-380`): `Select((item, idx))` tuples, `GetItemKey => $"{UniqueId}-{defaultKey}"`
   (`BitNav.razor.cs:581-584`) and `$"{Key}-{idx}"` growing with depth → a `for` loop and keys cached beside
   `_itemIdentities` (`:36, 784-803`).
6. (L) `HasSelectedDescendant`: `_selectedAncestors.Any` per collapsed item (`:323`) → a `HashSet`.
7. Plus R2.2, R1.25, R5.1, R5.3, F4.

### NavBar (M)

1. `IsTabStop` (`Navs/NavBar/BitNavBar.razor.cs:534-541, 700-716`): with `SingleTabStop`, a LINQ `ToList` of focusable
   items per item, O(n²) → the tab-stop item once per render.
2. Item class/style (`:562-581`): `new[]` + `Where` + join per item, `IsSelected` evaluated 4 times though
   `_BitNavBarItem.razor:13` has it → pass it in, a fast path.
3. (L) `SyncItems` (`:967`): `_items.Contains` per key → a `HashSet`.
4. Plus R2.10, R5.2, J3.2, F4.

### BitNavUrlMatcher (M) - `Navs/BitNavUrlMatcher.cs`

The current URL is now normalized once per navigation (done). Left: the item URL re-normalized on every match (`:57,
95-108`); wildcard mode rebuilds its pattern per match (`:52, 80-90`); the static `Regex.IsMatch` cache (15 entries)
thrashes (`:150-158`); `additionalUrls?.Any(lambda)` allocates (`:75`). **Fix:** a per-matcher cache keyed on (url,
match) holding the normalized URL or a constructed `Regex` (with its timeout); `foreach`.

### Pivot (M)

- **`@key="item"` on KeepMounted/MountAll panels** (`Navs/Pivot/BitPivot.razor:203-216`) - also a **correctness** fix:
  panels are rebound by position on reorder.
- (L) `GetItemStyle`/`GetItemClass` (`.razor.cs:1578-1608`): a `List` + LINQ per panel → a fast path.
- (L) `GetItemKeyShortcuts` (`:930-945`, from `BitPivotItem.razor:18`): a `List` per tab per render.
- Plus J3.3, J3.7, R1.29, R5.12.

**Pivot `@key` status (2026-12-21): fixed in the working tree, not merged** (see PROGRESS.md). The kept or mounted
panels are keyed by their tab, so what a panel holds stays with its tab when a tab before it goes; and a tab with a
panel going away renders the pivot, where its panel - hidden, its content alive - stayed in the page until something
else did. The style and class fast path and the key shortcuts are left.

### MenuButton (M)

1. `HasCurrentChild` (`Buttons/MenuButton/BitMenuButton.razor.cs:1289-1298`) walks the subtree through nested `yield`
   iterators (`EnumerateItems`, `:1832-1849`) per submenu row per render, open or closed (`IsCurrent` now returns early
   without `Match`) → the set of current items and their ancestors, rebuilt on `LocationChanged` or an items change.
2. **`ShowCheckColumn`** (`:972`) scans all items and is evaluated **inside** the root item loop (`BitMenuButton.razor:235`):
   O(n²) per render → cache it on items change, like `_hasSubmenus`.
3. Per item: `GetCheckIconCss` (`:992-997`, from `_BitMenuButtonItem.razor:107`) → once per render (or F5.1); `textName`
   `new[]` + `Where` + join (`:63`).
4. Plus R2.4, R3.4, F5.2, F5.3, F4.

**Item 2 status (2026-12-21): implemented in the working tree, not merged** (see PROGRESS.md). The menu's render reads
the column once for its items (an item may be made checkable in place); the options keep it until an option gains or
loses its mark or comes or goes. Found on the way, and fixed with it: an option made checkable through its parameters,
or one joining or leaving the top level, did not render its siblings, which kept the column they had. 50 items, a
parent render: 2,600 checkable reads before, 100 after.

**Items 1 and 3 status (2026-12-21): implemented in the working tree, not merged** (see PROGRESS.md). One walk of the
menu finds the current items and the rows above them, kept in two reference sets every row asks; it walks again after a
navigation, a render of the menu, an option given parameters and a nested option leaving. A row rendering on its own
after an item was edited in place reads the menu's last walk until the menu renders again. The check glyph takes the
radio group the row has read, and a described row's name is put together without an array and a join. An open menu of
10 x 10 x 5 items, a parent render: 1,600 current-URL checks before, 610 after; 4,647 KB allocated before, 4,263 after
(with R2.4's dictionaries). Item 4 is R2.4 (its dictionaries done), F5.2 and F5.3 (both done 2026-12-21: the
describedby joined without LINQ, the `aria-expanded` / `aria-checked` / `aria-pressed` written as literals).

### ButtonGroup (L-M)

- `GetActiveItem` (`Buttons/ButtonGroup/BitButtonGroup.razor.cs:1073-1090`) no longer allocates but is called per item
  from `GetItemTabIndex` (`:974`) and `GetItemAutoFocus` (`:981`): O(n²); `IsItemToggled` is `List.Contains` in
  Multiple mode (`:1460-1465`) → the active item once per render, passed in.
- `_toggledItems` is a `List` (`:26`); `_items.IndexOf(item)` per item in `GetItemClass` (`:1106-1153`, a `List<string>` +
  join) → a `HashSet`; pass the loop index (`BitButtonGroup.razor:51-55`).
- Plus R2.7, R5.12, F4.

### Breadcrumb (L)

`GetItemHref` twice per item (`Navs/Breadcrumb/BitBreadcrumb.razor:68/71, 273/276`); `GetIsSelected` in markup at seven
places and up to five more in the builders (`.razor.cs:992-1076`, `List` + join); per-item lambdas (`:72, 147, 277, 322`)
→ one local per accessor. `OnParametersSet` copies `[.. Items]` before `SequenceEqual` (`:475, 488`) → compare reference
and count first.

### Stepper, Pagination (L)

Stepper (the draft called it fine): a `List<string>`/LINQ per step (`BitStepper.razor.cs:405-416, 430, 458-470`) and a
boxed int key (`:434`) → fast paths. Pagination: interpolated classes, closures and `@ref` delegates per page
(`BitPagination.razor:184, 228-258`) - a bounded window, leave unless it shows up.

### Buttons

`aria-describedby` → F5.2; `@onclick` → R1.21; icon CSS → F5.1; `ToggleButton`'s `.ToString().ToLower()` → F5.3.

### Fine as is

ScrollToTop; Button's draggable state (diffed, `BitButton.razor.cs:791-840`).

**C2 status (2026-12-22): done in the working tree or dropped, not merged** (see PROGRESS.md, whose lines give the reason of each drop).

---

## C3. Surfaces, Notifications, Progress

| Component | Item | Impact |
|---|---|---|
| Panel | New: `_SnapPoints` (`Surfaces/Panel/BitPanel.razor.cs:1047-1049`) runs `Where` + `ToList` (or allocates an empty list) on every access, read 2-4 times per render through `_IsSnapping`/`_HasGrabber`/`_SnapIndex` (`.razor:59-68`) even on panels that are not bottom sheets; overlay/container classes through `List<string>` + join (`:1162-1247`); the shell renders while closed (`.razor:36-60`). Compute the snap points once per parameter change (a static empty array otherwise); cache the strings, reset on change | M-L |
| Modal | `OnParametersSet` builds a new `BitModalParameters` (~50 `Merge`/`HasNotBeenSet` calls) every pass, closed or not (`BitModal.razor.cs:710-762, 1694+`). Return early when closed and neither kept mounted nor leaving, or when nothing changed | L |
| Callout | `OnAfterRenderAsync` rebuilds `$"{GetCalloutStyles()}\|{GetArrowStyles()}"` (`:811`) after the render built them; `List`-based builders (`:1774-1794, 1825-1836, 1859-1941`). Compute once per render into fields | L |
| SnackBar | Removal waits on `Task.Delay(TransitionDuration)` (`:1597-1606`) - the full 200 ms even under reduced motion, where the CSS duration collapses. Report `animationend` from JS (or scale the delay by the motion factor) | L |
| Message | The paused countdown waits on a gate (done); the running one still ticks every 250 ms (`:12, 1260-1268`). One `Task.Delay(remaining)` cancelled on pause, as SnackBar's `RunCountdownAsync` (`:1933-1937`) | L |
| Persona | `GetInitials`/`CalculateInitials`/`CleanupInitialsSource` per render (`:934-1060`, a `StringBuilder` and `cleaned.Any`); `GetImageContainerClass` (`string?[]` + `Where` + join, `:1118-1134`) and style interpolation (`:1135-1139`) per render. Cache in `OnParametersSet` keyed on `PrimaryText`, `ImageInitials`, `AllowPhoneInitials`, `ExplicitRtl`, `CoinTemplate`, `ShowsPicture` | L-M |
| Shimmer | `GetAnimationStyle` runs `string.Join` + `Trim` twice per line per render (`BitShimmer.razor.cs:110-125`) | L |
| BitLoading family | Every loader is still two components (`<BitLoading This="this">`, `Progress/Loading/Base/BitLoading.razor`). Make the shared markup a `RenderFragment` method on `BitLoadingBase` | L |

Plus R1.5-R1.7, R1.15-R1.17, R1.22, R1.24, R1.27, R2.8, R3.6-R3.8, R5.6-R5.8, J2, J6.1.

**Fine as is.** Dialog (renders only when open or kept mounted), Modal (open, kept mounted or leaving), Message (until
dismissed), Collapse (only on a state change), ScrollablePane (rAF-coalesced), Splitter moves (JS).

**C3 status (2026-12-22): done in the working tree or dropped, not merged** (see PROGRESS.md, whose lines give the reason of each drop).

---

## C4. Layouts, Lists, Utilities

| Component | Item | Impact |
|---|---|---|
| Icon | `ResolveIcon` runs every `OnParametersSet` (`Utilities/Icon/BitIcon.razor.cs:306-327, 439-445`) and allocates a new `BitIconInfo.Bit(IconName)` even when nothing changed → return early when `Icon`, `IconName` and `IconResolver` are reference-equal to the last values. Plus R5.11, F2.5, F5.1, J6.2 | M |
| Image | `GetImageAttributes` builds a new dictionary per render, twice with a dark source (`BitImage.razor.cs:1241-1281`; `.razor:21, 29`), with `enum.ToString().ToLowerInvariant()` (`:1279-1281`); a class `StringBuilder` per render (`:1409-1411`); per instance two `SchemeImage` objects with a dictionary each (`:72-73, 1835`) and `ImageAttributes = []` (`:493`). Static enum maps; cache and rebuild on change; create lazily. Plus R1.19, J6.2, J7.2 | M |
| Link | Ids are conditional now (done). Per render: a new `BitIconInfo` (`:12`) + `GetCssClasses` (`:86, 95`), `AddNoOpener` (`:65`, splits only for a new-tab target), a body closure (`:83-105`). Resolve the icon CSS in `OnParametersSet`. Plus R1.20 | M |
| BasicList | `_viewItems = [.. _viewItems, .. page]` copies the list per page (`Lists/BasicList/BitBasicList.razor.cs:758, 781`) - note `_viewItems` can alias `Items` (`:481`): copy once into an owned list, then `AddRange`; `Skip`/`Take` re-enumerates a non-`IList` (`:751`) → index `IList` directly; no `@key` (`.razor:124`) → an optional `ItemKey` parameter emitting `@key` | M |
| Timeline | `GetItemClasses` allocates a `StringBuilder` per item per render (`BitTimeline.razor.cs:345-433`), concatenated again (`_BitTimelineItem.razor:86`); `GetIsDisabled` twice; `BitIconInfo.From` per item (`.razor:17`). Null when no per-item overrides; pass `isDisabled` in. Plus R2.5, F4, J6.2 | M |
| Carousel / Swiper dots | Per dot a closure, a label interpolation, a class interpolation with `Trim` (`BitCarousel.razor:141-156`, plus an `@ref` delegate; `BitSwiper.razor:61-72`). Labels cached per page count; one static class for the current dot, one for the others. Plus R1.1, R1.18, R2.9, R5.4, J1.4, J3.6, J7.3 | M |
| CodeBlock | Highlighting is cached per code + language and terminal mode no longer splits (done). New: `BuildCode`/`BuildRange` allocate a substring per token and gap on every render (`Utilities/CodeBlock/BitCodeBlock.razor.cs:403-437`), and copy feedback re-renders the whole block; `ReadText` runs the `ChildContent` fragment into a `RenderTreeBuilder` every `OnParametersSet` (`:272, 312-350`). Keep a `string[]` of segment texts beside `_tokens`; re-read `ChildContent` only when the fragment reference changes. Highlighter (L): keyword lookups slice `code[i..end]` (`Utils/CodeHighlighting/BitCodeHighlighter.cs:151, 203, 256, 436, 850`) → `HashSet.GetAlternateLookup<ReadOnlySpan<char>>` | M for big snippets |
| Lazy | J6.4 | M |
| Stack | One registrar (done); inline defaults deliberate. F3.6 | L |
| Text | Done (static variant cache) | - |
| GridItem | One registrar and fast paths (done). Left: `_Breakpoints` computed twice per build when responsive (`Layouts/Grid/BitGridItem.cs:740-782, 809`); the Grid's fixed `CascadingValue` is still one extra component per render (`BitGrid.cs:673-676`) | L |
| Spacer | Mostly done (the builder caches). Left: `IsFixed` recomputes the gaps inside the build (`BitSpacer.cs:152, 172-197`); F3.6 | L |
| Separator | `_contentId` interpolated twice per render with content (`:34, 396, 429`); the content class interpolated + `TrimEnd` per render (`:398`). (The color switch is in the cached builder now.) | L |
| Element | `StopPropagationEvents`/`PreventDefaultEvents` normalized (`Trim` + `ToLowerInvariant` + concat) every render (`Utilities/Element/BitElement.cs:295-306, 328-335`) → normalize on set. Also `seq++` inside the loops shifts sequence numbers when a list's length changes - use fixed sequence numbers with regions | L |
| Sticky | Builds a signature string every render (`BitSticky.cs:547-555`) → compare the fields. Plus J5.2 | L |
| CascadingValueProvider | R6.1 | M |
| MediaQuery | J3.1 | H on Server |
| SwipeTrap | J1.3 | H |
| Header, Footer | R5.10, J5.3; Footer's permanent `will-change` is S1.13 | L |

**Fine as is.** Swiper drag (JS); PullToRefresh (re-renders only when what it renders changes); LongPress; Overlay;
FocusOnInvalidSubmit; Embed; autoplay timers stop when hidden.

**C4 status (2026-12-22): done in the working tree or dropped, not merged** (see PROGRESS.md, whose lines give the reason of each drop).
