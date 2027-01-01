### bit BlazorUI Extras DataGrid: The data grid of bit BlazorUI
[![NuGet Version](https://img.shields.io/nuget/v/Bit.BlazorUI.Extras.DataGrid.svg?style=flat)](https://www.nuget.org/packages/Bit.BlazorUI.Extras.DataGrid/) ![Nuget](https://img.shields.io/nuget/dt/Bit.BlazorUI.Extras.DataGrid.svg)


**bit BlazorUI Extras DataGrid** offers the data grid of bit BlazorUI:

- **BitDataGrid**: sorting, search, filters, paging, grouping with aggregates, selection, inline editing, tree and
  master-detail rows, virtualization and CSV/Excel export, over a list, an `IQueryable` or a callback.
- **BitFilterBuilder**: puts a filter together out of conditions and nested groups of them, with the grid or without it.

It shipped in `Bit.BlazorUI.Extras` before 12.0.0 and lives in a package of its own so that an app pays for it only where
it uses it: a Blazor WebAssembly app can download this package's assembly with the pages that show a grid, rather than
with the app.

**Why choose the bit BlazorUI data grid?**
- **Free and Open Source**: Bit BlazorUI components come at no cost and are open to the community for contributions and improvements.
- **Universal Support**: Compatible with all interactive Blazor modes - **Server**, **WASM**, and **Hybrid**.

### Getting Started

To use the bit BlazorUI data grid, follow these steps:

1. Install the `Bit.BlazorUI.Extras.DataGrid` nuget package, beside `Bit.BlazorUI`.

using command line:

```
dotnet add package Bit.BlazorUI.Extras.DataGrid
```

or using Package Manager Console:

```
Install-Package Bit.BlazorUI.Extras.DataGrid
```

2. In the default document (`App.razor` or `index.html`), add the `Bit.BlazorUI.Extras.DataGrid` CSS file reference after the
core one:

```
<link rel="stylesheet" href="_content/Bit.BlazorUI.Extras.DataGrid/styles/bit.blazorui.extras.datagrid.css" />
```

3. In the default document (`App.razor` or `index.html`), add the `Bit.BlazorUI.Extras.DataGrid` JS file reference after the
core one:

```
<script src="_content/Bit.BlazorUI.Extras.DataGrid/scripts/bit.blazorui.extras.datagrid.js"></script>
```

4. In the `_Imports.razor`, add the using `Bit.BlazorUI` to make it available throughout the project.

```
@using Bit.BlazorUI;
```

5. Start using the components following their documents: https://blazorui.bitplatform.dev/components/datagrid and
   https://blazorui.bitplatform.dev/components/filterbuilder

Nothing of the package has to be registered: `AddBitBlazorUIServices()` of the core package is all it needs.

### Upgrading from Bit.BlazorUI.Extras

The components, their types and their namespace (`Bit.BlazorUI`) are the same; only the package moved. Add this package, link
its stylesheet (and its script, where the app links the bundles), and the code compiles as it did. An app that misses the
package gets a `BITBC003` error of the breaking-change analyzer naming it, rather than a grid that renders as an unknown element.

### Downloading it only with the pages that show a grid

A Blazor WebAssembly app can lazy-load `Bit.BlazorUI.Extras.DataGrid.wasm` (`BlazorWebAssemblyLazyLoad`) with the pages that
render the grid. The setup, and what it saves a trimmed app, are on the Trimming page:
https://blazorui.bitplatform.dev/trimming#lazy-datagrid
