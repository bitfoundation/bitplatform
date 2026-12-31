# Bit.BlazorUI E2E Tests

End-to-end tests of every non-legacy component of `Bit.BlazorUI`, `Bit.BlazorUI.Extras`, the packages split out of it
(`Bit.BlazorUI.Extras.Chart`, `.DataGrid`, `.Editors`, `.FileManager`, `.Pdf` and `.Scheduling`) and `Bit.BlazorUI.AI`,
driven in a real browser with Playwright against a host that renders each component in every configuration its features
need - on the server (InteractiveServer) or in the browser (InteractiveWebAssembly), whichever mode the run asks for.
Where the unit tests (`Tests/Bit.BlazorUI.Tests`) pin the markup a component renders, these pin what a user gets: the
scripts, the stylesheets, the keyboard, the pointer, the focus, the layout and the round trips, in every engine.

## Structure

```
E2E/
├── Bit.BlazorUI.Tests.E2E.TestHost/        # the ASP.NET Core host
│   ├── Components/App.razor                # picks the render mode per request (e2e-render-mode cookie)
│   ├── Program.cs                          # services, upload endpoints, /api/server-errors
│   └── wwwroot/                            # the host's own stylesheet and the sample files pages serve
│
├── Bit.BlazorUI.Tests.E2E.TestHost.Client/ # WebAssembly project holding the pages, so each runs in either mode
│   ├── AI/                                 # the AI package's setup: the scripted transport, its scripts and tools
│   ├── Components/
│   │   ├── Routes.razor
│   │   ├── Shared/E2EStatus.razor          # the status line every page carries ("Ready" once interactive)
│   │   ├── Shared/E2ESection.razor         # one titled, id-ed section per feature
│   │   └── Pages/<Category>/Bit<Component>E2E.razor   # @page "/e2e/<component>"
│   └── Program.cs                          # the browser-side services, the same the host registers
│
├── Bit.BlazorUI.Tests.E2E/                 # the Playwright + MSTest project
│   ├── E2ETestBase.cs                      # host and browser lifecycle, OpenAsync, error capture
│   ├── E2ETestRun.cs                       # run-wide cleanup and the parallelization setting
│   ├── E2ERetryAttribute.cs                # the second attempt of a failed test, and the report of a flaky one
│   ├── E2EAxe.cs                           # the axe-core scan, its suppressions and their policy
│   └── <Category>/Bit<Component>E2ETests.cs
│
└── Bit.BlazorUI.Tests.E2E.Demo/            # axe-core over every page of the published demo site (its own README)
```

## Running

Build the solution once (`dotnet build src/BlazorUI/Bit.BlazorUI.slnx`), install the Playwright browsers once
(`pwsh Bit.BlazorUI.Tests.E2E/bin/Debug/net11.0/playwright.ps1 install`), then in `Bit.BlazorUI.Tests.E2E`:

```bash
dotnet test -f net11.0
```

The first test starts the host (`dotnet run` of the TestHost on `http://localhost:5290`) and the run stops it at the
end. To pay the host's build once across runs, or to debug a page by hand, start it yourself and the run attaches to
it:

```bash
dotnet run --project Bit.BlazorUI.Tests.E2E.TestHost --framework net11.0 --urls http://localhost:5290
```

That host is a Debug build. CI runs a Release one (see CI), which is not the same code: the libraries' bundles
(`bit.blazorui*.js`) are minified, the IL is optimized, and the WebAssembly client carries no symbols and no hot
reload agent. A test that fails only in CI is reproduced against the same build:

```bash
dotnet build Bit.BlazorUI.Tests.E2E.TestHost -c Release -f net11.0
dotnet run --project Bit.BlazorUI.Tests.E2E.TestHost -c Release --no-build --framework net11.0 --urls http://localhost:5290
```

| Variable | Meaning |
|----------|---------|
| `E2E_RENDER_MODE` | `server` (default, InteractiveServer) or `wasm` (InteractiveWebAssembly) |
| `BROWSER` | `chromium` (default), `edge`, `firefox` or `webkit` |
| `HEADED=1` | watch the browser |
| `E2E_HOST_URL` | the host to drive instead of `http://localhost:5290` |

Filter as usual: `dotnet test -f net11.0 --filter "FullyQualifiedName~BitButtonE2ETests"`. Test classes run four at
a time (`E2ETestRun.cs`); the tests of a class run in order. The whole suite is about 7,500 tests (`dotnet exec
bin/Debug/net11.0/Bit.BlazorUI.Tests.E2E.dll --list-tests` counts them) and takes roughly a quarter of an hour on
Chromium. On a loaded machine a Blazor Server circuit can time out or a fast keystroke can be
lost; a test that fails only in the full run and passes alone is load, not a regression.

