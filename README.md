![Header](https://user-images.githubusercontent.com/6169846/251658486-b16e1db8-5481-46c4-9fc1-c9b279a4364a.png)

<br/>

![License](https://img.shields.io/github/license/bitfoundation/bitplatform.svg)
![Release Build Status](https://github.com/bitfoundation/bitplatform/actions/workflows/all.release.build.yml/badge.svg)
![NuGet version](https://img.shields.io/nuget/v/bit.blazorui.svg?logo=nuget)
[![Nuget downloads](https://img.shields.io/badge/packages_download-10M-blue.svg?logo=nuget)](https://www.nuget.org/profiles/bit-foundation)
[![Average time to resolve an issue](http://isitmaintained.com/badge/resolution/bitfoundation/bitplatform.svg)](http://isitmaintained.com/project/bitfoundation/bitplatform "Average time to resolve an issue")
[![Percentage of issues still open](http://isitmaintained.com/badge/open/bitfoundation/bitplatform.svg)](http://isitmaintained.com/project/bitfoundation/bitplatform "Percentage of issues still open")
[![Ask DeepWiki](https://deepwiki.com/badge.svg)](https://deepwiki.com/bitfoundation/bitplatform)

<br/>

# 🧾 Introduction

**bit platform** is the team and the open-source foundation behind [bit Fabric](https://bitfabric.co): **build with AI, own everything**. Your AI builds your app on your computer, full featured from day one on web, Android, iOS, Windows and macOS, and the code, the database and the server are yours from the start.

The libraries in this repository are what every bit Fabric app stands on. They are free and MIT licensed, target **.NET 10 and 11**, and work in any Blazor WebAssembly, Server or Hybrid (MAUI) app.

For more details, visit us at [bitplatform.dev](https://bitplatform.dev/).

<br/>

# 🚀 Get started

To build an app, start with [bit Fabric](https://bitfabric.co): answer a few questions and paste one line, and your AI starts on your idea, not on what every app needs.

To add one of the libraries to a Blazor app you already have, for example bit BlazorUI:

```bash
dotnet add package Bit.BlazorUI
```

Each library below links to how to set it up.

<br/>

# 🧰 What's inside

## bit Fabric and its Workbench

[bit Fabric](https://bitfabric.co) and every project made with it get the Workbench, where you see what your AI makes before it ships:

- [***Pages***](https://workbench.bitfabric.co/pages): your AI designs with real components before it builds the rest.
- [***Progress***](https://workbench.bitfabric.co/progress): not a black-and-white chat; see each step and give feedback.
- [***Boards (Artifacts)***](https://workbench.bitfabric.co/boards): interactive product docs for your decisions.

bit Fabric and bit Boilerplate (`Bit.Boilerplate`), the project template it starts from, live in [bitfoundation/bitfabric](https://github.com/bitfoundation/bitfabric).

## bit BlazorUI

- [***bit BlazorUI***](https://blazorui.bitplatform.dev) (`Bit.BlazorUI`): **Polished, ready-made screens on every device.** 90+ high-performance, accessible components with Dark and Light themes and RTL support, split across `Bit.BlazorUI`, `Bit.BlazorUI.Extras` (DataGrid, Chart, PdfViewer, RichTextEditor, Map, FullCalendar, CountryPicker, TimeZonePicker, and more), `Bit.BlazorUI.AI` (chat, streaming Markdown, tool calls, agents, citations, artifacts and generative UI for AI apps), `Bit.BlazorUI.Icons` and `Bit.BlazorUI.Assets`.

## The tech behind bit Fabric, for curious developers

### Utilities

- [***Bmage***](src/Utilities/Bmage/README.md) (`Bit.Bmage`, `Bit.Bmage.Blazor`): **An image editor in your app: crop, resize and annotate on the user's device.** Load, crop, resize, adjust, annotate and export images from strongly typed C#, with a full image editor component (`BmageEditor`) in `Bit.Bmage.Blazor` and a browser-independent engine, `Bit.Bmage`, that also runs headlessly on a server without Blazor.
- [***BbScanner***](src/Utilities/BbScanner/README.md) (`Bit.BbScanner`): **Scan QR codes and barcodes with the camera, with no paid SDK.** Reads QR Code, Data Matrix, Code 128, Code 39, EAN-13, EAN-8, UPC-A, UPC-E and ITF from the camera or from still images. The decoding is written from scratch in C#; the browser only opens the camera and copies pixels.
- [***Bink***](src/Utilities/Bink/README.md) (`Bit.Bink`): **Signatures, sketches and notes, drawn right in your app.** Pressure- and tilt-aware strokes, brushes, erasers, shapes, annotations, selection, layers, undo/redo, real-time collaboration and SVG/PNG export. The document model and the drawing engine run in C#; the browser only captures input and paints.
- [***Bcrdt***](src/Utilities/Bcrdt/README.md) (`Bit.Bcrdt`): **Edit together in real time, even after time offline.** A native C# CRDT engine for text, lists, maps and sets, with a sync protocol that survives loss, duplication and long offline sessions, presence and cursors, offline-first persistence, selective undo and Blazor components, over SignalR, WebSockets or any transport. No JavaScript CRDT library underneath; the server only relays.
- [***Bonboarding***](src/Utilities/Bonboarding/README.md) (`Bit.Bonboarding`): **Product tours that turn new users into active ones.** Spotlights, collision-aware placement, branching and multi-page tours, persistence and built-in accessibility. Every decision is made in C#; the browser layer only measures and observes.
- [***Bmotion***](src/Utilities/Bmotion/README.md) (`Bit.Bmotion`): **Smooth animations that make your app feel premium.** Inspired by Motion (Framer Motion), with springs, gestures, keyframes, variants, drag, layout (FLIP) and exit animations. The animation math runs in C#, so there's no JavaScript to wire up.
- [***Borm***](src/Utilities/Borm/README.md) (`Bit.Borm`): **Forms built from one description, and checked for you.** Describe a form once - from a C# type and its DataAnnotations, a strongly typed fluent builder or a JSON Schema document - and it renders, validates and tracks it, with conditional visibility, requiredness and read-only fields, computed values, async and cascading options, multi-step wizards, repeaters, FluentValidation (`Bit.Borm.FluentValidation`) and full theming.
- [***Blow***](src/Utilities/Blow/README.md) (`Bit.Blow`): **Flowcharts, diagrams and visual editors in your app.** A Blazor counterpart to React Flow, with a pannable, zoomable canvas, draggable, resizable and connectable nodes, sub-flows, auto-layout, alignment guides, undo/redo, copy/paste and full keyboard accessibility. Interaction, layout and geometry run in C#; the browser only measures the DOM.
- [***Bdnd***](src/Utilities/Bdnd/README.md) (`Bit.Bdnd`): **Drag and drop that feels natural on every screen.** Inspired by React DnD, with typed items matched to drop targets by type, custom drag previews, drag handles, sortable lists, nested sources and targets, and native file, text and link drops.
- [***Bsqlite***](src/Utilities/Bsqlite/README.md) (`Bit.Bsqlite`): **Your data on the device, so the app keeps working offline.** SQLite in the browser with EF Core on top: the same entities and migrations run on the client as on the server, in a dedicated worker over OPFS, IndexedDB, Cache Storage or memory - and, in Blazor Hybrid apps, on the device's native SQLite - with live queries and a complete ADO.NET surface.
- [***BlazeDb***](src/Utilities/BlazeDb/README.md) (`Bit.BlazeDb`): **A fast database on the device, for apps that work offline.** A memory-first, SQL-free embedded database for Blazor WebAssembly: rows live in managed memory as the objects you declared, reads go through source-generated indexes, and commits go to a write-ahead log flushed to OPFS, IndexedDB or files - with transactions, encryption at rest, multi-tab replicas and an EF Core provider.
- [***Belemetry***](src/Utilities/Belemetry/README.md) (`Bit.Belemetry`): **See errors and slow pages before your users report them.** One lightweight telemetry SDK for Blazor apps, covering both the browser and the .NET side over OpenTelemetry: logs, traces, metrics and web vitals.
- [***Bheadless***](src/Utilities/Bheadless/README.md) (`Bit.Bheadless`): **Your own design system, accessible from day one.** Keyboard interaction, focus management, positioning, dismissal and WAI-ARIA semantics as plain Razor components that render semantic HTML and leave every style to you, with `Bit.Bheadless.Testing`, a bUnit-based accessibility test toolkit, alongside.
- [***Blex***](src/Utilities/Blex/README.md) (`Bit.Blex`): **App data that stays predictable as your app grows.** Reactive state management for Blazor and .NET MAUI: a source generator turns plain `[BlexState]` fields and `[BlexAction]` methods into observable stores, with computed state, effects, middleware, persistence, undo/redo and Redux DevTools time-travel built in.

### Toolings

- [***Bswup***](src/Bswup/README.md) (`Bit.Bswup`): **An app users install from the browser, that updates itself.** Turns your Blazor app into a PWA with service-worker update progress, and works with prerendering for an experience like GitHub's or Reddit's.
- [***Butil***](src/Butil/README.md) (`Bit.Butil`): **130+ device and browser features, from the camera to the clipboard.** The DOM, storage, media, sensors, crypto, workers and more, exposed as injectable, strongly-typed services, so you don't have to drop back to JavaScript.
- [***BlazorES2019***](src/Toolings/BlazorES2019/README.md) (`Bit.BlazorES2019`): **Runs on Windows 7+, Android 8+ and iOS 15+, not just the newest devices.** An ES2019 build of the Blazor scripts, so apps also run on older browsers and WebViews (for example Safari before 16.4).
- [***Minifier***](src/Toolings/Minifier/README.md) (`Bit.Minifier`): **About 400 KB less to download, so your web app opens faster.** Shrinks the .NET assemblies a Blazor WebAssembly app downloads by stripping non-public names and compiler-only attributes after trimming. Install it and publish in Release; there's nothing else to set up.
- [***Brouter***](src/Brouter/README.md) (`Bit.Brouter`): **Makes even the most advanced navigation between pages possible.** A modern, declarative, nestable router for Blazor with async guards, data loaders, named routes, query string binding and global navigation hooks. It's the default router in bit Boilerplate.
- [***Code Analyzers***](src/Toolings/CodeAnalyzers/README.md) (`Bit.CodeAnalyzers`): **Mistakes caught while the code is written, not after you ship.** Analyzers that enforce our best practices.
- [***Source Generators***](src/Toolings/SourceGenerators/README.md) (`Bit.SourceGenerators`): **Less code to write and review, so your AI costs less.** Source generators that write repetitive code at compile time and improve its performance.
- [***BevTools***](src/Utilities/BevTools/README.md) (`Bit.BevTools`): **See why a page is slow, from inside the running app.** In-app developer tools for Blazor: a live component tree, a render profiler that explains why each component rendered, an activity timeline, state diffs, network, JS interop, errors, DI and circuit diagnostics, with no changes to your app's code.

### Project templates

- [***bit BlazorEmpty***](src/Templates/BlazorEmpty/Readme.md) (`Bit.BlazorEmpty`): A minimal Blazor template for starting from scratch.

<br/>

**Note**: This project is tested with [BrowserStack](https://www.browserstack.com/).

<br/>

# 🎁 Demos

Every product below is built on the same foundation as the app your AI builds with bit Fabric, bit Fabric itself first.

| | &nbsp;&nbsp;&nbsp;Web&nbsp;&nbsp;&nbsp; | &nbsp;&nbsp;&nbsp;iOS&nbsp;&nbsp;&nbsp; | Android | Windows | macOS |
|:-:|:--:|:--:|:--:|:--:|:--:|
| bit Fabric | [![Web](https://github-production-user-asset-6210df.s3.amazonaws.com/6169846/251381583-8b8eb895-80c9-4811-9641-57a5a08db163.png)](https://bitfabric.co) | *N/A* | *N/A* | *N/A* | *N/A* |
| Admin panel | [![Web](https://github-production-user-asset-6210df.s3.amazonaws.com/6169846/251381583-8b8eb895-80c9-4811-9641-57a5a08db163.png)](https://adminpanel.bitfabric.co) | [![iOS app](https://github-production-user-asset-6210df.s3.amazonaws.com/6169846/251381842-e72976ce-fd20-431d-a677-ca1ed625b83b.png)](https://apps.apple.com/app/bit-adminpanel/id6450611349) | [![Android app](https://github-production-user-asset-6210df.s3.amazonaws.com/6169846/251381958-24931682-87f6-44fc-a1c7-eecf46387005.png)](https://play.google.com/store/apps/details?id=com.bitplatform.AdminPanel.Template) | [![Windows app](https://github-production-user-asset-6210df.s3.amazonaws.com/6169846/251382080-9ae97fea-934c-4097-aca4-124a2aed1595.png)](https://windows-adminpanel.bitfabric.co/AdminPanel.Client.Windows-win-Setup.exe) | [![macOS app](https://github-production-user-asset-6210df.s3.amazonaws.com/6169846/251382211-0d58f9ba-1a1f-4481-a0ca-b23a393cca9f.png)](https://apps.apple.com/app/bit-adminpanel/id6450611349) |
| Sales | [![Web](https://github-production-user-asset-6210df.s3.amazonaws.com/6169846/251381583-8b8eb895-80c9-4811-9641-57a5a08db163.png)](https://sales.bitfabric.co) | *N/A* | *N/A* | *N/A* | *N/A* |
| bit BlazorUI | [![Web](https://github-production-user-asset-6210df.s3.amazonaws.com/6169846/251381583-8b8eb895-80c9-4811-9641-57a5a08db163.png)](https://blazorui.bitplatform.dev) | [![iOS app](https://github-production-user-asset-6210df.s3.amazonaws.com/6169846/251381842-e72976ce-fd20-431d-a677-ca1ed625b83b.png)](https://apps.apple.com/us/app/bit-blazor-ui/id6450401404) | [![Android app](https://github-production-user-asset-6210df.s3.amazonaws.com/6169846/251381958-24931682-87f6-44fc-a1c7-eecf46387005.png)](https://play.google.com/store/apps/details?id=com.bitplatform.BlazorUI.Demo) | [![Windows app](https://github-production-user-asset-6210df.s3.amazonaws.com/6169846/251382080-9ae97fea-934c-4097-aca4-124a2aed1595.png)](https://windows-components.bitplatform.dev/Bit.BlazorUI.Demo.Client.Windows-win-Setup.exe) | [![macOS app](https://github-production-user-asset-6210df.s3.amazonaws.com/6169846/251382211-0d58f9ba-1a1f-4481-a0ca-b23a393cca9f.png)](https://apps.apple.com/nl/app/bit-blazor-ui/id6450401404) |

More on [bitplatform.dev/demos](https://bitplatform.dev/demos).

<br/>

# 🤝 How to contribute?

We welcome contributions! Many people all over the world have helped make this project better.

* [Contributing](CONTRIBUTING.md) explains what kinds of contributions we welcome.
* [Build Instructions](docs/how-to-build.md) explains how to build and test.
* [Coding Style](docs/coding-style.md) explains the conventions we follow.
* [Get Up and Running on bit platform](docs/up-and-running.md) explains how to get the latest builds and their libraries to test them in your own projects.
