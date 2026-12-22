# Phase 7 - CSS

Three kinds of cost:

- **Animations of layout or paint properties.** They run style, layout and paint on the main thread every frame, so
  they stutter exactly when Blazor is busy - which is when a progress bar, a loader or a streaming indicator shows.
- **Selectors whose matching grows with the DOM** (universal rightmost compounds, always-on descendant resets).
- **Bundle size.** Parse time and memory on first load, and more rules to match on every recalc.

Independent of the other phases. Every stylesheet change keeps `src/BlazorUI/CLAUDE.md`: each component stylesheet
compiles on its own; `bit-trim` comments stay right; forced-colors blocks stay; public `--bit-<Component>-*` variables
keep working and the demo's `componentCssVariables` tables stay in step (`BitComponentCssVariablesContractTests`);
private variables are reset through the component's list (`BitComponentPrivatePropertyResetTests`); a state moves a
variable, never the paint (`BitComponentStatePaintTests`); right-to-left reads `:dir(rtl)` with the class as fallback
inside one forgiving `:is()` (`BitComponentDirFallbackTests`); durations go through the motion tokens or
`mot-scaled-duration(...)` (`BitReducedMotionDurationContractTests`).

Paths are relative to `src/BlazorUI/Bit.BlazorUI/Components/` unless they start with `X/` (Extras) or `AI/`
(`Bit.BlazorUI.AI/Bit.BlazorUI.AI/Components/`). Line numbers are from `e1d44412a4`.

---

## S1. Animate transform and opacity, not layout or paint