So a failed test is run once more before it counts (`E2ERetryAttribute`). Every test class carries `[E2ERetry]` next
to its `[TestClass]`, since MSTest reads it off the class itself and not off `E2ETestBase`, which fails a test of a
class without it. A test that passes on its second attempt passes, and says so: the attempt that passed carries the
first one's failure in its output (in the TRX), and on GitHub Actions the job's summary lists it under "E2E tests that
passed only on their second attempt". A regression fails both attempts. A test that keeps turning up in that list is
flaky and is fixed, not left to its retry.

If `dotnet test` reports that zero tests ran, run the built assembly directly:

```bash
E2E_HOST_URL=http://localhost:5290 dotnet exec bin/Debug/net11.0/Bit.BlazorUI.Tests.E2E.dll --filter "FullyQualifiedName~BitButtonE2ETests"
```

## Writing a page and its tests

- One page per component at `/e2e/<component>` (`Pages/<Category>/Bit<Component>E2E.razor`), made of `E2ESection`s,
  one per feature, each with a stable `Id` the tests reach it by, and ending with `<E2EStatus />` (or one with a
  `Status` the page sets when something of its own is done). Everything the tests read back - a bound value, how often
  an event fired, what it fired with - is written into the page as text in an element with an id, never inferred.
- One test class per component (`<Category>/Bit<Component>E2ETests.cs : E2ETestBase`), one test per feature, named
  for what the user does and sees. A test opens the page with `OpenAsync("/e2e/<component>")` and drives the real
  component: real clicks, real keys, real focus, the computed styles of the real stylesheet.
- A test fails at cleanup on any uncaught page error or console error its page raised; a test whose subject is an
  error sets `AllowConsoleErrors` (or `AllowPageErrors`). A test that ends inconclusive (a library its page needs could
  not be loaded from its CDN) has them written to its output instead. A test leaves a page only through the base's
  `OpenAsync`, `ReloadAsync` or `OpenPreviousAsync` (or by ending), never `Page.GotoAsync` or `Page.ReloadAsync`: they let go of the errors
  that only say the connection of the page being left is gone, which Firefox raises as it keeps running that page's
  scripts after closing its connection. Everything the page raised before it is left is caught up with first, so a
  connection that dropped while the page was on screen still fails the test - and so does one the page arrived on lost
  on its way to its first render, even when it came back in time: every page records its own (a script the base adds
  to every page of the context), which the base reads once the page is ready.
  `AssertNoServerErrorsAsync` reads what the host logged for the circuits of the pages this test visited (the host
  records which pages each circuit was on), so a neighbouring test's error never fails it.
- Read state through Playwright's auto-waiting assertions (`Expect(...)`), never a one-off read right after an
  action: every change is a round trip to the server, and a transition may still be running.
- A category whose tests share helpers keeps them in a file of its own (`ButtonsE2EHelpers.cs`,
  `InputsE2EHelpers.cs`, `NotificationsE2EHelpers.cs`, `SwipeTrapE2EHelpers.cs`, `BitDataGridE2ETestBase.cs`,
  `BitDropdownE2ETestBase.cs`, `BitDatePickersE2ETestBase.cs`).
