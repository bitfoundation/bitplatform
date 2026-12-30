### bit BlazorUI Extras Chart: The charts of bit BlazorUI
[![NuGet Version](https://img.shields.io/nuget/v/Bit.BlazorUI.Extras.Chart.svg?style=flat)](https://www.nuget.org/packages/Bit.BlazorUI.Extras.Chart/) ![Nuget](https://img.shields.io/nuget/dt/Bit.BlazorUI.Extras.Chart.svg)


**bit BlazorUI Extras Chart** offers the charts of bit BlazorUI:

- **BitChart**: line, bar, area, pie, doughnut, polar area, radar, scatter, bubble, mixed and sparkline charts, drawn as
  native SVG computed in C#, with a Chart.js-like API, keyboard and screen-reader support, zoom and SVG/PNG/CSV export.

It shipped in `Bit.BlazorUI.Extras` before 12.0.0 and lives in a package of its own so that an app pays for it only where
it uses it: a Blazor WebAssembly app can download this package's assembly with the pages that draw a chart, rather than
with the app.

**Why choose the bit BlazorUI charts?**
- **Free and Open Source**: Bit BlazorUI components come at no cost and are open to the community for contributions and improvements.
- **Universal Support**: Compatible with all interactive Blazor modes - **Server**, **WASM**, and **Hybrid**.

### Getting Started

To use the bit BlazorUI charts, follow these steps:

1. Install the `Bit.BlazorUI.Extras.Chart` nuget package, beside `Bit.BlazorUI`.

using command line:

```
dotnet add package Bit.BlazorUI.Extras.Chart
```

or using Package Manager Console:

```
Install-Package Bit.BlazorUI.Extras.Chart
```

2. In the default document (`App.razor` or `index.html`), add the `Bit.BlazorUI.Extras.Chart` CSS file reference after the
core one:

```
<link rel="stylesheet" href="_content/Bit.BlazorUI.Extras.Chart/styles/bit.blazorui.extras.chart.css" />
```

3. In the default document (`App.razor` or `index.html`), add the `Bit.BlazorUI.Extras.Chart` JS file reference after the
core one:

```
<script src="_content/Bit.BlazorUI.Extras.Chart/scripts/bit.blazorui.extras.chart.js"></script>
```

4. In the `_Imports.razor`, add the using `Bit.BlazorUI` to make it available throughout the project.

```
@using Bit.BlazorUI;
```

5. Start using the chart following its document: https://blazorui.bitplatform.dev/components/chart

Nothing of the package has to be registered: `AddBitBlazorUIServices()` of the core package is all it needs.

### Upgrading from Bit.BlazorUI.Extras

The components, their types and their namespace (`Bit.BlazorUI`) are the same; only the package moved. Add this package, link
its stylesheet (and its script, where the app links the bundles), and the code compiles as it did. An app that misses the
package gets a `BITBC003` error of the breaking-change analyzer naming it, rather than a chart that renders as an unknown element.

### Downloading it only with the pages that draw a chart

A Blazor WebAssembly app can lazy-load `Bit.BlazorUI.Extras.Chart.wasm` (`BlazorWebAssemblyLazyLoad`) with the pages that
render the chart. The setup, and what it saves a trimmed app, are on the Trimming page:
https://blazorui.bitplatform.dev/trimming#lazy-chart