| # | Where | Today | Fix | Impact |
|---|---|---|---|---|
| S1.1 | `Progress/Progress/BitProgress.scss:80-104` (applied `:274, 506`) | indeterminate bar animates `inset-inline-start` -67% → 100% forever (vertical: `inset-block-start` + translateY). The comment at `:80-83` says translateX was rejected because it is physical and breaks RTL | the `translate` property with a direction multiplier: `--bit-prb-dir: -1` set by `.bit-prb:is(.bit-rtl, :dir(rtl))`, `translate: calc(var(--bit-prb-dir) * ...)`. The sweep is 33% of the track wide, so recompute the keyframes in the element's own units (about -200% → 300%) | H |
| S1.2 | `BitProgress.scss:245, 256, 497` | determinate fill transitions `width` / `height` | a full-size fill with `transform: scaleX(var(--bit-prb-pct))` and an inline-start origin, as SnackBar's bar (`Notifications/SnackBar/BitSnackBar.scss:241-250`). The bar's border radius would scale with it - check the rounded presets; the segmented mask (`:520-530`) is on the container, so it is unaffected | M |
| S1.3 | `BitProgress.scss:124-132, 287` | striped variant animates `background-position-x` (a repaint per frame) | translate an oversized striped pseudo-element | L |
| S1.4 | `Progress/Loading/BitBarsLoading.scss:13, 31-41` | animates `top` and `height` | `transform: scaleY()`, origin center, as `BitSlickBarsLoading.scss:47-51` | M |
| S1.5 | `Progress/Loading/BitRippleLoading.scss:19-65` | animates `top`, `left`, `width`, `height`; the start size depends on the thickness (`--bit-ldn-rpl-min`, `:21-28`) | `scale()` + opacity with the ring drawn by an outline or box-shadow on a fixed-size element so the stroke stays constant (or accept a scaling stroke) | M |
| S1.6 | `Inputs/OtpInput/BitOtpInput.scss:163-185` | the loading `::after` animates `inset-inline-start`, infinite | as S1.1 | L |
| S1.7 | `Inputs/FileUpload/BitFileUpload.scss:608` | progress bar transitions `width` | `scaleX` | L |
| S1.8 | `X/FullCalendar/BitFullCalendar.scss:3199-3216` | new: `.bit-bfc-loading::after` animates `inset-inline-start` -40% → 100%, infinite | as S1.1 | M while loading |
| S1.9 | `AI/AgentStepView/BitAiAgentStepView.scss:83, 116-124`; `AI/VoiceInput/BitAiVoiceInput.scss:45, 60-68` | new: infinite `box-shadow` spread pulses - a repaint per frame for as long as a step runs or dictation lasts, and several steps can run at once | a pseudo-element ring animating `scale` and `opacity`, as the Badge pulse; keep the static reduced-motion ring | M |
| S1.10 | `X/DataGrid/BitDataGrid.scss:758-788` | new: skeleton shimmer animates `background-position` infinitely on every placeholder cell | a translated `::after` gradient, as BitCard's skeleton (`Surfaces/Card/BitCard.scss:499-541`) and BitShimmer's wave | M |
| S1.11 | `X/Chart/BitChart.scss:279`; written per hover by `BitChart.razor.cs:1487` | new: the tooltip transitions `left`/`top` | write `--x`/`--y` and use `translate` | L |
| S1.12 | `Utilities/PullToRefresh/BitPullToRefresh.scss:65, 72-94`; `BitPullToRefresh.ts:440, 566-568` | new: the script sets `minHeight` on every pointermove and the variables drive the indicator's width, height and margin; transitions on `min-height` and `margin` | `scale: var(--bit-ptr-prg)`, `translate: 0 var(--bit-ptr-off)`, clip-path/transform for the strip (touches the JS) | L-M on mobile |
| S1.13 | `Layouts/Footer/BitFooter.scss:300-303` (`.bit-ftr-anm`) | new: a permanent `will-change: transform` - a compositor layer at all times, and the containing block of fixed descendants, which `BitHeader.scss:392-395` deliberately avoids | remove it; the slide still composites once it starts | L perf, but a correctness risk |
| S1.14 | `X/FullCalendar/BitFullCalendar.scss:875, 3112` | `will-change: transform, height` / `transform, width` during resize | drop `height`/`width` from the list | L |
| S1.15 | `Surfaces/Panel/BitPanel.scss:388-397` (`.bit-pnl-snp`) | bottom-sheet snap transitions `height` | inherent to resizing a sheet; leave unless profiling shows jank | - |
| S1.16 | `Surfaces/Card/BitCard.scss:20, 143-148` | the hover lift is now opt-in (`--bit-Card-hover-lift`), so by default `top` never moves; what is left is a short hover `box-shadow` transition (paint, not layout). `::after` (accent bar, `:838-847`) and `::before` (hover band, `:984-1000`) are taken, so the draft's fix no longer fits | profile first; a fix needs a child element | L |
| S1.17 | One-shot, user-triggered layout transitions: Toggle thumb `inset-inline-start` and track `padding` (`BitToggle.scss:447-449, 499`); Pivot indicator inset/top/height (`:329, 740`); NavBar label grid/padding (`:360-382`); Extras NavPanel `min/max-width` (`:49`, reflows the page on collapse); CommandPalette switch thumb (`:599`); Dropdown and SearchBox `width` (`:927`, `:323`); Rating (`:331, 355`); Carousel and Swiper dots (`:323`, `:384`); CircularTimePicker `height` (`:739`); FullCalendar resize handles (`:928, 3080`) and a `line-height` change on `.bit-bfc-event-block:hover` (`:830-833`) | fix only alongside other work on the component; the event-block hover `line-height` is worth fixing on its own (it reflows the grid under the pointer). Accordion and Collapse animate `grid-template-rows` - inherent to height-auto animation, leave. Slider removes its transitions during drag (`BitSlider.scss:277-282`) - the pattern | L |

**Verify.** In the Chrome Performance panel, record the animation: before, Layout (or Paint) every frame; after, none.
Add a Playwright computed-style check where practical (`BitForcedColorsBrowserTests` shows the pattern). Keep every new
animation on the motion tokens and the loop factor.

**S1.9 status (2026-12-20): implemented in the working tree, not merged** (A11.10 of 06-ai.md; see PROGRESS.md). The
running step's marker and the listening microphone each draw their halo once, as a static `box-shadow` on an `::after` of
their own, and pulse it by `opacity` and `transform` (0 and `scale(0.8)` to 1 and back), which the compositor animates
alone; reduced motion stops it and keeps the static ring it showed before. In Chromium, six running steps paint 14 times
in two seconds instead of about 855, and a listening microphone none instead of 242.