- A test that opens more than one file picker calls the base's `KeepTakingOverFilePickers()` before `OpenAsync`, so a
  picker Firefox opens after `RunAndWaitForFileChooserAsync` has stopped listening is still Playwright's, not a native
  one that blocks the next (#15625). It is in the base because the Inputs and Extras categories both need it.
- A class that holds what it times to a limit is `[DoNotParallelize]`: the tests beside it take the same cores, and a
  runner has few. Its page builds the large data only one test needs when that test asks for it, not as it opens.
- An engine-specific gap is skipped with `Assert.Inconclusive` behind `IsFirefox` / `IsWebKit`, with the reason.
- A box that takes text gets a test of typing fast over a slow connection: it calls `SlowDownTheConnectionAsync()`
  before `OpenAsync` and types with `TypeFastAsync`, a key every 15 ms while every message the page sends waits
  30 ms, so the answers to the first keys arrive while the rest are typed. On Blazor Server a box that writes its own text into itself loses keys that way (#15660).
- A box .NET sets something up on after its render, or answers the focus of, gets a test of typing before any of that
  arrives: `TypeBeforeTheSetupAsync` shows the box over a connection slowed down far more and types half of the text at
  once, the other half after everything late has landed (#16003).

## Accessibility scan

`AssertNoAxeViolationsAsync("#section")` runs axe-core (`Deque.AxeCore.Playwright`) over one element of the page, a
component's root or one section, against the WCAG 2.0, 2.1 and 2.2 A and AA rules, and fails with every violation it
finds: the rule, the elements and what is wrong with each. `BitButtonE2ETests` scans each section of `/e2e/button`
(`Axe_EachSection_HasNoWcagAOrAAViolation`); other suites take it up one component at a time.

Fix a violation of the component's own rather than suppress it. One that cannot be fixed in the same change is let
through with an `AxeSuppression`: one rule, on the elements one selector finds, with the reason, and either the link of
the issue that tracks the fix (`AxeSuppression.KnownIssue`) or, for a violation the page renders on purpose for another
test to check, `AxeSuppression.Fixture`. A suppression that matches nothing fails the scan. `E2EAxe.cs` has the whole
policy. Passing the scan is necessary, not sufficient: the keyboard, the screen readers and every state a test does
not reach are still checked by hand.

The demo site is audited too, whole pages at a desktop and a phone viewport and with no suppressions at all, by
`Bit.BlazorUI.Tests.E2E.Demo` (see its README): what this suite scans is a component on a test page, what that one
scans is what the site and its apps ship.

## AI pages

No model answers the AI components here: both hosts register `Bit.BlazorUI.AI` with `AddBitBlazorUIAIServices(E2EAiSetup.Configure)`
(`TestHost.Client/AI`), whose transport, `E2EAiTransport`, plays one of the named scripts of `E2EAiScripts` - deterministic
text, ids and numbers, and no pause between their events unless a page asks for one. Between them they stream Markdown,
code, reasoning, a status, tool calls (one that runs, one that waits for approval, two at once, one reporting progress,
one that fails, one the provider ran), agent runs (completed, asking for input, failed), citations, artifacts (and a
revision), structured data, a form, generative UI (`E2EAiCard`, registered as `e2e_card`, and one nobody registered), an
image, a file, errors (one that recovers on retry), usage, a long reply, an empty one and one that hangs until stopped.
The tools the scripts call (`E2EAiTools`) and the models of the catalog (`E2EAiModels`) are registered with them.

A `BitAiChat` with no `Session`, and any session `BitAiChatSessionFactory` creates, answers with the registered transport,
which picks its script - first match wins - from:

1. the transport itself, for a session the page makes: `new BitAiChatSession(E2EAiTransport.For(E2EAiScripts.Markdown))`;
2. the first word of the user message that last named a script, so a test can type `tool-approval` (or `agent-input
   migrate it`) and the turns that follow it - the answer to the agent's question, the revision of an artifact - keep
   playing that script until another message names one;
3. the page's choice: `@inject E2EAiScriptSelection AiScript` and `AiScript.Script = E2EAiScripts.Agent;` in
   `OnInitialized`;
4. the page address's `?script=`;
5. `echo` ("You said: ...").

A pace between the events - to see a reply stream in, or press stop while it does - comes from `E2EAiTransport.For(script,
delayMs)`, `E2EAiScriptSelection.DelayMs` or `?delay=`; the `hang` script streams one sentence and then waits for the stop.
The `throw` script is a transport throwing, which the session logs as a server error; the `error` scripts end the turn
with an error event instead, which logs nothing.

## Render modes

The pages under `/e2e/static/` are the exception: `App.razor` renders them without an interactive router, as an app with
interactivity per component does, and each names the render mode of its interactive parts itself (`SurfaceBackStaticE2E`).

Every other page runs in both modes: the tests put an `e2e-render-mode` cookie on each browser context (from
`E2E_RENDER_MODE`) and the host renders the page with that mode. A test that genuinely differs between the two branches
on `IsWasm`; everything else is written once. In `wasm` mode there is no circuit: an unhandled exception shows
`#blazor-error-ui` and logs a console error (which fails the test), and the host only prerenders. Each browser context
boots the WebAssembly runtime afresh - about a second a page on a fast machine, whatever the build, and not much less
from a warm cache - so a `wasm` run takes about five times longer than a `server` one.

## CI

`.github/workflows/ci.blazorui.e2e.yml` runs the whole suite on demand only (Actions > "CI BlazorUI E2E" > Run
workflow), narrowed through its inputs (engines, modes, an optional test filter):

- One job builds the host (in Release) and the tests, and every test job downloads that build: the host runs from its
  build output, in Development as `dotnet run` would start it.
- That job also lists the tests the run selects (`--list-tests`, with the filter) and deals them, a test class at a
  time and the largest first, into as many shards per render mode as `E2E_SERVER_TESTS_PER_JOB` /
  `E2E_WASM_TESTS_PER_JOB` allow, each class into the shard with the fewest tests so far. A `wasm` test runs about five
  times as long as a `server` one, so the `wasm` tests take several jobs per engine where the `server` ones take one;
  the shards rebalance by themselves as tests and classes are added, and a filter is applied within them. The run's
  summary shows each shard's tests.
- Each job's test run stops itself (`--timeout`) `E2E_RESERVE_MINUTES` before the job's limit (`E2E_JOB_MINUTES`),
  counted from the start of the job, so the test results (TRX) are written even for a run that overruns.

A test that failed once and passed when retried does not fail the job; it is listed in the job's summary (see Running).

The TRX and the host's log are uploaded as artifacts of each job. The host logs no request it answered, only the ones
it failed (`FailedRequests`: a 404 of a `_framework` file is what a broken WebAssembly boot looks like), along with
every warning and error.
