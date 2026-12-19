# Bit.BlazorUI demo accessibility audit

Every page of the demo site (https://blazorui.bitplatform.dev, and the apps that wrap it) audited by axe-core in
Chromium, at a desktop (1280 x 800) and a phone (412 x 915, touch) viewport: the WCAG 2.0, 2.1 and 2.2 A and AA rules,
`target-size` included, over the whole page - the site's chrome as well as every sample. The pages are the ones the
site's sitemap lists, so a page added to the demo is audited without touching this suite; the Legacy package's pages
are left out.

There are no suppressions: a violation is fixed, in the component when the component is at fault and in the demo page
when a sample misuses it. The one scope rule is that color contrast is not checked inside a disabled component
(`.bit-dis`), whose text WCAG 1.4.3 asks no contrast of. `DemoAxe.cs` has the whole policy.

Where the component E2E suite (`../Bit.BlazorUI.Tests.E2E`) drives one component on a test page of its own, this
checks what the site ships. CI runs it in the `demo` job of `.github/workflows/ci.blazorui.e2e.yml`.

## Running

Install Chromium once (`pwsh bin/Debug/net11.0/playwright.ps1 install chromium` after a build), then in this folder:

```bash
dotnet test
```

The suite publishes `Demo/Bit.BlazorUI.Demo.Server` the way `cd.blazorui.demo.yml` does (Release, with the WebAssembly
client, which needs `dotnet workload install wasm-tools`), starts it on a free port in Production and audits it. To
check a change quickly, audit a demo that is already running instead, and only the pages you touched:

```bash
dotnet run --project ../../../Demo/Bit.BlazorUI.Demo.Server --urls http://localhost:5000
BLAZORUI_DEMO_E2E_BASE_URL=http://localhost:5000 BLAZORUI_DEMO_E2E_PAGES="^/components/button" dotnet test
```

| Variable | Meaning |
|----------|---------|
| `BLAZORUI_DEMO_E2E_BASE_URL` | audit the demo running there, as it is |
| `BLAZORUI_DEMO_E2E_DIR` | start the demo published in that folder instead of publishing it (an absolute path; a relative one is read from the test binaries' folder) |
| `BLAZORUI_DEMO_E2E_PAGES` | a regular expression the path of a page has to match to be audited |
| `HEADED=1` | watch the browser |

A page is scanned once it is interactive, its requests have settled and every example preview is mounted. A page that
fills itself with round trips of its own as it opens marks an element `data-demo-pending` until they are done (the MCP
server page): under Blazor Server those calls are made on the server, so the browser has nothing to go idle on, and the
audit waits for the marker to go instead.

A failure lists every page that failed, with each violation: the rule, up to five of its elements and what axe says
is wrong with each. Passing the audit is necessary, not sufficient: the keyboard, the screen readers and every state a
page does not open in are still checked by hand.