**S1.1, S1.3, S1.4, S1.8, S1.10 status (2026-12-21): implemented in the working tree, not merged; S1.2 and S1.5 not done**
(see PROGRESS.md). The progress sweep, its vertical twin and the calendar's loading sweep move by `translate` in their
own units, a right-to-left bar running mirrored keyframes (a rule reaching the sweep through child combinators, as
the segment mask does) rather than a direction variable; the moving stripes are a layer one stripe wider than the bar,
translated back by one stripe a cycle; the loading bars keep the box of their tallest frame and scale about its
center; the grid placeholder's shimmer is a band of its own crossing the bar. Every one ends where the keyframes it
replaced did. In Chromium, two seconds of each lay out and paint nothing where they did about 120 times each (the
stripes and the shimmer paint, the rest lay out and paint). Not done, each a decision of what the reader sees: S1.2,
where the readout rides inside the fill, which a scale would scale too, and the fill's size is the inline style an
app's `Styles.Bar` reaches; and S1.5, where a scaled ring would scale its stroke - thin as it appears, at its
brightest, and thick as it fades - unless it becomes an SVG ring with a non-scaling stroke, a change of markup that
the compositor does not animate either.

**S1.13 status (2026-12-21): removed in the working tree, not merged** (see PROGRESS.md), with the reason the header
gives for declaring none; `BitFooterStylesheetTests` pins that the footer declares no `will-change`.

**S1.6, S1.7, S1.11, S1.12, S1.14, S1.16, S1.17 status (2026-12-22): done in the working tree or dropped, not merged** (see PROGRESS.md, whose lines give the reason of each drop).

---

## S2. Bundle size (M)

**Measured** (bytes; gzip -9 / brotli -q 11) from the 11.2.0-pre-01 packages (commit `f2d6a4632d`, 12 SCSS commits behind
`e1d44412a4`; no local build is current - re-measure in phase 0):

| Bundle | raw | gzip | br |
|---|---|---|---|
| core `bit.blazorui.css` (= fluent) | 1,549,721 | 165,711 | 115,448 |
| core fluent-dark / fluent-light | 1,534,318 / 1,532,756 | ~164,000 | ~114,500 |
| extras `bit.blazorui.extras.css` | 488,241 | 56,964 | 43,307 |
| fluent2 / material / cupertino presets | 47,806 / 45,237 / 41,318 | ~5,400 | ~4,000 |
| ai `bit.blazorui.ai.css` | 78,387 | 10,624 | 9,235 |

Largest core pieces (raw): NavBar 72.5 KB, DateRangePicker 49.7, Tag 45.3, Dropdown 44.2, Pivot 41.6, Button 41.1,
DatePicker 37.9, SearchBox 37.1, MenuButton 37.0, FileUpload 36.6. Extras: FullCalendar 84.0, RichTextEditor 33.5,
PdfViewer 31.1, Map 26.7.

**Where the bytes are.** The draft's diagnosis (color-role `@each` loops) no longer holds: each role is already one
compact rule setting private variables (`.bit-btn-pri{--bit-btn-clr:var(--bit-clr-pri);...}`), and role rules are ~16% of
the component CSS - the draft's option B is effectively done. Custom-property names are ~49% (727 KB; 25,399 `var(`
calls, public names 131 KB). Forced-colors blocks 6.5%; the `initial` reset lists 31 KB; the 278 `.bit-css-*` utilities
only 18.7 KB.

| # | Item | Change | Saves |
|---|---|---|---|
| S2.1 | NavBar drawer-query matrix (`Navs/NavBar/BitNavBar.scss:502-525, 721-733`): `@each` over 22 `$nbr-drawer-queries` emits the whole `nbr-drawer` mixin (~1.9 KB) once per query - 220 rules, 41.9 KB, 58% of the chunk | every query is a union of the six base ranges: emit six `@media` blocks, each with `:where(.bit-nbr-dq-a, .bit-nbr-dq-b, ...)` of the queries covering it (zero specificity, unchanged). A pure Sass refactor; the chunk still compiles alone | ~30 KB raw |
| S2.2 | Card's 40 width media blocks, Grid's 28 | the same grouping technique, where the rules allow | some KB |
| S2.3 | Host-default role classes: `.bit-tag-dft-<role>` emits all 17 roles (10.4 KB, `BitTag.scss:641`), only `ter` used; `.bit-btn-dft-<role>` all 17 (7.0 KB, `BitButton.scss:621`), only ter, sbg, pbg, err, pri used | emit the used roles only. Risk: the classes are reachable by apps (CLAUDE.md documents them as the host-default mechanism) - keep the ones a host can reasonably need, or document the set | ~15 KB |
| S2.4 | A server (untrimmed) app gets the full 1.55 MB unless it sets `BitBlazorUITrimAssets=true` (`buildTransitive/Bit.BlazorUI.targets:292-297, 586-589` turn trimming on for WebAssembly and `PublishTrimmed` only) | consider the scan-based trimming on by default for server publishes; at least state it prominently on the Trimming page | up to most of the bundle |
| S2.5 | Custom-property name length | not a target on its own (names are the public contract and the private ones follow the prefix rule); brotli already removes most of the repetition. Revisit only with measurements of parse time | - |

