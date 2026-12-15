# Bit.BlazorUI Performance Tests

This folder contains browser tests for Bit.BlazorUI components using Playwright: performance tests, and the browser
regression tests that need a real browser's layout, focus or timing.

## Structure

```
Performance/
├── Bit.BlazorUI.Tests.Performance.TestHost/                # Blazor Web App hosting the test pages
│   ├── Components/
│   │   ├── App.razor                                       # Picks where the performance pages run
│   │   ├── Routes.razor
│   │   └── Pages/                                          # The pages the browser regression tests drive, and Home.razor
│   ├── Program.cs
│   └── Bit.BlazorUI.Tests.Performance.TestHost.csproj
│
├── Bit.BlazorUI.Tests.Performance.TestHost.Client/         # WebAssembly project holding the performance pages
│   ├── Components/
│   │   ├── ClientRoutes.razor                              # Their router in the browser
│   │   └── Pages/                                          # BitActionButtonPerf.razor, BitDropdownPerf.razor,
│   │                                                       # BitDataGridPerf.razor, BitFullCalendarPerf.razor
│   ├── Program.cs
│   └── Bit.BlazorUI.Tests.Performance.TestHost.Client.csproj
│
├── Bit.BlazorUI.Tests.Performance/                         # The Playwright test project
│   ├── PerformanceTestBase.cs                              # Base class: starts the test host, owns the browser and the page
│   ├── RequiresBrowserAttribute.cs                         # Makes every class opt-in (RUN_BROWSER_TESTS=1)
│   ├── Bit*BrowserTests.cs                                 # The performance tests (BitActionButtonBrowserTests,
│   │                                                       # BitDropdownBrowserTests, BitDataGridBrowserTests,
│   │                                                       # BitFullCalendarBrowserTests) and the browser regression tests
│   └── Bit.BlazorUI.Tests.Performance.csproj
│
├── Bit.BlazorUI.Tests.ComponentAllocations/                # A console benchmark of what component instances allocate (see below)
│
├── Bit.BlazorUI.Tests.PdfPerformance/                      # A console benchmark of the PDF engine (see below)
│
└── README.md
```

## Prerequisites

The [buffered PDF engine benchmark](Bit.BlazorUI.Tests.PdfPerformance/README.md) is a separate console diagnostic for parsing/rendering and before/after byte-reading costs. It does not need Playwright or a test host.

The [component allocation benchmark](Bit.BlazorUI.Tests.ComponentAllocations/README.md) is another: what creating, keeping and re-rendering many instances of a component allocates, compared between two revisions. It does not need Playwright or a test host either.

1. The .NET SDK that `src/global.json` pins. A Debug build targets `net11.0` only; pass `-p:BuildAllTfms=true` to
   build `net10.0` as well.
2. Playwright browsers installed

## Setup

### Install Playwright Browsers

After building the Bit.BlazorUI.Tests.Performance project, install the required browsers:

```bash
pwsh bin/Debug/net11.0/playwright.ps1 install
```

Or on Linux/macOS:

```bash
./bin/Debug/net11.0/playwright.sh install
```

# Running Tests

## Test Host

The test host is a Blazor Web App that provides the pages the tests drive. The first test starts it
(`dotnet run` on the same target framework as the test run) unless a host already answers on its URL, which the run
then uses as it is.

