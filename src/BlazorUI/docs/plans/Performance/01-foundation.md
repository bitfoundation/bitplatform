# Phase 1 - Foundation

Code every component runs through: `BitComponentBase`, the generated `SetParametersAsync`, the hand-written bases, the
class/style builders, the item property reader, the shared helpers and the params cascade. Each item is small, and
multiplied by every component on every page.

Paths are relative to `src/BlazorUI/`. Line numbers are from `e1d44412a4`; search by member name. Impact: **H** high,
**M** medium, **L** low.

**Already landed** (see `PROGRESS.md`, "Landed before this plan"): the builder joins without LINQ (#15780); every
component registers one `BitCssParts` method per builder instead of 20-70 lambdas (#15781); one reused dictionary per
parameter pass (#15782); counter-based ids, created lazily and rendered only where needed (#15783); the lifecycle copied
from `ComponentBase` so the first render of a type builds no reflective setters (#15784); `Dir` through the
`ToHtmlDir()` table. What follows is what is left.

---

## F1. Let an event handler skip its render (H - the multiplier for phase 2)

**Status (2026-12-17): implemented in the working tree, not merged.** `BitComponentBase` implements `IHandleEvent`
(`BitComponentBase.cs`, after the lifecycle copy) with `SkipEventRender()` and `RendersAfterEvents`; `BitSortable` uses
`RendersAfterEvents => false` instead of its own `IHandleEvent`. Tests: `BitComponentBaseEventTests` (parity with
`ComponentBase` for completed, awaiting, canceled and failed handlers; the skip cases; an IL fingerprint of
`ComponentBase`'s `HandleEventAsync`, the same on .NET 10 and 11) and
`BitSortableSelectionTests.AClickThatSelectsNothingRendersNothing`. No component skips a render yet - that is phase 2.

**Where (before).** `Bit.BlazorUI/Components/BitComponentBase.cs:6` derived from `ComponentBase` alone; nothing in core,
Extras or AI implemented `IHandleEvent` except `BitSortable` (`Bit.BlazorUI.Extras/Components/Sortable/BitSortable.razor.cs:22, 514`),
which never renders after an event. (`BitMenuButton` and `BitMarkdownEditor` only name `IHandleEvent` to find the
owner of a delegate; they do not implement it.)

**Problem.** `ComponentBase.HandleEventAsync` renders after every handler, and again when an async one completes. So a
handler that returned early, only forwarded to an `EventCallback` with no delegate, or only set a field the markup never
reads, still re-renders the component and its `ChildContent`. Hand-written guards stand in for the missing tool:
`BitAccordion._skipRender` (`BitAccordion.razor.cs:18, 644-659`), `_BitAccordionListItem`, `BitCommandPalette._inputPending`,
`_BitFcDroppableArea`.

**Change.**

1. Implement `IHandleEvent` explicitly on `BitComponentBase`, copying `ComponentBase.HandleEventAsync` exactly (render
   after the synchronous part unless the task already completed; render again after an incomplete task completes; a
   canceled task renders nothing more) - the same discipline as the lifecycle copy (`RunLifecycleAsync`, `:484-559`),
   held to the framework by `BitComponentBaseLifecycleTests`.
2. `private protected void SkipEventRender()`: a handler calls it to say "this event changed nothing visible". The flag
   is read and cleared after the synchronous part and again after completion; a set flag skips that render.
3. `private protected virtual bool RendersAfterEvents => true`: a component that renders explicitly everywhere (as
   `BitSortable` does) overrides it with `false`. This is what the Extras findings ask for (BitKanban K1,
   BitRichTextEditor, BitPdfViewer, BitPhoneInput, BitContextMenu, BitImageViewer, BitDataGrid's search box).
4. Opt-in per handler or per component: nothing changes for a component that uses neither, nor for an app's component
   derived from a Bit one.

**Caveat.** `BitInputBase.ShouldRender` (`BitInputBase.cs:349-354`) has a side effect (`UpdateFieldCssClass`). A skipped
event render does not call it, which is fine: the next real render does.

**Tests.** A handler calling `SkipEventRender` renders 0 times, one that does not renders as `ComponentBase` would
(sync, async, canceled, faulted); a contract test that `BitComponentBase` still renders after an event by default.

**Risk.** Low while opt-in. Every caller must be sure nothing it changed is read by the markup.

---

## F2. Parameter passes

**Where.** `Bit.BlazorUI.SourceGenerators/Component/ComponentSourceGenerator.cs` (`GeneratePartialClass`, `:178-470`),
`Bit.BlazorUI/Components/BitComponentBase.cs:284-473`, the hand-written bases.

| # | Item | Today | Change | Impact |
|---|---|---|---|---|
| F2.1 | Generated method always `async` | `public override async Task SetParametersAsync` (`:223`) ending in `await base...` (`:353`), with a try/catch when the class takes the dictionary (`:326-341`). A synchronously completing async method does not allocate in .NET 10/11, so the cost is IL and interpreter overhead, plus a boxed state machine when the base completes late | Emit a non-async body ending in `return base.SetParametersAsync(...)` when no parameter has `[CallOnSetAsync]` (`awaitsOnSet`, `:185`); keep the release of the dictionary on a throw (a `try/catch` without `await` is fine) | L-M |
| F2.2 | `bool[]` per class level | `private readonly bool[] __assignedParameters = new bool[N]` (`:209`), cleared per pass (`:225`): one heap array per class level per instance | `ulong __assigned0..k` fields, a bit per parameter; `__IsAssigned` stays a `switch` on the name | L |
| F2.3 | Hand-written bases still hash names | `HashSet<string>` of set parameters: `BitInputBase.cs:62, 181, 190, 201`, `BitTextInputBase.cs:17, 68, 125`, `BitLoadingBase.cs:18, 263, 281, 414` - every input and loader holds one or two sets and hashes each name per pass; `IsSetByMarkup` is read per pass by the cascade tracker (`BitCascadeTracker.cs:221-261`) | `[Flags]` enums, as `BitComponentBaseParameter` (`BitComponentBaseParameter.cs:8-23`) | M |
| F2.4 | Classes on `ComponentBase` | 17 partial classes deriving from `ComponentBase` get generated code that allocates `new Dictionary<string, object?>()` per pass (`:249-253`) and hands `ParameterView.Empty` to `ComponentBase.SetParametersAsync`, which still builds reflective setters for every parameter the first time each closed generic type renders - the cost #15784 removed for `BitComponentBase`. They are the item and option parts: `_BitDropdownItem`, `_BitChoiceGroupItem`, `BitNavOption`, `BitDropdownOption`, `BitButtonGroupOption`, `BitChoiceGroupOption`, `_BitFileUploadItem`, `BitListBoxOption`, `BitTimelineOption`, `BitBreadcrumbOption`, `BitNavBarOption`, `BitStepperOption`, `BitThemeHead`; Extras' `BitAccentColorHead`, `BitAccordionListOption`, `_BitAccordionListItem`, `_BitEditorMenu` | (a) for `isBaseTypeComponentBase`, iterate the `ParameterView` directly, no dictionary; (b) an internal lightweight base (`IComponent`, `IHandleEvent`, `IHandleAfterRender`) carrying the same lifecycle copy as `BitComponentBase`, which these derive from - the natural home for phase 2's item `ShouldRender`s too | M (H for the first open of a big list on WASM) |
| F2.5 | Change-gated rendering, opt-in | The generator computes `notEquals<Param>` only for reset/hook attributes (`:278-281`) | Generate `__parametersChanged`; under an attribute (`[BitRenderOnParameterChange]`) generate a `ShouldRender` that is false for a pass where nothing changed (a fragment, a delegate or a reference type without value equality always counts as changed; so do the cascade, a params object, `IsCascadeRenewed` and a builder reset). Candidates: leaf components rendered by the hundred without fragments - BitIcon, BitSeparator, BitSpacer, BitBadge (no content), BitPersona, BitImage | M; H for pages of icons |

`F2.3`-`F2.4` share their tests: `BitParameterPassTests` (runs the generator in-test through `CSharpGeneratorDriver`,
covers set-by-markup, splatted attributes, a throwing pass and an overtaken async pass) and
`BitComponentBaseLifecycleTests`. F2.5 opts in one component per PR, with a bUnit test that a parent re-render with
identical parameters renders 0 times and a changed one renders once; `BitParamsContractTests` and the cascade tests stay
green.

**F2 status (2026-12-22): implemented in the working tree, not merged** (see PROGRESS.md), F2.5 dropped. F2.4 (b) is not a
base class, which would have been public: the generator writes the lifecycle copy into each class, and the lifecycle tests
hold it to ComponentBase's. F2.5 was measured first: over 10 parent renders with the same parameters the six candidates
render 0 times, since Blazor compares strings, numbers and enums itself; a fresh handler or fragment renders them, and the
gate would have had to let that through.

---

## F3. Per-instance cost

What each instance allocates before its first render, and keeps while it lives. Measured by the "Create: allocated"
and "Create: retained" columns of `Tests/Performance/Bit.BlazorUI.Tests.ComponentAllocations`.

| # | Where | Today | Change | Impact / risk |
|---|---|---|---|---|
| F3.1 | `BitComponentBase.cs:706, 715`; `Utils/ElementAttributeBuilder.cs:25` | two builder objects, each with a `List<Registrar>` and its array; registrar delegates: two in the base (`:651, 655`), two per component, one more in `BitInputBase.cs:327` - about 8-10 allocations per instance | let the base drive both builders through virtual `BuildClasses(BitCssParts)` / `BuildStyle(BitCssParts)` called through an owner reference, keeping the public `Register` overloads (the list created on first use) for external registrars | M in aggregate; M risk: the builders are public and class order must stay (`ElementAttributeBuilderTests`, class snapshot tests) |
| F3.2 | `BitComponentBase.cs:298-305, 345-346` | the reused parameter dictionary is kept per instance for its whole life, sized to its largest pass (~300-500 B) | rent it from a small `[ThreadStatic]` pool in `TakeParametersDictionary`, return it in `ReleaseParametersDictionary`; the overlapping-pass case keeps a dictionary of its own (`BitParameterPassTests` pins it) | M memory; L-M risk |
| F3.3 | `BitComponentBase.cs:14` | `_htmlAttributes` allocated for every instance though most get none | keep it null until an attribute arrives; the components' own markup splats the nullable field (`@attributes` takes null) and the public getter creates it on first read. Never hand out a shared empty instance: callers mutate the dictionary (BitSlider's aria-label, a `BitParams` ancestor's attributes) | L-M; M risk |
| F3.4 | `BitTextInputBase.cs:9`, `BitDropdown.razor.cs:76`, `BitTagsInput.razor.cs:27` | each instance allocates a `BitInputRateLimiter`, a `BitDebouncer` and a `CancellationTokenSource` even with `DebounceTime` and `ThrottleTime` at 0 | create lazily | L |
| F3.5 | `Utils/BitCssClasses.cs:44, 63` | `Color`/`Size` interpolate `$"{prefix}-{suffix}"` per build (108 call sites) | a static table per prefix (or a lazily filled `string[]` per prefix) | L-M |
| F3.6 | `BitStack.cs:888, 895, 915, 1200-1203`; `BitSpacer.cs:191` | a default stack builds `display:flex;flex-direction:column;gap:var(--bit-stc-dgap)` per instance; a spacer `$"flex-grow:{...}"`. The inline defaults are deliberate (comments at `BitStack.cs:886-892`), so they stay inline | constant strings for the default values (no allocation, same output) | L |
| F3.7 | `BitScrollablePane.razor.cs:1078`; `ElementAttributeBuilder.cs:76-90` | the last actioned registrar: each build allocates a pushed `List` and a results array | convert it to a `BitCssParts` registrar; then consider removing the actioned path's allocations or the path itself | L |

**F3 status (2026-12-22): implemented in the working tree, not merged** (see PROGRESS.md). F3.1 without virtual methods: the
164 `Register` calls stay, and the builder holds its first three registrars in fields. A BitButton is created with 2,653
bytes instead of 5,405 and rebuilt with 1,915 instead of 3,995 (with F2).

---

## F4. Item property reads without per-call reflection (H)

**Where.** `Bit.BlazorUI/Extensions/ObjectExtensions.cs`. Only the `PropertyInfo` is cached (`:14, 22-23`);
`PropertyInfo.GetValue` runs on every read (`:38`), `targetType.GetMethod("op_Implicit", ...)` runs **uncached** on every
mismatched read (`:70`) followed by `MethodInfo.Invoke` (`:73`), and `SetValue` is reflective (`:91`).

**Reach.** 205 call sites in 11 files: BitNav (`.razor.internal.cs`, 32), BitButtonGroup (27), BitMenuButton (25),
Extras BitAccordionList (23), BitNavBar (22), BitTimeline (22), BitChoiceGroup (20), BitBreadcrumb (16), BitDropdown
(16), BitStepper, BitListBox. A component reads 12-30 properties per item per render, so this multiplies every per-item
cost of phase 4.

**Change.**

1. Cache an accessor per `(Type, propertyName)`: `Func<object, object?>` from `propertyInfo.GetMethod.CreateDelegate`
   through a generic helper closed over the declaring and property types, or `MethodInvoker.Create(getter)`. **No
   `Expression.Compile`** (`PLAN.md`, ground rule 6).
2. Cache the `op_Implicit` lookup per `(sourceType, targetType)`, misses included.
3. Resolve the accessor once per selector: `BitNameSelectorPair<TItem, TProp>` (`Components/BitNameSelectorPair.cs:3-14`)
   has `Name` and `Selector` only; give it a lazily resolved accessor field, typed `Func<TItem, TProp?>` when `TItem` is
   the declaring type.
4. Keep `PropertyInfo.GetValue` as the fallback where delegate creation fails.

**Tests.** The NameSelectors tests of each item component; `BitItemPropertyReadersContractTests` (the trimming
annotations); a benchmark on CoreCLR and the WebAssembly interpreter; the trimming suite, Native AOT included.

**Risk.** M: shared by many components, and trimming needs care.

**F4 status (2026-12-20): implemented in the working tree, not merged** (see PROGRESS.md). (1) as `MethodInvoker.Create`
of the getter and the setter, cached with the `PropertyInfo` per `(Type, name)`, misses included; `PropertyInfo.GetValue`
/ `SetValue` where an invoker cannot be made. (2) as written. (3) as an internal `BitNameSelectorPair.GetValue(item,
default)`, which every one of the 200 reads by a `NameSelectors` name now calls: it keeps a typed `Func<TItem, TProp?>`
made by `CreateDelegate` off the property's getter for the type of item last read (made once per item type, pair type and
name in a static cache, so a `NameSelectors` written inline in markup reuses it), and reads by reflection, which converts,
where the property is of another type than the pair's (a `bool` property behind a `bool?` pair, an icon name behind a
`BitIconInfo?` one), static, or declared on a subclass of `TItem`. No `Expression.Compile`, nothing made at run time, so
Native AOT is the same. A read costs 3.3 ns and 0 B instead of 72-84 ns (a string) or 30-32 ns and 24 B (a bool); a
200-item BitNav of an app's own type renders first in 87.6 ms instead of 96.8 on the WebAssembly interpreter, and
re-renders in 67.4 ms instead of 70.9. No API change.

---

## F5. Shared helpers

| # | Where | Today | Change | Impact |
|---|---|---|---|---|
| F5.1 | `Bit.BlazorUI/Components/Utilities/Icon/BitIconInfo.cs:94-116, 170-173, 278-285` | `BitIconInfo.From(icon, "Name").GetCssClasses()` allocates an object and interpolates a string per call: 63 chained sites, 196 `GetCssClasses` sites. Hot: every item of Nav, MenuButton, Timeline, Dropdown; every render of Button, ActionButton, ToggleButton, Link, Badge, Tag (up to 4 per render), and the pickers (Calendar 14, DatePicker 19, DateRangePicker 20 per render) | (a) a static cache of the CSS string for the built-in-set fallback (`BitIconInfo.GetCss(icon, fallbackName)` over a `ConcurrentDictionary<string, string>` - icon names are a finite set); (b) cache `GetCssClasses` in the instance, invalidated by the `Name`/`BaseClass`/`Prefix` setters (the type is public and mutable) | H in aggregate |
| F5.2 | `aria-describedby` and similar token lists | `new[]{...}.Where(...)` + `string.Join` per render: TextField `:1338-1353`, NumberField `:1483-1499`, Slider `:1395-1402`, FileInput `:714-720`, Toggle `:696-708`, Rating `:732-739`, ColorPicker `:1152-1158`, ChoiceGroup `:746-753`, DatePicker `:1653-1665`, Dropdown `:3372-3386`, SearchBox `:1003-1012`, TimePicker `:2138-2150`, NavBar `:580`, Stepper `:430`; and the buttons' markup: `BitButton.razor:31`, `BitActionButton.razor:26`, `BitToggleButton.razor:36`, `BitMenuButton.razor:16` | `JoinTokenLists` (`BitComponentBase.cs:789`) for two parts, and one non-LINQ variant beside it for three or four | M (Button is a hot leaf) |
| F5.3 | `.ToString().ToLower()` on bools and enums per render | 52 sites, e.g. `BitMenuButton.razor:70, 73, 166`, `_BitMenuButtonItem.razor:180, 213, 216`, `BitToggleButton.razor.cs:882-905`, `BitTagsInput.razor:247, 341, 342`, `BitTextField.razor:95, 138`, InputMode/EnterKeyHint (`BitTextField.razor.cs:1443`, `BitSearchBox.razor.cs:1639`, `BitTagsInput.razor.cs:1298, 1303`, `BitPhoneInput.razor.cs:1382`), ImageLoading (`BitPersona.razor:101`, `BitCard.razor:210`); one `Dir` leftover at `Bit.BlazorUI.Extras/Components/MarkdownViewer/BitMarkdownViewer.cs:486` | `"true"`/`"false"` literals and static switch tables, as `ToHtmlDir` (`Utils/BitDirExtensions.cs:9-19`) | L |
| F5.4 | `Utils/BitDebouncer.cs:21, 27, 33-38`; `BitThrottler.cs:24, 45-50`; `BitInputRateLimiter.cs:30, 44, 49` | a superseded `Task.Delay(ms, token)` throws per keystroke (costly on WASM); `Cancel()` cancels, disposes and recreates the CTS on every `Do`, even with nothing pending; a closure per call | `.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing)` then the existing `IsCancellationRequested` check; recreate the CTS only once a token was handed out; static lambdas with state | M (typing on WASM) |
| F5.5 | `Utils/BitMask.cs:55, 101, 154-171` | the mask is parsed on every call; `BitTextField.razor.cs:1155` and `BitPhoneInput.razor.cs:786, 790` parse twice per keystroke (Strip, then Apply) | cache the parsed units per `(mask, tokens, escape)` | L |
| F5.6 | `Utils/Scripts/BitScriptLoader.cs:100-101, 275` | lazy mode only: `EnsureScript` runs `FirstOrDefault` with a closure twice per call; a miss calls `AppDomain.GetAssemblies()` | a static dictionary keyed by `(package, script)` | L |
| F5.7 | `Utils/Theme/BitThemeProvider.cs:138, 191, 213-220, 244, 271` | unless `Frozen`, every parent render merges the theme (a `new BitTheme()` when there is no parent), builds hundreds of CSS variables with `string.Join(';', cssVars.Select(...))`, copies the attributes, allocates a `ChildContent` lambda, and concatenates `$"{style};{_cachedCssVarStyle}"` - several KB - even on a cache hit | a static empty theme; compare by a hash computed while merging; cache the final style string with the variables; cache the fragment in a field | M on pages that nest providers |

**F5.1 status (2026-12-20): implemented in the working tree, not merged** (see PROGRESS.md). (a) as written: the internal
`BitIconInfo.GetCss(icon, iconName)`, which gives what `From(icon, iconName)?.GetCssClasses()` gives but reads a built-in
name's classes off a static table (capped at 2,048 names) rather than making an instance and a string; the 63 chained
sites use it (the date and date range pickers, the calendar, the dropdown, the menu button). (b) as written: an instance keeps the
classes it was asked for until `Name`, `BaseClass` or `Prefix` is set. Beyond the plan, the leaf components that drew
`From(...)` only for its classes take them from `GetCss` too: Button, ActionButton, ToggleButton (its icon and check
mark), Link, Badge, Tag (its four icons), Message. A parent re-render of 20 buttons with an icon name allocates 12.6 KB
instead of 15.0; of a closed date picker 38.6 KB instead of 41.1. Left: the item helpers of Nav, MenuButton, Dropdown,
Breadcrumb, ButtonGroup, ChoiceGroup and Timeline still hand their items an instance (`GetIcon(item)`). No API change.

**F5.2 status (2026-12-21): implemented in the working tree, not merged** (see PROGRESS.md). One joiner rather than a
variant per count: the internal `BitStringJoin.Join(separator, params ReadOnlySpan<string?>)` leaves out the parts with
no value, hands a single part back as it is and builds the value in a stack buffer, and `JoinTokenLists` takes any
number of parts through it. Beyond the listed sites, every class, style and name list of the same shape went over too
(the item and chip classes of ChoiceGroup, ListBox, Pivot, TagsInput, Persona, Breadcrumb, Kanban and the Extras' shells):
51 sites, and a test fails on a `string.Join` of an array through `Where` in any package. A parent render of 1,000
buttons allocates 88 bytes less per button; a text field 112, a tags input 176 (with F5.3). No markup or API change.

**F5.3 status (2026-12-21): implemented in the working tree, not merged** (see PROGRESS.md). The bools are written as
`"true"` / `"false"` (23 sites), and the internal `BitHtmlEnumValues.ToHtmlValue()` reads the input mode, the enter key
hint and the image's loading, decoding and fetch priority off tables, beside `ToHtmlDir` for the MarkdownViewer and
tables of their own for the CommandPalette's kinds and the MarkdownEditor's modes (15). Left: the values handed to
interop calls, BitText's (already cached) variant class, the NavBar's first-render query class and the Markdown
renderers' alert kind, link target and slug - none of them read on every render. A test fails on a
`.ToString().ToLower` in a markup attribute of any package.

**F5.4 status (2026-12-21): implemented in the working tree, not merged** (see PROGRESS.md). As written: the debouncer's
and the throttler's wait ends without throwing (`ConfigureAwaitOptions.SuppressThrowing`, the context kept), the
debouncer makes a token source only for a run and `Cancel` with nothing pending does nothing, the throttler makes one
only after a `Reset` cancelled it; the rate limiter hands its state to an internal `Do<TState>` through static lambdas.
A burst of 1,000 debounced calls threw 1,997 cancellations before, none after.

**F5.5 status (2026-12-21): implemented in the working tree, not merged** (see PROGRESS.md). As written: a mask's layout
is kept per mask, token set and escape (a static table capped at 1,024 masks), with what its tokens accept as an array.
Beyond the plan: the layout used last on the thread is checked first by reference, since hashing the key cost more than
the walk did; the text is put together in a stack buffer, and one that comes out unchanged is handed back as it is; and
BitTextField keeps the layout of its last value, which every render had stripped and laid out again. A TextField
keystroke allocates 104 bytes instead of 1,384 and takes 136 ns instead of 319, a PhoneInput one 88 bytes instead of
1,232; a masked field's parent render allocates what an unmasked one's does (4,105 bytes, from 8,713). No API change.

**F5.6 and F5.7 status (2026-12-22): implemented in the working tree, not merged** (see PROGRESS.md). F5.7 compares the
values of the theme's tokens on each render, so a theme changed in place is still noticed without `Frozen`: an unchanged
one-token theme allocates 3.8 KB a render instead of 58 KB, a seed theme 18.8 KB instead of 147 KB.

---

## F6. Params and cascade machinery

**Where.** `Bit.BlazorUI/Utils/Params/*`, `Components/BitComponentBase.Cascade.cs`. The generated params code
(`IBitGeneratedParams`, `UpdateParameters` with static lambdas, e.g. `BitButtonParams.cs:262+`) already applies values
without allocating; what is left is on the map side.

| # | Where | Today | Change | Impact |
|---|---|---|---|---|
| F6.1 | `BitCascadeMap.cs:268, 280, 286, 293-295, 310, 322`; `BitCascadeTracker.cs:62, 90-104` | `PropertyInfo.GetValue`/`SetValue` and `MethodInfo.Invoke` per parameter per component whenever a params object is renewed | generate typed accessors and hook delegates per params type in `ParamsSourceGenerator.cs`, and an `IsSupplied` bitmask; compile delegates once per `BitCascadeParameter` otherwise (F4's technique) | M (200 components under one changing `BitParams`) |
| F6.2 | `BitComponentBase.Cascade.cs:169-173`; `BitParamsScope.cs:162` | under a params object that is not a `BitParams` copy (an app's own `CascadingValue`), both builders reset on every render and `BitParamsScope.IsCopy` is a `ConditionalWeakTable` lookup per render | cache the answer per tracked reference in `BitCascadeTracker`; reset only when a snapshot of the cascaded values changed | L-M |
| F6.3 | `BitParamsScope.cs:170-191` | `IsCreatedFrom` takes a full snapshot of every listed params object per `BitParams` pass (generated through `IBitGeneratedParams.TakeSnapshot`, reflection only as fallback) | a generated `MatchesSnapshot` comparing live values against the stored snapshot, or short-circuit on unchanged references | L-M |
| F6.4 | `BitComponentBase.Cascade.cs:70, 89`; `BitCascadeExtensions.cs:56, 74` | `MayTakeFromCascade` and `OnTakenFromCascade` each look up the same `BitCascadeParameter` | look it up once and pass it through | L |
| F6.5 | `BitCascadeExtensions.cs:14-20, 134-156` | `AreSameFormat` reads every `DateTimeFormatInfo`/`NumberFormatInfo` property by reflection. It runs only for two distinct but equal `CultureInfo` instances (`:126` short-circuits on reference) | memoize a fingerprint per `CultureInfo` in a `ConditionalWeakTable` | L |
| F6.6 | `BitComponentBase.cs:567-577, 607-641` | with an `HtmlAttributes` dictionary passed, every pass enumerates it through `IEnumerable` (boxed enumerator) with a linear case-insensitive scan per entry | a `Dictionary` fast path; skip when the passed reference and count are unchanged | L |

**Tests.** `BitParamsContractTests`, `BitParamsClassStylesMergeTests`, the cascade tests, `BitParamsIconCascadeBrowserTests`;
a benchmark of 200 BitButtons under one `BitParams` whose value changes.

**F6 status (2026-12-22): implemented in the working tree, not merged** (see PROGRESS.md); F6.3, F6.5 and the reset half of
F6.2 dropped with their reasons there. F6.1 without generated accessors: what a merged copy supplies is read once and kept
with it. 200 buttons under one `BitParams` whose value changes allocate 423 KB a render instead of 884 KB, in half the
time.
