# BitResourceTimeline engine tests

Tests for the BitResourceTimeline rendering engine - the TypeScript in
`src/BlazorUI/Bit.BlazorUI.Extras.Scheduling/Components/ResourceTimeline/` - run against
the modules the Scheduling package's build compiles it into
(`Bit.BlazorUI.Extras.Scheduling/wwwroot/scripts/modules/BitResourceTimeline*.js`).

## Running them

`BitResourceTimelineScriptTests` (the MSTest file beside this folder) runs the
whole suite as part of `Bit.BlazorUI.Tests`, and fails with node's report when
any of it fails. It is inconclusive only where no `node` can be started.

To run them directly, build `Bit.BlazorUI.Extras.Scheduling` first (that is what writes the
modules - they are not checked in), then, from the repository root:

```bash
node --test "src/BlazorUI/Tests/Bit.BlazorUI.Tests/Components/Extras/ResourceTimeline/Scripts/"*.test.mjs
```

The fixture finds the modules relative to its own location; set the
`BIT_RTM_MODULES` environment variable to a folder to load them from somewhere
else (the MSTest wrapper passes the source checkout's folder this way).

Requires a Node.js that detects ES module syntax in a `.js` file on its own
(22.7+, or 20.19+). There are no npm dependencies and no `package.json` - these
use node's built-in test runner and `node:assert`, so nothing needs installing.

## How the modules are loaded

The compiled files are lazy ES modules written for a browser: each one adds its
class to the global `BitBlazorUI` namespace it finds on `window` instead of
exporting it, and `handleKeyDown` asks the core library's
`BitBlazorUI.Utils.isComposingKey` about every key. `helpers/engine-fixture.mjs`
therefore sets `window` to `globalThis`, stands in for `isComposingKey` (with
the core library's logic), imports `BitResourceTimelineEngine.js` (which imports
the zoned-time and tooltip modules), and exports the classes read off the
namespace: `ResourceTimelineEngine`, `ResourceTimelineZonedTime` and
`ResourceTimelineTooltip`, with `ZonedTime`, `Tooltip` and `utcHourBoundaries`
(the zoned-time class's static method) under the names the tests use. The HTML
and SVG renderers are loaded on demand, through `loadDomRenderers()`, and the
canvas one through `loadCanvasRenderer()`, by the one test that paints with them.

It then builds engines on the prototype with only the state the DOM-independent
methods read, so these run under plain Node with no browser or DOM shim. The
bare engine has no `config.strings`, so the built-in English strings are what the
assertions see, and its wrapper has no `setAttribute`, so the `data-bit-esc`
claim is a no-op unless a test gives it one.

## What is covered

| File | Area |
| --- | --- |
| `time-axis.test.mjs` | Zoned hour boundaries, DST transitions, tick density, `addDays` calendar steps, day walks through a DST change that skips midnight, wall-clock and continuous snap, `Hour12`, `FirstDayOfWeek`, Gregorian month and year labels under a locale of another calendar |
| `allocation-index.test.mjs` | Per-resource index, stacking lanes (time overlap, label clearance, and label/delay-bar collisions across zoom levels), incremental re-index on edit, invalid-row sanitize, `MaxStackLanes` overflow, windowed merge by id (the payload is what stays loaded), a window of another session dropped, the relayout after one, the needed range within the fetched one |
| `engine-state.test.mjs` | Resource hierarchy, coordinate mapping, row heights, options, selection, resource-axis resize clamp, upper-lane marquee, Shift-range select, selection-changed notify, a data load reporting the selection it drops, the rows reported only when they change, the windowed relayout checking the loaded window, `whenRendered` without an animation frame |
| `scene.test.mjs` | Scene building, the stale state pooled/refilled bar nodes can leak between frames, the date row's pinned titles and how it thins as the zoom drops (days, runs of days, weeks, months, quarters, years - aligned to the calendar and the axis zone), and the title widths the step is picked from (every weekday with every month, measured per format on demand, once per locale and date font, again once a web font loads, or once a text measures differently without an event); the labels at the edges of the axes: names shortened to the column by whole characters, right-to-left ones too, hour labels moved in and spaced for it, a title for a view too narrow for any, the measured widths dropped with the data they came from |
| `group-separators.test.mjs` | `groupSeparators`: which rows a separator goes above (where a group begins or ends among its siblings, up to `maxDepth`, collapsed groups too), the room it takes between the rows, a point over it hitting no row while a drop goes to the nearer row and the first focus and the scroll anchor to the row below, its strips in the scene (band, borders, dashed, dotted and double, colors falling back to the axis border, clipped under the time axis), the grid line it replaces, `setOptions` and the gap the rows reported to the template overlay carry |
| `edge-labels.test.mjs` | `collapseMatchingEdgeLabels`: matching facing labels of neighbouring bars drawn once, centered in the gap, without stacking them (both drawn when the word does not fit), the gap's delay bars and icons, placeholders, overlaps, bars too narrow for labels, a merged pair kept on one lane or capped, the +N marker past it, the zoom and option changes and the rows a zoom redoes, the scene's labels (a culled first bar, the label threshold), a narrow first or second bar under `alwaysShowBarTexts` |
| `sticky-labels.test.mjs` | `stickyBarLabels`: the labels and icons centered on a bar (and a section's centered content) at its center while in view, pinned to the edge of the bars area while it is scrolled out on either side, leaving with the edge of the bar, a label wider than its bar staying centered without holding the others back, one wider than the bars area centered in it, the center icons kept clear of the icons inside the bar and a section's centered content stepping aside for them (or left out), the start/end labels and the edge-anchored section text left beside their edges, the option off |
| `bar-texts.test.mjs` | Bar texts: where each of the eight positions anchors its label (top and bottom at the start edge, center and end edge, start and end beside the bar), a text's color, font and offsets in the scene (a shared end text too), empty and missing texts, `stickyBarLabels` holding the edge-aligned ones in view and letting them leave with their bar while the centered one keeps clear of them, a text overlapping one drawn before it on its line left out, a font the canvas cannot parse falling back to the bar-label font, the line height read off a font's size and not its line height, the room measured past the other edge and in a text's own font, which text names the bar, and `alwaysShowBarTexts` drawing every text of a line and the texts (not the icons) of a bar under the label threshold, every text staying at its own bar, up to the edge of the view, and the stacking left to its own options: with them on, bars whose texts collide are stacked at every zoom so that none is drawn over another |
| `placed-texts.test.mjs` | The texts of a bar besides its eight fixed ones - past its corners, placed along it by a percentage or a time, and both around its sections: their anchors, the line the sections' ones have to themselves under `stackOnLabelCollision` and share without it, the room they take in the row (what its padding is short of, none for a section an edit left outside its bar) and on the lane, what is left out where two are in each other's way (or moved aside under `alwaysShowBarTexts`), the lines moved out past the start and end texts of a thin bar, the texts of a section at the end of its bar set past the bar's icons and delay bars, a merged edge label and what is in its place or in its way, `stickyBarLabels` holding a section's texts in view and giving way to a placed text on its own side alone, and random bars at several zooms on which no text is drawn over another |
| `always-show-texts.test.mjs` | What `alwaysShowBarTexts` asks of the rest of the engine: rows higher than the view (hit testing, a row's name, scrolling to a bar, the row a zoom or an options change holds, the edit preview), clusters wider than it (where the +N marker goes and what it keeps clear of, a hidden bar drawn while it has the focus), a bar's texts clear of its icons, of each other under `stickyBarLabels` at every scroll position and of a bar `minBarWidth` widens, offsets that move no bar, texts in view of a bar that no longer is, cut off right-to-left section texts, and lanes kept across a window loaded on demand |
| `bar-sections.test.mjs` | Bar sections: time/percent bounds and their precedence, clamping to the bar, text and icon placement and fit, and `alwaysShowBarTexts` cutting off the texts that do not fit, with the icons giving way to them |
| `view-scroll.test.mjs` | Where the viewport lands on the first load and across reloads, the `panByDays` day/week steps (24-hour, `panToDayStart`, and per-call override), `zoomToDays` fitting N days into the viewport, the "now" indicator's refresh timer, `OnViewChanged`, and `scrollToAllocation` |
| `tooltip.test.mjs` | Show delay, subject switching and viewport-edge flipping, the `bit-rtm-ttp` class that styles the element and `setStyle`, against a minimal DOM stub; what a hover resolves to and the text it asks for, including `+N` overflow markers |
| `hit-test.test.mjs` | `_barAt` click tolerance, resize handle vs move, locked bars, stacked-lane Y, overflow hits, `_pointerHit` regions, double-click pairing, click-select notify |
| `renderer-contract.test.mjs` | `buildScene()` bar ids, non-overlap within a row, weekend/off-hour bands, surface stripes (days, shifts, rows, checker, bands, and which axis row they tint once the date row is coarser than they are), `Hour12` tick labels; the HTML and SVG renderers' `data-bar-id` elements, group separators, hour labels and shortened names, against a minimal DOM stub, and the names and hour labels the canvas renderer draws, against a context that records them |
| `edit-commit.test.mjs` | Move/resize commit, overlap refuse, delete, multi-move accept/reject (re-filed and laid out once per move and per revert), whole-millisecond previews of a continuous drag, a held keyboard edit waiting for the host |
| `strings-theme.test.mjs` | The `strings` option (built-in English fallback, key-by-key override, unknown-key warning, composite formats, announcements), the `BitResourceTimeline` console prefix, and `setTheme` layering: theme colors under explicit option colors, the theme's font family only for fonts no option set, a font of the options resolved by the host |
| `disabled-escape.test.mjs` | `disabled`: no press, click, edit, marquee, context menu or keyboard selection, paging still works, switching it on cancels a marquee; the `data-bit-esc="claim"` the wrapper carries exactly while a selection exists; keys pressed during an IME composition |

## Conventions

- **Test against an oracle, not against the implementation.** The hour-boundary
  tests compare with a deliberately naive minute-by-minute scan. When both the
  code and its test encode the same clever idea, they agree on the same bug.
- **Prefer absolute invariants.** `indexViolations()` checks properties that
  must hold on their own terms (rows sorted, scan bounds cover their contents,
  nothing lost or duplicated) rather than only diffing against a full rebuild -
  a bug present in both paths passes a differential check.
- **Anything needing real layout belongs in a browser.** Hit-testing is covered
  here against engine geometry (`_barAt`, marquee Y, overflow labels). Renderer
  *paint* (canvas pixels, scrollbar clamping) is not; `renderer-contract.test.mjs`
  asserts the display list instead, and only the elements the HTML and SVG
  renderers make for it. The tooltip's look lives in the stylesheet's
  `bit-rtm-ttp` rule now, so its tests assert the class rather than inline
  styles.
- **Keep the fixture in step with the constructor.** When the engine gains a
  field that a DOM-independent method reads, `makeBareEngine` initialises it to
  the constructor's default.
