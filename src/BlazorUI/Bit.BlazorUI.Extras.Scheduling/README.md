### bit BlazorUI Extras Scheduling: The scheduling components of bit BlazorUI
[![NuGet Version](https://img.shields.io/nuget/v/Bit.BlazorUI.Extras.Scheduling.svg?style=flat)](https://www.nuget.org/packages/Bit.BlazorUI.Extras.Scheduling/) ![Nuget](https://img.shields.io/nuget/dt/Bit.BlazorUI.Extras.Scheduling.svg)


**bit BlazorUI Extras Scheduling** offers the scheduling components of bit BlazorUI:

- **BitFullCalendar**: a scheduler with day, week, month, year, agenda and resource views.
- **BitResourceTimeline**: a resource planner - allocation bars on resource rows along a zoomable, time-zone-aware time
  axis.

They shipped in `Bit.BlazorUI.Extras` before 12.0.0 and live in a package of their own so that an app pays for them only
where it uses them: a Blazor WebAssembly app can download this package's assembly with the pages that schedule, rather
than with the app.

**Why choose bit BlazorUI scheduling components?**
- **Free and Open Source**: Bit BlazorUI components come at no cost and are open to the community for contributions and improvements.
- **Universal Support**: Compatible with all interactive Blazor modes - **Server**, **WASM**, and **Hybrid**.

### Getting Started

To use bit BlazorUI scheduling components, follow these steps:

1. Install the `Bit.BlazorUI.Extras.Scheduling` nuget package, beside `Bit.BlazorUI`.

using command line:

```
dotnet add package Bit.BlazorUI.Extras.Scheduling
```

or using Package Manager Console:

```
Install-Package Bit.BlazorUI.Extras.Scheduling
```

2. In the default document (`App.razor` or `index.html`), add the `Bit.BlazorUI.Extras.Scheduling` CSS file reference
after the core one:

```
<link rel="stylesheet" href="_content/Bit.BlazorUI.Extras.Scheduling/styles/bit.blazorui.extras.scheduling.css" />
```

3. In the default document (`App.razor` or `index.html`), add the `Bit.BlazorUI.Extras.Scheduling` JS file reference
after the core one:

```
<script src="_content/Bit.BlazorUI.Extras.Scheduling/scripts/bit.blazorui.extras.scheduling.js"></script>
```

4. In the `_Imports.razor`, add the using `Bit.BlazorUI` to make it available throughout the project.

```
@using Bit.BlazorUI;
```

5. Start using the components following their documents: https://blazorui.bitplatform.dev/components/fullcalendar and
https://blazorui.bitplatform.dev/components/resourcetimeline

Nothing of the package has to be registered: `AddBitBlazorUIServices()` of the core package is all the components need.

### Upgrading from Bit.BlazorUI.Extras

The components, their types and their namespace (`Bit.BlazorUI`) are the same; only the package moved. Add this
package, link its stylesheet (and its script, where the app links the bundles), and the code compiles as it did. An app
that misses the package gets a `BITBC003` error of the breaking-change analyzer naming it, rather than a calendar that
renders as an unknown element.

### Downloading it only with the pages that schedule

A Blazor WebAssembly app can lazy-load `Bit.BlazorUI.Extras.Scheduling.wasm` (`BlazorWebAssemblyLazyLoad`) with the
pages that render the components. The setup, and what it saves a trimmed app, are on the Trimming page:
https://blazorui.bitplatform.dev/trimming#lazy-scheduling
