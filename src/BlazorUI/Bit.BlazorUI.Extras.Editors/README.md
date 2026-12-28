### bit BlazorUI Extras Editors: The editors of bit BlazorUI
[![NuGet Version](https://img.shields.io/nuget/v/Bit.BlazorUI.Extras.Editors.svg?style=flat)](https://www.nuget.org/packages/Bit.BlazorUI.Extras.Editors/) ![Nuget](https://img.shields.io/nuget/dt/Bit.BlazorUI.Extras.Editors.svg)


**bit BlazorUI Extras Editors** offers the editors of bit BlazorUI:

- **BitRichTextEditor**: a WYSIWYG editor with a toolbar, tables, images, mentions and a sanitizer.
- **BitBlockEditor**: a block-based document editor - slash commands, drag handles, nested blocks, Markdown and HTML in
  and out.
- **BitMarkdownEditor**: a Markdown editor with a toolbar, a preview and image uploads.
- **BitMarkdownViewer**: renders Markdown - CommonMark, the GitHub flavor and its extensions - as real DOM, in C#.
- The Markdown engine they share (`BitMarkdownPipeline`, `BitMarkdownPipelines`, `BitMarkdownRenderer`, the nodes,
  parsers and extensions), for an app that parses or renders Markdown itself.

They shipped in `Bit.BlazorUI.Extras` before 12.0.0 and live in a package of their own so that an app pays for them only
where it uses them: a Blazor WebAssembly app can download this package's assembly with the pages that edit or show rich
text and Markdown, rather than with the app.

**Why choose bit BlazorUI editors?**
- **Free and Open Source**: Bit BlazorUI components come at no cost and are open to the community for contributions and improvements.
- **Universal Support**: Compatible with all interactive Blazor modes - **Server**, **WASM**, and **Hybrid**.

### Getting Started

To use bit BlazorUI editors, follow these steps:

1. Install the `Bit.BlazorUI.Extras.Editors` nuget package, beside `Bit.BlazorUI`.

using command line:

```
dotnet add package Bit.BlazorUI.Extras.Editors
```

or using Package Manager Console:

```
Install-Package Bit.BlazorUI.Extras.Editors
```

2. In the default document (`App.razor` or `index.html`), add the `Bit.BlazorUI.Extras.Editors` CSS file reference after
the core one:

```
<link rel="stylesheet" href="_content/Bit.BlazorUI.Extras.Editors/styles/bit.blazorui.extras.editors.css" />
```

3. In the default document (`App.razor` or `index.html`), add the `Bit.BlazorUI.Extras.Editors` JS file reference after
the core one:

```
<script src="_content/Bit.BlazorUI.Extras.Editors/scripts/bit.blazorui.extras.editors.js"></script>
```

4. In the `_Imports.razor`, add the using `Bit.BlazorUI` to make it available throughout the project.

```
@using Bit.BlazorUI;
```

5. Start using the components following their documents: https://blazorui.bitplatform.dev/components/richtexteditor,
https://blazorui.bitplatform.dev/components/blockeditor, https://blazorui.bitplatform.dev/components/markdowneditor and
https://blazorui.bitplatform.dev/components/markdownviewer

Nothing of the package has to be registered: `AddBitBlazorUIServices()` of the core package is all the components need.
`BitBlockEditor` drags its blocks on `BitSortable`'s browser layer, which ships in the core package.

### Upgrading from Bit.BlazorUI.Extras

The components, their types and their namespace (`Bit.BlazorUI`) are the same; only the package moved. Add this
package, link its stylesheet (and its script, where the app links the bundles), and the code compiles as it did. An app
that misses the package gets a `BITBC003` error of the breaking-change analyzer naming it, rather than an editor that
renders as an unknown element.

### Downloading it only with the pages that edit

A Blazor WebAssembly app can lazy-load `Bit.BlazorUI.Extras.Editors.wasm` (`BlazorWebAssemblyLazyLoad`) with the pages
that render the components. The setup, and what it saves a trimmed app, are on the Trimming page:
https://blazorui.bitplatform.dev/trimming#lazy-editors
