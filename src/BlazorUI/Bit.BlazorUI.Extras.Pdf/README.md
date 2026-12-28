### bit BlazorUI Extras Pdf: The PDF viewer of bit BlazorUI
[![NuGet Version](https://img.shields.io/nuget/v/Bit.BlazorUI.Extras.Pdf.svg?style=flat)](https://www.nuget.org/packages/Bit.BlazorUI.Extras.Pdf/) ![Nuget](https://img.shields.io/nuget/dt/Bit.BlazorUI.Extras.Pdf.svg)


**bit BlazorUI Extras Pdf** offers the PDF viewer of bit BlazorUI:

- **BitPdfViewer**: a PDF viewer whose engine - parsing, fonts, decoders, rendering - runs in .NET, so a document never
  leaves the app: pages as selectable HTML or on canvases, thumbnails, outline, search, forms, zoom, rotation, download
  and print.
- The engine itself (`BitPdfSource`, `BitPdfDocument`, ...), for an app that reads a PDF without showing it.

It shipped in `Bit.BlazorUI.Extras` before 12.0.0 and lives in a package of its own so that an app pays for it only where
it uses it: a Blazor WebAssembly app can download this package's assembly with the pages that show a PDF, rather than
with the app.

**Why choose the bit BlazorUI PDF viewer?**
- **Free and Open Source**: Bit BlazorUI components come at no cost and are open to the community for contributions and improvements.
- **Universal Support**: Compatible with all interactive Blazor modes - **Server**, **WASM**, and **Hybrid**.

### Getting Started

To use the bit BlazorUI PDF viewer, follow these steps:

1. Install the `Bit.BlazorUI.Extras.Pdf` nuget package, beside `Bit.BlazorUI`.

using command line:

```
dotnet add package Bit.BlazorUI.Extras.Pdf
```

or using Package Manager Console:

```
Install-Package Bit.BlazorUI.Extras.Pdf
```

2. In the default document (`App.razor` or `index.html`), add the `Bit.BlazorUI.Extras.Pdf` CSS file reference after the
core one:

```
<link rel="stylesheet" href="_content/Bit.BlazorUI.Extras.Pdf/styles/bit.blazorui.extras.pdf.css" />
```

3. In the default document (`App.razor` or `index.html`), add the `Bit.BlazorUI.Extras.Pdf` JS file reference after the
core one:

```
<script src="_content/Bit.BlazorUI.Extras.Pdf/scripts/bit.blazorui.extras.pdf.js"></script>
```

4. In the `_Imports.razor`, add the using `Bit.BlazorUI` to make it available throughout the project.

```
@using Bit.BlazorUI;
```

5. Start using the viewer following its document: https://blazorui.bitplatform.dev/components/pdfviewer

Nothing of the package has to be registered: `AddBitBlazorUIServices()` of the core package is all the viewer needs. A
source at an address is read with the app's `HttpClient` where the app registers one.

### Upgrading from Bit.BlazorUI.Extras

The viewer, its types and their namespace (`Bit.BlazorUI`) are the same; only the package moved. Add this package, link
its stylesheet (and its script, where the app links the bundles), and the code compiles as it did. An app that misses the
package gets a `BITBC003` error of the breaking-change analyzer naming it, rather than a viewer that renders as an unknown
element.

`BitFileManager`, which stays in `Bit.BlazorUI.Extras`, no longer shows a PDF in a viewer of its own: its
`PdfPreviewTemplate` is handed the bytes it read, for a `BitPdfViewer` of this package -
`<BitPdfViewer Source="BitPdfSource.FromBytes(context.Bytes, context.Item.Name)" ShowToolbar="false" />`.

### Downloading it only with the pages that show a PDF

A Blazor WebAssembly app can lazy-load `Bit.BlazorUI.Extras.Pdf.wasm` (`BlazorWebAssemblyLazyLoad`) with the pages that
render the viewer. The setup, and what it saves a trimmed app, are on the Trimming page:
https://blazorui.bitplatform.dev/trimming#lazy-pdf
