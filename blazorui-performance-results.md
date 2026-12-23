# bit BlazorUI performance results (#15525)

Branch `msynk/15525-blazorui-performance` (`dcfe330f57`) compared with `develop` (`57ba7211b6`), measured on 2026-12-23. The chart figures also include two chart fixes that are not committed yet (see [Chart fixes](#chart-fixes)).

Most scenarios are clearly faster, and WebAssembly gains the most. The few that are slower or unchanged are listed under [Worse or unchanged](#worse-or-unchanged).

All figures are develop → branch.

## WebAssembly (time in the browser)

| Scenario | Develop → branch | Change |
|---|---:|---:|
| Chart, 10k points: hover 60 points | 281.7 → 26.9 s | -90% |
| Chart, 10k points: page re-render | 4,735 → 445 ms | -91% |
| Chart, 10k points: first render | 8.6 → 5.7 s | -34% |
| Chart, 10k points: 10 wheel zoom steps | 25.9 → 20.7 s | -20% |
| Closed Dropdown, 1,000 items: page re-render | 167 → 15 ms | -91% |
| Dropdown, 1,000 items: open | 308 → 77 ms | -75% |
| 500 Dropdowns: first render | 1,540 → 553 ms | -64% |
| DataGrid, 100k rows: filter | 889 → 257 ms | -71% |
| DataGrid, 100k rows: scroll to end | 298 → 125 ms | -58% |
| DataGrid, 100k rows: sort | 1,189 → 951 ms | -20% |
| FullCalendar, 5k events: next month | 2,195 → 658 ms | -70% |
| FullCalendar, 5k events: first month render | 1,444 → 590 ms | -59% |
| AI chat: time to first token | 465 → 150 ms | -68% |
| AI chat: main thread blocked while streaming | 999 → 62 ms | -94% |
| 1,000 ActionButtons: first render | 486 → 381 ms | -22% |

## Blazor Server

### Data sent to the browser

| Scenario | Develop → branch | Change |
|---|---:|---:|
| Chart, 10k points: hover 60 points | 82.3 → 0.28 MB | -99.7% |
| Chart, 10k points: page re-render | 2.9 MB → 0.9 KB | about -100% |
| Chart, 10k points: 10 wheel zoom steps | 20.0 → 11.6 MB | -42% |
| Chart, 10k points: first render | 9.6 → 8.1 MB | -15% |
| FullCalendar week view: hover 48 slots | 4.7 MB → 0 | -100% |
| VirtualKeyboard: 20 keys | 487 → 7 KB | -99% |
| DateRangePicker: hover 35 days | 227 → 5 KB | -98% |
| Carousel: 40 pointer moves | 19 → under 0.1 KB | about -100% |
| NumberField: 20 wheel ticks, unfocused | 2.3 KB → 0 | -100% |
| AI chat: stream a 20 KB answer | 1.37 → 0.75 MB | -45% |
| DataGrid, 10k rows: type 10 characters in search | 154 → 55 KB | -65% |
| DataGrid, 1k rows: column resize | 162 → 91 KB | -44% |
| DataGrid, 1k rows: select a row | 9.8 → 5.6 KB | -43% |

### Messages sent to the server

| Scenario | Develop → branch |
|---|---:|
| TextField: type 10 characters | 42 → 20 |
| Modal: open | about 11 → 6 |
| DataGrid, 10k rows: type 10 characters in search | 56 → 17 |

### Time in the browser

| Scenario | Develop → branch | Change |
|---|---:|---:|
| Chart, 10k points: hover 60 points | 15.8 → 2.7 s | -83% |
| Chart, 10k points: one hover, until the tooltip shows | 364 → 65 ms | -82% |
| Chart, 10k points: one hover, until painted | 556 → 75 ms | -87% |
| Chart, 10k points: page re-render | 491 → 41 ms | -92% |
| Chart, 10k points: 10 wheel zoom steps | 2.8 → 1.0 s | -65% |
| 500 Dropdowns: first render | 488 → 302 ms | -38% |
| Dropdown, 1,000 items: open | 63 → 30 ms | -53% |
| FullCalendar, 5k events: next month | 88 → 51 ms | -42% |
| DataGrid, 100k rows: filter | 48 → 33 ms | -33% |

### Chart fixes

**Entry animations.** They used to stay applied to the markers after they had finished (`animation-fill-mode: both`), which made every later paint of a large chart slow. They now end with the animation (`backwards`). The effect on this branch, on Server, measured before the chart tests were corrected (see [How it was measured](#how-it-was-measured)):

| Chart, 10k points | Without the fix | With the fix |
|---|---:|---:|
| Hover 60 points | 22.2 s | 3.1 s |
| 10 wheel zoom steps | 1.6 s | 1.0 s |

Develop has the same problem. Its hover sweep was still shorter than the branch's without the fix (about 16 s) because it missed some hovers and painted fewer frames: it handled about 99 of 117 hover events, and the branch handles all 117.

**`touch-action`.** On a chart with zoom, the script used to set `touch-action: none` once the chart was drawn, which made the browser restyle every marker a second time. It is now a class rendered with the chart. In a trial on Server with 10,000 points, having the value in place from the start took the branch's first render from 1.75 to 1.59 s, and the time until the page settled from 2.54 to 2.37 s.

## Memory and .NET time per component

### Large components

| Component | Create: memory | Create: time | Re-render: memory | Re-render: time |
|---|---:|---:|---:|---:|
| DataGrid, 200 rows × 6 columns | 11.05 → 4.58 MB | 15.0 → 8.5 ms | 2.09 MB → 13 KB | 3.3 → 0.10 ms |
| Chart, 3,000 points | 14.8 → 13.3 MB | 26.3 → 19.0 ms | 13.75 → 0.47 MB | 20.0 → 1.6 ms |
| Nav, 200 items | 2.04 → 1.29 MB | 2.82 → 1.93 ms | 1.33 MB → 12 KB | 2.42 → 0.06 ms |
| ChoiceGroup, 200 items | 702 → 643 KB | 0.84 → 0.79 ms | 464 → 15 KB | 0.69 → 0.06 ms |
| Closed Dropdown, 200 items | 547 → 7 KB | 0.85 → 0.03 ms | 368 → 1 KB | 0.53 → 0.01 ms |

A closed Dropdown no longer renders its items, so part of its saving moves to the moment it is opened.

### Basic components

All 22 basic components measured allocate 15–56% less when created. For example:

| Component | Create | Re-render |
|---|---:|---:|
| Button | 5.8 → 2.7 KB | 4.1 → 1.9 KB |
| TextField | 8.1 → 4.9 KB | 4.2 → 3.8 KB |

## Component re-renders

| Scenario | Before → after |
|---|---:|
| Select a row in a 1,000-row DataGrid: cells rendered | 10,000 → 0 |
| Page re-render with a closed 200-item Dropdown: items rendered | 200 → 0 |
| Type in a TextField (focus, 10 characters, blur): field renders | 35 → 13 |
| Change one field in a 20-input form: input renders | 40 → 21 |

The "before" counts were recorded on 2026-12-16, before the work started. The branch's tests confirm the "after" counts.

## Worse or unchanged

- **Chart first render on Server:** no real change in the browser (1.76 → 1.75 s). Until the chart is drawn at the size of its container, it is 2.6 → 2.5 s, which is within the variation between runs.
- **Opening a 1,000-item Dropdown on Server:** sends 579 KB instead of 50 KB, because the items now load on opening. It still opens in half the time.
- **`BitText`:** about 0.1 µs slower to create. `BitIcon` takes the same time as before.
- **No real change on Server:** re-rendering a DataGrid with the same rows.
- **Script size:** the core script is 1.5 KB larger gzipped (74.4 → 75.9 KB).

## How it was measured

- **Machine:** Intel i9-10900, 32 GB RAM, Windows 10, .NET 11.0.1, headless Chromium 160, Release builds.
- **Harness:** the branch's own performance tests and allocation benchmark, run against both versions.
- **Runs:** Server and memory figures average two runs per version. WebAssembly had one run per version, so treat small differences there as noise.
- **Chart figures:** both versions were measured again with both chart fixes on the branch and corrected chart tests. A responsive chart is drawn at a default size and then again at its container's. The re-render, hover and zoom tests now wait for that second drawing, which they used to count as their own (2.6 MB), and the data sent by a first render now includes it.
- **One hover:** measured separately, before the `touch-action` fix. It is the median of 54 hovers, moving the pointer only after the previous one was painted.
- **WebAssembly build:** untrimmed and without AOT, so a published app will have different absolute times.
- **Test results:** no failures. Three server-memory tests don't apply to WebAssembly and were skipped there.
