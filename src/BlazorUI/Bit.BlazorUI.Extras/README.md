### bit BlazorUI Extras: The extra components package of bit BlazorUI
[![NuGet Version](https://img.shields.io/nuget/v/Bit.BlazorUI.Extras.svg?style=flat)](https://www.nuget.org/packages/Bit.BlazorUI/) ![Nuget](https://img.shields.io/nuget/dt/Bit.BlazorUI.Extras.svg)


**bit BlazorUI Extra** offers a set of extensive UI controls for Blazor.

**Why choose bit BlazorUI Extra components?**
- **Free and Open Source**: Bit BlazorUI components come at no cost and are open to the community for contributions and improvements.
- **Universal Support**: Compatible with all interactive Blazor modes - **Server**, **WASM**, and **Hybrid**.

### Getting Started

To use bit BlazorUI Extra components, follow these steps:

1. Install the `Bit.BlazorUI.Extras` nuget package.

using command line:

```
dotnet add package Bit.BlazorUI.Extras
```

or using Package Manager Console:

```
Install-Package Bit.BlazorUI.Extras
```
 
2. In the default document (`App.razor` or `index.html`), add the `Bit.BlazorUI.Extras` CSS file reference:

```
<link rel="stylesheet" href="_content/Bit.BlazorUI.Extras/styles/bit.blazorui.extras.css" />
```

3. In the default document (`App.razor` or `index.html`), add the `Bit.BlazorUI.Extras` JS file reference:

```
<script src="_content/Bit.BlazorUI.Extras/scripts/bit.blazorui.extras.js"></script>
```

4. In the `_Imports.razor`, add the using `Bit.BlazorUI` to make it available throughout the project.

```
@using Bit.BlazorUI;
```

5. Start using BlazorUI Extra components following its documents: https://blazorui.bitplatform.dev

### The heaviest components have packages of their own

Since 12.0.0, six groups ship in packages of their own, each referencing `Bit.BlazorUI` alone and needing nothing
registered, so an app pays for them only where it uses them:

- `Bit.BlazorUI.Extras.Chart`: `BitChart` and its engine.
- `Bit.BlazorUI.Extras.DataGrid`: `BitDataGrid` and `BitFilterBuilder`.
- `Bit.BlazorUI.Extras.Editors`: `BitRichTextEditor`, `BitBlockEditor`, `BitMarkdownEditor`, `BitMarkdownViewer` and the
  Markdown engine.
- `Bit.BlazorUI.Extras.FileManager`: `BitFileManager` and its providers.
- `Bit.BlazorUI.Extras.Pdf`: `BitPdfViewer` and its PDF engine. `BitFileManager` previews a PDF through its
  `PdfPreviewTemplate`, in a viewer of that package.
- `Bit.BlazorUI.Extras.Scheduling`: `BitFullCalendar` and `BitResourceTimeline`.

An app using one of them adds its package and links its stylesheet; their names and namespace are the same.
`BitSortable`, `BitVirtualize` and `BitImageViewer` moved the other way, into `Bit.BlazorUI`: nothing to change, this
package forwards their types there.

### Design system presets

This package also carries the Material and Cupertino design-system presets. They are override-only
stylesheet bundles that re-value the theme tokens, so link the one you want **after** the core
`bit.blazorui.css` and activate it with the `bit-theme` attribute. This package adds their names to
the core `BitThemePresets` / `BitThemeName` themselves - `BitThemePresets.MaterialDark` reads like
`BitThemePresets.FluentDark`, with no package-specific type to learn - and registers their first-paint
surfaces with `BitThemePresetRegistry`, so `BitThemeSurfaces` carries them too. Those names are C# 14
extension members, which a project compiling at an older language version cannot read - there, name
`BitExtraThemePresets` / `BitExtraThemeName` / `BitExtraThemeSurfaces` instead. They say the same things,
and `BitExtraThemePresets` is `const`, so it also covers a `case` label or an attribute argument on any
target. `BitThemeSwitcher` is the ready-made control for letting the user pick:

```
<link rel="stylesheet" href="_content/Bit.BlazorUI.Extras/styles/bit.blazorui.material.css" />
<!-- or: _content/Bit.BlazorUI.Extras/styles/bit.blazorui.cupertino.css -->

<html bit-theme="material-dark">
```