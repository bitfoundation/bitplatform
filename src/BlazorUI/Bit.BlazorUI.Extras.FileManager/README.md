### bit BlazorUI Extras FileManager: The file manager of bit BlazorUI
[![NuGet Version](https://img.shields.io/nuget/v/Bit.BlazorUI.Extras.FileManager.svg?style=flat)](https://www.nuget.org/packages/Bit.BlazorUI.Extras.FileManager/) ![Nuget](https://img.shields.io/nuget/dt/Bit.BlazorUI.Extras.FileManager.svg)


**bit BlazorUI Extras FileManager** offers the file manager of bit BlazorUI:

- **BitFileManager**: browses the folders and files of a storage the app supplies through a `BitFileManagerProvider`, in a
  details list or as tiles, with a folder tree, search, previews, uploads, and the file operations the provider allows.
- **BitFileManagerMemoryProvider**: a provider that holds its files in memory, for demos, tests and small trees.

A PDF is previewed through its `PdfPreviewTemplate`, in a `BitPdfViewer` of `Bit.BlazorUI.Extras.Pdf` or whatever the app has.

It shipped in `Bit.BlazorUI.Extras` before 12.0.0 and lives in a package of its own so that an app pays for it only where
it uses it: a Blazor WebAssembly app can download this package's assembly with the pages that show files, rather than
with the app.

**Why choose the bit BlazorUI file manager?**
- **Free and Open Source**: Bit BlazorUI components come at no cost and are open to the community for contributions and improvements.
- **Universal Support**: Compatible with all interactive Blazor modes - **Server**, **WASM**, and **Hybrid**.

### Getting Started

To use the bit BlazorUI file manager, follow these steps:

1. Install the `Bit.BlazorUI.Extras.FileManager` nuget package, beside `Bit.BlazorUI`.

using command line:

```
dotnet add package Bit.BlazorUI.Extras.FileManager
```

or using Package Manager Console:

```
Install-Package Bit.BlazorUI.Extras.FileManager
```

2. In the default document (`App.razor` or `index.html`), add the `Bit.BlazorUI.Extras.FileManager` CSS file reference after the
core one:

```
<link rel="stylesheet" href="_content/Bit.BlazorUI.Extras.FileManager/styles/bit.blazorui.extras.filemanager.css" />
```

3. In the default document (`App.razor` or `index.html`), add the `Bit.BlazorUI.Extras.FileManager` JS file reference after the
core one:

```
<script src="_content/Bit.BlazorUI.Extras.FileManager/scripts/bit.blazorui.extras.filemanager.js"></script>
```

4. In the `_Imports.razor`, add the using `Bit.BlazorUI` to make it available throughout the project.

```
@using Bit.BlazorUI;
```

5. Start using the file manager following its document: https://blazorui.bitplatform.dev/components/filemanager

Nothing of the package has to be registered: `AddBitBlazorUIServices()` of the core package is all it needs.

### Upgrading from Bit.BlazorUI.Extras

The components, their types and their namespace (`Bit.BlazorUI`) are the same; only the package moved. Add this package, link
its stylesheet (and its script, where the app links the bundles), and the code compiles as it did. An app that misses the
package gets a `BITBC003` error of the breaking-change analyzer naming it, rather than a file manager that renders as an unknown element.

### Downloading it only with the pages that show files

A Blazor WebAssembly app can lazy-load `Bit.BlazorUI.Extras.FileManager.wasm` (`BlazorWebAssemblyLazyLoad`) with the pages that
render the file manager. The setup, and what it saves a trimmed app, are on the Trimming page:
https://blazorui.bitplatform.dev/trimming#lazy-filemanager