**S2.1 status (2026-12-21): measured, not done** (see PROGRESS.md). Grouping the queries by the six screen ranges (and
the five gaps of a fraction of a pixel between them, which a query spanning both still matches) leaves 11 blocks of
the drawer for 22, but takes the chunk from 72,478 to 71,543 bytes only (5,656 to 5,326 gzip): without nesting in the
compiled CSS, each of the drawer's nine rules repeats the whole `:where()` list of the queries covering its range,
up to eleven of them. The saving the plan counted on needs the markup to name the ranges a query covers (a class per
range and per gap) instead of the query, about 20 KB - a change of the classes on every prerendered navbar's root,
dropped (2026-12-22). The Sass was put back as it was.

**Measure.** Minified and brotli size per bundle; Recalculate Style time on a demo page of ~300 components before and
after; `build-assets.mjs` still adds the pieces up to the bundle byte for byte.

**S2.2, S2.3 status (2026-12-22): done in the working tree or dropped, not merged** (see PROGRESS.md, whose lines give the reason of each drop). Both measured and dropped.

---

## S3. Selectors

| # | Where | Problem | Fix | Impact |
|---|---|---|---|---|
| S3.1 | `X/DataGrid/BitDataGrid.scss:73-75`; `X/FullCalendar/BitFullCalendar.scss:139-141`; `X/RichTextEditor/BitRichTextEditor.scss:619` | always-on `.bit-x *, *::before, *::after { box-sizing }`: matching grows with the DOM nodes of the largest components | `box-sizing` on the parts that need it | L; L-M risk of layout drift |
| S3.2 | `X/MarkdownViewer/BitMarkdownViewer.scss:51, 84-86` | `.bit-mdv :where(*:not(...)):not(...) { all: revert }`: a universal rightmost compound tests every element of the page, each match reverts every longhand, and 48 rules carry an ancestor-walking `:not(:where(:is(.bit-mdv-tpl, .math) *...))` suffix | profile a long document first; then narrow the reset to the element types the renderers emit, or `@scope` once the supported engines allow it | L-M; M risk (isolation from page resets) |

The draft's "only two universal selectors" was wrong; the others are state-only (Modal, Dialog, PullToRefresh,
Loading, ButtonGroup, Toggle in forced colors) or child `> *` forms, which are cheap.

**S3 status (2026-12-22): done in the working tree or dropped, not merged** (see PROGRESS.md, whose lines give the reason of each drop). Both measured with their rule taken out of the page and dropped: 0.1 ms for one grid, 3 ms for 200 viewers.

---

## S4. `content-visibility` for long transcripts (M)

The AI message list draws up to 60 messages plus the pages scrolled in (`AI/MessageList/BitAiMessageList.scss`).
`content-visibility: auto; contain-intrinsic-size: auto 160px` on `.bit-aicms` (`AI/ChatMessage`, `:19`), excluding the
last few messages, lets the browser skip off-screen ones. Risk M: the stick-to-bottom scroll math and scroll-height
estimates need testing in every engine. Do it after `06-ai.md` A1-A2.

**S4 status (2026-12-22): done in the working tree or dropped, not merged** (see PROGRESS.md, whose lines give the reason of each drop). Dropped: the layout containment breaks the full-screen artifact, and the estimated heights the script that follows the newest message.

---

## Not issues (checked)

- No `transition: all` in any package.
- Overlay selectors are cheap: 18 rules, every rightmost compound keyed on `[bit-theme-overlay~=...]`.
- 573 custom properties in `:root` - normal for a themed library.
- All 37 `@property` registrations are `inherits: false` (Card, Accordion, Embed, Icon, Sticky, general).
- `backdrop-filter` is opt-in everywhere (Dialog, Modal, Panel, Overlay, NavPanel default to none; Header/Footer only
  with Translucent Fill); the FullCalendar resize preview's and ResourceTimeline overlay's blurs are transient.
- Already transform/opacity-only: every spinner (`spinner-ring`, `Styles/functions.scss:514-528`), Shimmer, the SnackBar
  and Message progress bars, the Badge pulse, PdfViewer progress; PdfViewer pages use `contain: strict`; Virtualize puts
  `will-change` on the moving block only.