The browser regression pages run on the server (InteractiveServer). The performance pages live in
`Bit.BlazorUI.Tests.Performance.TestHost.Client`, a WebAssembly project, so they can run either on the server or in the
browser (InteractiveWebAssembly): the host runs them in the browser for a request carrying the cookie
`perf-render-mode=wasm`, which the tests set from `PERF_RENDER_MODE` (see [Run in WebAssembly](#run-in-webassembly)).

### Running the Test Host Manually

In the `Bit.BlazorUI.Tests.Performance.TestHost` folder:

```bash
dotnet run --urls http://localhost:5280 -f net11.0
```

Then navigate to:
- http://localhost:5280 - Home page with links to the test pages
- http://localhost:5280/perf/action-button - BitActionButton performance test
- http://localhost:5280/perf/action-button/100 - BitActionButton with 100 components
- http://localhost:5280/perf/dropdown - BitDropdown performance test
- http://localhost:5280/perf/data-grid/100000 - BitDataGrid over 100,000 rows
- http://localhost:5280/perf/full-calendar/5000 - BitFullCalendar over 5,000 events

### Test Page Controls

Each performance page (`/perf/action-button`, `/perf/dropdown`) exposes:
- `#btn-render` - Button to trigger initial render
- `#btn-clear` - Button to clear all components
- `#btn-rerender` - Button to trigger re-render

`/perf/data-grid/{rows}` renders a virtualized BitDataGrid over that many client-side rows, in 20 categories, made as
the page starts so they are not timed. After `#btn-render` it exposes:
- `#btn-sort` - Sort by price, descending ("Sorted")
- `#btn-filter` - Keep one category of the 20 ("Filtered")
- `#btn-group` - Group by category ("Grouped"), virtualized like the flat view: its group rows are rows among the others
- `#btn-reveal-last` - Scroll to the last row, which carries the class `perf-last-row` once the grid has rendered it

`/perf/full-calendar/{events}` renders a BitFullCalendar (en-US) on January 2026, with that many events spread over
2026, 200 of them weekly series at 5,000, and 50 resources. The events are made as the page starts, so they are not
timed. The page exposes:
- `#btn-render-month` - Render the month view ("Rendered")
- `#btn-render-timeline` - Render the timeline's month ("Rendered")
- `#btn-next` - Go to the next month ("Navigated")

The calendar renders after its state has changed, so the tests end their browser timing on a day it labels: January 31
for a render, February 16 (which January's grid does not show) for the next month.

Metrics are exposed via DOM elements:
- `#render-time` - Initial render time in milliseconds
- `#rerender-time` - Re-render time in milliseconds
- `#component-count` - Number of components rendered
- `#status` - Current status (Ready, Rendering, Rendered, etc.)
- `#renderer` - Where the page runs once it is interactive: `Server` or `WebAssembly`

To open a page in the browser render mode by hand, set the cookie in the browser's dev tools console and reload:
`document.cookie = "perf-render-mode=wasm; path=/"`.

## Performance Tests

Every test class here is marked `[RequiresBrowser]`, the performance ones included, so a run without
`RUN_BROWSER_TESTS=1` skips them all. Run the following command in the `Bit.BlazorUI.Tests.Performance` folder:
```bash
RUN_BROWSER_TESTS=1 dotnet test --filter "TestCategory=Performance" --output detailed
```

### Run Specific Test Categories

```bash
# Initial render tests only
RUN_BROWSER_TESTS=1 dotnet test --filter "TestCategory=InitialRender"

# Re-render tests only
RUN_BROWSER_TESTS=1 dotnet test --filter "TestCategory=ReRender"

# Memory tests only
RUN_BROWSER_TESTS=1 dotnet test --filter "TestCategory=Memory"

# Scalability tests only
RUN_BROWSER_TESTS=1 dotnet test --filter "TestCategory=Scalability"

# Stress tests only
RUN_BROWSER_TESTS=1 dotnet test --filter "TestCategory=Stress"

# Scroll tests only (BitDataGrid's)
RUN_BROWSER_TESTS=1 dotnet test --filter "TestCategory=Scroll"
```

### Run with Specific Browser

The browser comes from the `BROWSER` environment variable: `chromium` (the default), `edge` (the installed Microsoft
Edge), `firefox` or `webkit`. The Microsoft.Testing.Platform runner does not pass runsettings through, so there is no
`.runsettings` to edit.

```bash
RUN_BROWSER_TESTS=1 BROWSER=firefox dotnet test
RUN_BROWSER_TESTS=1 BROWSER=webkit dotnet test
```

### Run in WebAssembly

The performance pages run on the server unless `PERF_RENDER_MODE=wasm` moves them into the browser. Every performance
test checks that its page runs where the variable asked (`#renderer`) and fails otherwise. A value other than `server`,
`wasm` or `webassembly` (in any case) fails every test before the host is started.

```bash
RUN_BROWSER_TESTS=1 PERF_RENDER_MODE=wasm dotnet test --filter "TestCategory=Performance"
```

- Every test opens its page afresh, so each one starts the WebAssembly runtime before it measures anything; the
  measurements start once the page reads `Ready`.
- The host is started with `dotnet run`, which builds the client and does not publish it: the WebAssembly side runs
  untrimmed on the interpreter, with no AOT compilation.
- BitDropdown's three memory-leak tests read the server's heap, which holds none of the components in this mode, so
  they are reported inconclusive instead.

### Run in Headed Mode (for debugging)

```bash
RUN_BROWSER_TESTS=1 HEADED=1 dotnet test
```

### Run the Browser Regression Tests

Classes marked `[RequiresBrowser]` (see `RequiresBrowserAttribute.cs`) need a test host and installed Playwright
browsers, so they are skipped unless `RUN_BROWSER_TESTS=1` is set. They stay discoverable, so a name filter still
selects them:

```bash
RUN_BROWSER_TESTS=1 dotnet test --filter FullyQualifiedName~BitTextFieldBrowserTests
```

CI runs every test of `Bit.BlazorUI.Tests.Performance` with `RUN_BROWSER_TESTS=1`, in the `browser tests` job of
`.github/workflows/ci.blazorui.e2e.yml`.

## Performance Thresholds

Default thresholds are defined in `PerformanceTestBase.Thresholds`:

| Component Count | Initial Render | Re-render | Memory |
|-----------------|----------------|-----------|--------|
| 10              | 500ms          | 200ms     | 50MB   |
| 100             | 1000ms         | 500ms     | 100MB  |
| 500             | 3000ms         | 1500ms    | 200MB  |
| 1000            | 5000ms         | 3000ms    | 400MB  |

These thresholds are intentionally generous to account for CI/CD environment variations.
Adjust as needed based on your performance requirements.

## Results

The performance tests also write what they measured to `performance-results_chromium_server_net11.0_20261107-142530_3f9a1c2e.json`
(the browser, the render mode, the framework, the UTC time of the run and a random id, so every run - a Chromium and a
Firefox one, or a server and a wasm one, sharing a directory, or two finishing in the same second, included - keeps a
file of its own, and none overwrites another) in the run's results directory - `--results-directory`, which CI uploads with the
TRX, or `TestResults` beside the test app otherwise. No threshold reads it: it is there to compare one run with another.

- **What each test measured**, as rows of test, metric, value, unit and count (the components rendered, the cycles run):
  - `render.*` and `rerender.*`: `server` is the page's own stopwatch, from the click handler to `OnAfterRender`,
    which in wasm mode runs in the browser's .NET runtime and keeps the name. `browser` is the same click timed in the browser, from the click reaching the page to the frame after the status
    showed it was done, which takes in the round trip, the DOM changes and their layout and paint. `domNodes` is the
    page's element count at the end. `longTasks` and `longTaskTime` are the main thread's tasks of 50 ms or more in
    between and how much of their time fell in between, which only Chromium-based browsers report. BitActionButton's
    scalability and 2000-component stress tests record their renders the same way.
  - `sort.*`, `filter.*` and `group.*`: BitDataGrid's, the same way, with the row count as the count.
  - `scrollToEnd.*`: BitDataGrid's scroll to its last row, timed in the browser alone, up to the frame after that row
    was rendered (`MeasureInBrowserUntilAsync`); the page's stopwatch does not see the rows its virtualization
    renders after the scroll.
  - `renderMonth.*`, `renderTimeline.*`, `nextMonth.*` and `nextTimelineMonth.*`: BitFullCalendar's, with the event
    count as the count, the browser's time ending on the day the calendar labels (`MeasureInBrowserUntilAsync`).
  - `render.timePerComponentGrowth`: the scalability test's time per component at its largest count, over the cheapest.
  - `rerender.server.mean` and `.max`: BitActionButton's repeated re-renders.
  - `renderClearCycle.mean`: BitActionButton's render and clear cycles, as the test runner timed them.
  - `jsHeap` and `jsHeapIncrease`: BitActionButton's JS heap after rendering, also Chromium only.
  - `serverHeapGrowth.early` and `.late`: BitDropdown's mount and unmount windows; `serverHeapGrowth` alone, its heap
    growth after the count of cycles.
- **What it was measured on**:
  - the OS, the CPU model and its cores, the memory, and whether it ran on CI;
  - the browser and its version;
  - `renderMode`: where the performance pages ran, `InteractiveServer` or `InteractiveWebAssembly`, which every test
    checked on its page;
  - the SDK, and the runtime and configuration of the test run;
  - the commit;
  - the host's own account of itself from `/api/environment`: the configuration it was built in, its runtime and its GC
    mode.

The browser timing is a `performance.measure` named `bit-perf`, between the marks `bit-perf:start` and `bit-perf:end`,
so a trace of the page recorded in the browser's dev tools shows it as well.

### A baseline is measured in Release

The test run starts the host in the configuration the tests were built in, so a Release build of the tests measures a
Release host, and a Release WebAssembly client with it. A Debug host (CI's) is no baseline: the `configuration` of the host in the results says which one it was.

```bash
dotnet build Bit.BlazorUI.Tests.Performance -c Release -f net11.0
cd Bit.BlazorUI.Tests.Performance
RUN_BROWSER_TESTS=1 dotnet exec bin/Release/net11.0/Bit.BlazorUI.Tests.Performance.dll --filter "TestCategory=Performance" --results-directory ../perf-results
```

A host already answering on the URL is reused whatever it was built in, so stop one started by hand in Debug first.

## Troubleshooting

### Test Host Doesn't Start

1. Check if port 5280 is available - a host already answering there (another checkout's) is reused, so set `TEST_HOST_URL` (e.g. `http://localhost:5281`) to run against a host of your own
2. Verify the TestHost project builds successfully
3. Check the test output for error messages

### Memory Tests Show

Memory API (`performance.memory`) is only available in Chromium-based browsers.
Run tests with Chromium browser for memory measurements.

### Tests Timeout

1. Raise `PerformanceTestBase.DefaultTimeout`, or pass a longer `Timeout` to the individual wait call
2. Check if the test host is starting properly
3. Reduce component count for initial debugging

### Playwright Browsers Not Found

Run the Playwright install script:
```bash
pwsh bin/Debug/net11.0/playwright.ps1 install
```

## Adding Tests for New Components

1. Create a new test page in `Bit.BlazorUI.Tests.Performance.TestHost.Client/Components/Pages/`, so it runs in either
   render mode (a browser regression page goes in the host's `Components/Pages/` instead):
   ```razor
   @page "/perf/your-component"
   @page "/perf/your-component/{Count:int}"
   
   <!-- Follow the pattern in BitActionButtonPerf.razor, #renderer included -->
   ```

2. Create a new test class in `Bit.BlazorUI.Tests.Performance` project:
   ```csharp
   [TestClass]
   [TestCategory("Performance")]
   [TestCategory("Browser")]
   [RequiresBrowser] // opt-in: RUN_BROWSER_TESTS=1 dotnet test --filter FullyQualifiedName~YourComponentBrowserTests
   public class YourComponentBrowserTests : PerformanceTestBase
   {
       // Follow the pattern in BitActionButtonBrowserTests.cs: open the page with OpenPerformancePageAsync
   }
   ```
