# bit BlazorUI

Guidance for the bit BlazorUI component library and its demo app. Coding style comes from the
`.editorconfig` at the root of the `src` folder ([../CLAUDE.md](../CLAUDE.md)).

## Never edit outside this folder

**`src/BlazorUI` is the edit boundary, and it holds for every task.** The library, Extras and the packages split
out of it, AI, Legacy, Icons, Assets, the source generators, the demo app and the tests are all inside it, so the work belongs
here. Every sibling under `src/` - `Templates` (BlazorEmpty), `Butil`, `Bswup`, `Bmotion`, `Bink`, `BbScanner`,
`Bdnd`, `BlazeDb`, `Blow`, `Borm`, `Bcrdt`, `Bonboarding`, `Blex`, `Bmage`, `Bsqlite`, `Bsync`, `Bheadless`, `Brouter`, `Websites`, `CodeAnalyzers`, the rest - and the repo root are off limits, no matter what a
change in here does to them.

This bites hardest on a rename or a deletion in the public API: BlazorEmpty, the websites and the other
libraries' demos consume bit BlazorUI, and so does bit Boilerplate in [bitfoundation/bitfabric](https://github.com/bitfoundation/bitfabric),
so retiring a type leaves them referencing something that no longer exists. That is still not a reason
to edit them. **Report what broke and where, and leave the fix to the maintainer** - bit Boilerplate is
versioned and released on its own schedule, and a BlazorUI branch that carries changes outside
`src/BlazorUI` is a branch that cannot be merged on its own.

So: grep the whole repo to *find out* what a change reaches, and say so. Only write inside
`src/BlazorUI`.

## The Legacy package is out of scope for assessments and reviews

**`Bit.BlazorUI.Legacy` is on its way out.** Its components (`BitChartLegacy`, `BitDataGridLegacy` and its
columns, paginator and infrastructure, `BitMarkdownEditorLegacy`, `BitMarkdownViewerLegacy`, `BitPdfReaderLegacy`,
`BitRichTextEditorLegacy`) are not maintained for the long term: they will be removed or re-purposed soon.

- **Leave the Legacy package out of every assessment, audit and review** - test coverage, missing tests,
  accessibility, performance, API consistency, code review, contract checks and the like. Do not list its
  components as gaps or findings, and do not propose work on them.
- **Do not write new tests, features or refactors for it**, unless the task names the Legacy package itself.
- Keeping it building and keeping its existing tests green is still required: a change elsewhere that breaks
  it is fixed like any other break.

## Every source file starts with a BOM

`src/.editorconfig` sets `charset = utf-8-bom` for every file, and `SourceFilesBomTests` fails CI on any
`.cs`, `.razor`, `.cshtml`, `.scss`, `.ts`, `.md`, `.xaml`, `.csproj`, `.props`, `.targets`, `.slnf` or
`.slnx` under `src/BlazorUI` that does not start with the three bytes `EF BB BF`. `dotnet format` enforces
the charset on C# only, and the Write tool, a shell heredoc or redirect, VS Code, `dotnet new` and npm
scripts all save a new file without one - so this is the check that fails most often, and always on a
file that was just created.

- **Every new file of those extensions gets a BOM when it is created**, a test, a demo page, a stylesheet
  or a doc alike. After writing it, check its first bytes (`head -c 3 <file> | xxd` shows `efbb bf`) and
  prepend the BOM when they are missing (`printf '\xEF\xBB\xBF' | cat - <file> > <file>.tmp && mv <file>.tmp <file>`).
- **Rewriting a file keeps its BOM.** Replacing a whole file through a tool or a script that drops it is the
  same failure as creating one without it; check it again afterwards.
- **An empty file is a dead file to delete**, never one to give a BOM.
- A new extension that has to go without a BOM (a served asset, a manifest) is exempted in
  `src/BlazorUI/.editorconfig`, never in the test's list.

## A public API break goes into CompatibilitySuppressions.xml

`Bit.BlazorUI`, `Bit.BlazorUI.Extras`, `Bit.BlazorUI.Assets` and `Bit.BlazorUI.Icons` import
`Bit.BlazorUI.PackageValidation.props` (a package not published yet - AI, the ones split
out of Extras - imports it once its first release is out): a Release build packs, and the pack compares the package's public API with the
last published one (`PackageValidationBaselineVersion`). A public type or member that is removed, renamed, made
non-public or changed in signature, or that is on one target framework and not on the other, fails that build with
`error CP0001` / `CP0002` / `CP0011` / ... unless the project's `CompatibilitySuppressions.xml` lists it. Debug builds
do not pack, so the tests and the demo pass and nothing says so until someone builds Release.

- **A change that removes or alters anything public updates the project's `CompatibilitySuppressions.xml` in the same
  change**, with its entry in `BreakingChanges.md`. A rename is a removal: every renamed parameter, its `BitXxxParams`
  counterpart and every `BitXxxClassStyles` / `BitXxxNameSelectors` member is an entry for its getter and its setter.
  Adding API is never a break, so a new component, parameter or member needs no entry.
- **Each package's file covers that package's breaks, and no other's.** A change whose renames or removals reach more
  than one package - a concept renamed across components (One name per concept), a type every Extras component of a
  kind uses - updates the `CompatibilitySuppressions.xml` of every one of them. Before calling it done, list the
  packages whose public sources the change touches (`git diff --name-only` under `Bit.BlazorUI/`,
  `Bit.BlazorUI.Extras/`, ...) and check that the diff carries a regenerated file for each package where something
  public was renamed or removed. The core's file updated and the Extras' left as it was builds, tests and runs the
  demo cleanly, and fails only CI's Release pack of the Extras.
- **Regenerate the file, never hand-write it**: `dotnet build <Project>/<Project>.csproj -c Release
  -p:ApiCompatGenerateSuppressionFile=true`, then read the diff - every entry it adds is a break that was meant and is
  in `BreakingChanges.md`, and an entry it drops is a break that is gone. Use `build`, never `pack`: Release sets
  `GeneratePackageOnBuild`, under which `dotnet pack` does not compile the project and validates whatever stale assembly
  `bin/Release` still holds. Build every package whose public API changed on its own, the core included - building
  the Extras compiles the core as a reference but does not regenerate the core's file.
- **The regenerated file comes out without a BOM**; put it back (previous section), so the diff is the entries alone.
- After a change that touches public API, a plain `dotnet build -c Release` of each of the four projects passes with
  no `error CP` - that is the check.

## A removed or renamed name goes into BreakingChanges.json

`Bit.BlazorUI.Analyzers` is a Roslyn analyzer the Bit.BlazorUI package ships (under `bit-analyzers\`, added to an app's
compilation by `buildTransitive\Bit.BlazorUI.targets` unless the app sets `BitBlazorUIBreakingChangeAnalyzer` to `false`).
It fails an app's build on a name removed or renamed since 10.5.0 that the app still uses - BITBC001 for a parameter or
member, BITBC002 for a component or type, BITBC003 for a component or type that moved to another package the app does
not reference - with what to write instead. Most of those breaks are silent otherwise: a
component renders an attribute it does not take as an HTML attribute, and a removed component's tag as an unknown
element. The MCP server's `GetBitBlazorUIBreakingChanges` answers from the same list.

- **The list is data: `Bit.BlazorUI.Analyzers/BreakingChanges.json`**, one entry per name. A change that removes or
  renames a public `[Parameter]`, a public member of a `Bit*Params`, `Bit*ClassStyles`, `Bit*NameSelectors`, item or
  option class, a component or a public type adds its entry in the same change as its `BreakingChanges.md` entry and its
  `CompatibilitySuppressions.xml` entries: `kind` (`member` or `type`), `name` (the old one), `on` (for a member: every
  type it was on - the component and its `Bit*Params`, a base class covering its subclasses), `component` (for a type
  that was a component, whose tag is then matched in markup), `use` (the new name, or empty), `hint` (the fix, ending
  with a period; say when the value turns around, as `IsEnabled` to `Disabled` does) and `since` (the version it ships
  in). A change of behaviour, markup or CSS with no name gone gets none.
- **A type that moves to another package keeps its name, so its entry is a move**: `kind` `moved`, `package` (the one it
  ships in now), `component` for a component, a `hint` saying to add that package (and link its stylesheet), no `use`.
  One per public type that moves - the components, their `Params`, `ClassStyles`, models and enums - never for the
  `_Bit*` parts no app names. It is matched like a type - only where the name does not bind - and only in a compilation
  that does not reference the package, which is exactly the app to tell (a name that does not bind beside the package
  is a using left out, the compiler's to report). In a real build it is not reported while a declaration (a field, a
  parameter, a base class) names a type the compiler cannot find: that is `CS0246`, and the compiler stops before any
  analyzer runs. `BreakingChanges.md` says so, with the package by the start of the type's name - a new split adds its row.
- **Never the analyzer's code for a new change.** It reads names off the generated code of the markup and off C#; a
  new kind of break the data cannot express is the one reason to touch it, with its tests.
- `BitBreakingChangesDataTests` reads every entry against the compiled packages - each type in `on` exists, the old
  name is gone from it, the `use` name is there, a moved type is public in its `package` and in no other - and `BitBreakingChangesAnalyzerTests` runs the analyzer over the C#
  the Razor compiler generates. `Tests/Bit.BlazorUI.Tests.Mcp`'s `BreakingChangesToolTests` covers the MCP tool.

## The scripts and stylesheets are trimmed at publish

Every package's bundles (`bit.blazorui.js`, `bit.blazorui.css` and its Fluent variants, the Extras' and the packages'
split out of it, AI's, Legacy's and Icons' ones) are written by `Bit.BlazorUI.Build/build-assets.mjs` from **pieces** - one per `.ts` file, one per component
stylesheet imported by the package's components file, one per icon glyph - which the package ships with a manifest
(`obj/bit-assets`, `buildTransitive/bit-assets` in the package). At publish, the `Bit.BlazorUI.Build` MSBuild task
(`buildTransitive/Bit.BlazorUI.targets`, documented there for consumers) puts each bundle back together from the pieces
an app can use: off the types and string literals ILLink left in the trimmed assemblies, or - where the publish is not
trimmed - off the app's type references and everything they reach. A piece left out is a component drawn unstyled or a
`BitBlazorUI.x is undefined` in production only, so what keeps each piece is a contract:

- **A script is kept by what names it.** An interop identifier in C# (`"BitBlazorUI.Utils.isRtl"` keeps the file
  exporting `Utils.isRtl`) - always a **literal**, never put together at run time; the one exception, BitMap's providers,
  names its provider types instead. Or a comment in the file: `// bit-trim: owners BitNav` (kept with that type;
  `_BitFc*` for a family), `// bit-trim: markup data-bit-esc` (kept when the code an app can run, or its static html,
  holds that text - for a script acting on what markup says), `// bit-trim: always`. A file that runs code as it loads - its top
  level, or a function invoked where it is written, calls anything, constructs anything but a plain `Map` / `Set`, or
  assigns to the platform (`window.onresize = ...`) - must carry one of these (or `on-demand`): `build-assets.mjs` fails
  on one that does not. A stylesheet says `always` or `owners` only.
- **A script adds its own page-level listeners as it loads**, never `general.ts`, so an app trimmed down to components
  that do not need them gets none. The bundle is ordered so a script follows every script it uses at load - what its top
  level uses, and what the functions it calls there use in turn; listeners that must run in a set order on one node go
  through a hook of the earlier script (`Utils.afterEscapeClaim`), not the file order. The manifest lists the listeners
  each script adds as it loads (`"window keydown capture"`), which is how `BitEscapeClaimContractTests` pins the claim as
  the first keydown listener of the window.
- **`Utils` and `Callouts` are namespaces spread over a file per feature** (`Utils.Escape.ts`, `Utils.Focus.ts`,
  `Callouts.Registry.ts`, ...), each one a piece: a function goes in the file of its feature, or a new `Utils.<Feature>.ts`.
  State that scripts of different features share goes in a small file of its own (`Callouts.Registry.ts`); where the
  dependency would have to point back the other way, the owner exposes a hook the dependent registers with as it loads
  (`Utils.addEscapeBoundary`). `general.ts` and `Utils.Keys.ts` are what every bundle keeps - add nothing to them that
  not every app needs.
- **A component stylesheet compiles on its own**, with `functions.scss` as its only preamble - no variable, mixin or
  `@extend` of another component, no keyframes of another component, and no global token (`:root`) declared in it: those
  go in `general.scss` or the theme files, which every bundle keeps. It is kept for the component of its file name; a
  stylesheet styling the parts of a family that are components of their own says so (`// bit-trim: owners BitFullCalendar
  _BitFc*`). `build-assets.mjs` fails when the pieces do not add up to the whole bundle byte for byte.
- **The scripts of Extras, of the packages split out of it and of AI call the core's through their own
  `Scripts/BitBlazorUI.d.ts`**, which is also what keeps
  those core functions in a trimmed core bundle: declare every core member a script of the package uses.
- **A folder of vendored files** (a library a component loads at run time, a set of images) is declared as a
  `BitBlazorUIVendorFolder` in its package's `buildTransitive` targets, and is published only where code naming
  `_content/<package>/<folder>/` is.
- **A class that only registers services carries `[BitAssetTrimmingRegistrar]`**: the scan does not follow it, since
  registering renders nothing and an app using a service names it itself.
- **The icon font is cut with the icon stylesheet** (`BitBlazorUITrimIcons`, `IconFontSubsetter.cs`): to the codepoints
  the kept glyph rules draw, on Node.js (fonttools, pinned by `Bit.BlazorUI.Build/fonttools/package-lock.json` and installed
  with `npm ci`), with this assembly's own WOFF2 reader, TrueType subsetter and writer as the fallback (`Woff2.cs`,
  `TrueTypeSubsetter.cs`). A glyph rule always draws one codepoint the font has (`BitIconFontCutTests` lists the one that
  does not, `ContactInfoMirrored`); a change to the .NET cut's output raises its `DotNetVersion`, so no stale cut is reused.
  The icon stylesheet's `.bit-icon` lists the core's own font after its own, which draws the core components' built-in
  icons wherever a cut (an `Explicit` list) leaves them out - `BitIconFontCutTests` pins it.
- **A design system's icon set re-draws `BitIconName`**, as one more stylesheet and font of `Bit.BlazorUI.Icons`
  (`bit.blazorui.icons.<set>.css`: `fluent`, `material`, `phosphor`, `fontawesome`, `bootstrap`), never a package of its
  own. Each has a rule per MDL2 name it maps (`[bit-icons=fluent] .bit-icon--Add::before`, and the filled glyph under
  `.bit-icon-filled`), so the trimming keeps the same names in every set, and each glyph's rules are one piece
  (`build-assets.mjs`, `IconFontSubsetter.Codepoints`). The csproj's `BitIconStylesheet` items list the stylesheets the
  manifest names; each loads a font of its own under a family of its own (`bit Fluent System Icons`, never upstream's).
  A rule reads one `bit-icons` value (`BitIconSetsTests`), so a region of one set nested inside another's is drawn by the
  stylesheet linked last, not the nearer attribute: the Iconography page says to put regions side by side, or link the
  inner set's stylesheet last. Nearest-region selectors need `@scope`, too new for older Hybrid WebViews.
  A set's stylesheet, font and section of `THIRD-PARTY-NOTICES.txt` are written by `update-icons/<set>.mjs` from a
  pinned upstream release, never by hand. Each of those fonts' names also carries a hash of its content (`fonts.mjs`),
  as a mapping changed within one release re-cuts the font and a cached one would lack the new glyphs (`BitIconSetsTests`).
  Every icon the components draw on their own - their glyph subsets and the
  names in `update-icons/component-icons.mjs` (default parameters, the icons picked by presence, file type, color or
  state) - is mapped in every set, the scripts fail otherwise; a new default goes into that list, and
  `BitIconSetsTests` fails on one the components' sources name that it lacks, on a set leaving one out, and on a toggle
  drawn alike in both states. Material Symbols is instanced from the variable font (pinned by commit), the filled glyph
  at its regular one's codepoint in plane 16 (Delete: U+E92E, U+10E92E), so both engines cut it like any other font
  (`BitMaterialIconsTests`), and each glyph scaled by 8/7 into a one-em line box, so its 0.7em of ink matches the 0.8em
  of Fluent's, Phosphor's and Font Awesome's (`BitIconSetsTests` measures every set's font). Phosphor merges its Regular and Fill weights the same way, with a filled glyph only where
  the fill keeps the regular glyph's outline - none for a line icon such as a check or a caret (`BitPhosphorIconsTests`).
  Font Awesome Free draws Solid glyphs, the Regular one at plane 16 only where the outline is what the name says (an
  unselected FavoriteStar, Like, CircleRing) with the Solid one under `.bit-icon-filled`, and a brand logo only for the
  name of that logo, in one static TrueType font of 1em squares renamed bit FA Free, since "Font Awesome" is the OFL's
  Reserved Font Name (`BitFontAwesomeIconsTests`). Bootstrap Icons moves each `-fill` glyph to its outline's codepoint in
  plane 16, only where it fills the outline in, and the glyphs the release sets past the private use area (U+F900 on)
  into it from U+E000, each glyph scaled by 4/5 so its ink, the whole em upstream, is the others' 0.8em
  (`BitBootstrapIconsTests`). Fluent's filled glyphs keep their own codepoints (`BitFluentIconsTests`).
  An icon stylesheet the app links none of - its file name and its `bit-icons` value nowhere in the app's code and markup,
  no `<BitBlazorUIAsset>` naming it - is left out of the publish with its font under `BitBlazorUITrimVendorAssets`, like a
  vendor folder, so no service worker lists it (`HostedAppTrimmingTests`, `WebAssemblyTrimmingTests`); a font whose file
  name the app's code or markup holds (an `@font-face` of its own) stays, whole. Only where the app's own assemblies were read (trimmed or scanned): with the scan off, the
  App.razor linking it went unseen, and every set is kept. A `<BitBlazorUIIcon>` item resolves against every set,
  the ones left out included.
- `BitAssetTrimmingContractTests` checks these against the compiled assemblies (every identifier resolves, every owner is a
  type, every component brings the stylesheets of the classes it renders); `Tests/Bit.BlazorUI.Tests.Trimming` publishes
  real apps and reads what came out (`dotnet run`, see its README). Run both after touching a script's exports, a
  `bit-trim` comment, the components file or the targets.

The same pieces are the **lazy scripts** (`BitBlazorUILazyScripts`, `BitBlazorUIScripts`): `build-assets.mjs` also writes
each script as an ES module (`wwwroot/scripts/modules/<name>.js`, its piece behind the imports of the scripts of its package
it uses), a boot module importing the `always` and `markup` scripts, and the package's JavaScript initializer
(`scripts/<package>.lib.module.js`) importing that, which Blazor loads as the app starts. The .NET side imports a module
the first time an identifier of it is called (`BitScriptLoader`, off the `bit-lazy-scripts.json` each assembly embeds). So:

- **A script's top level declares nothing another script reads** but the members of the `BitBlazorUI` namespace: as a
  module, its own scope is its own, and `build-assets.mjs` fails on a script reading another file's top-level
  declaration. What runs as a script loads goes inside a `namespace BitBlazorUI { }` block rather than at the bare top
  level, where its helpers would be globals of the page in the bundle (the foot of `Callouts.ts`). A boot script (`always`, `markup`) uses nothing of another package's namespace -
  `build-assets.mjs` fails on one that does, since nothing would import that package first.
- **Every call of the packages' code into a script goes through the loader** - `InvokeVoid`, `Invoke`, `FastInvoke*`, or
  the internal `InvokeScriptAsync` / `InvokeScriptVoidAsync` where a call must throw as `IJSRuntime.InvokeAsync` does -
  never `IJSRuntime.InvokeAsync("BitBlazorUI...")` itself, whose module would never have been imported.
- **A script kept by `owners` that runs as it loads is loaded by its component**: in lazy mode nothing calls it, so the
  component calls `_js.EnsureScriptAsync("<package>", "<script>")` as it first renders the markup the script acts on
  (BitNav, BitDataGrid on their first render; BitTag once it is dismissible, BitTimeline once an item is clickable). The
  call is the owner type's own (the contract test reads its literals), and a failed import never fails the render.
- **A function that only undoes what its script did** (a `dispose`, an `unregister`) says so in a
  `// bit-lazy: teardown Callouts.clear ...` comment of its script: the loader skips its call in a page that never ran the
  script, rather than download the script to release nothing. A function with an effect of its own (clearing a stored
  preference, a file input) is no teardown.
- `BitLazyScriptsContractTests` pins the modules, the boot module, the embedded map, the owners' loads and the calls;
  `BitLazyScriptsTests` the loader; `LazyScriptsTrimmingTests` (in the trimming suite) publishes and runs lazy apps.

App authors read all of this on the demo's Trimming page (`Pages/TrimmingPage.razor`, `/trimming`): every switch, signal,
item, warning and lazy-script behaviour. A change to the targets, the task or the loader that an app can notice changes
that page in the same commit.

## Razor comments

**Never put a `@* ... *@` comment inside a tag, between its attributes.** It compiles, but the Razor
compiler mis-reads the attributes around it and the page throws at runtime. A comment about an
attribute goes in the comment block right above the element's opening tag:

```razor
@* Why the chip is named through aria-label. *@
<div role="listitem"
     aria-label="@TagName(tag)">
```

never

```razor
<div role="listitem"
     @* Why the chip is named through aria-label. *@
     aria-label="@TagName(tag)">
```

## One name per concept

A concept that more than one component has is spelled the same on all of them, and an outlier is renamed to it, the
break recorded in `BreakingChanges.md`, `BreakingChanges.json` and the `CompatibilitySuppressions.xml` of every package
the rename reaches - never kept beside the new name as an `[Obsolete]` alias.

- **What a component shows when it has nothing to show** has two names, one per meaning: `EmptyTemplate` /
  `EmptyText` and the `Empty` class-style part for **no items at all**, and `NoResultsTemplate` / `NoResultsText` and
  the `NoResults` part for a search or filter that **matched none** of the items there are. A component with both
  (`BitDropdown`) has both. Never `EmptyContent`, `NoDataTemplate`, `EmptyMessage` or `EmptyListTemplate`: the
  framework's own `Virtualize.EmptyContent` is the one `EmptyContent` left, and it is not ours.
- **...and it works the same way everywhere.** The template wins, then the text, and with neither the component
  still says something: `BitStrings.Current.NoItemsFound` for empty, `BitStrings.Current.NoResultsFound` for no
  results - never a literal of its own, and never nothing. The text parameters are `string?` defaulting to `null`
  (the default is read at render time, so a `BitStrings` set later still reaches it). The message sits in a wrapper
  element of its own, `bit-<prefix>-emp` / `bit-<prefix>-nor`, carrying the `Empty` / `NoResults` class-style part,
  with the template rendered inside it. A component with both meanings keeps them apart: a fruitless search never
  falls back to the empty text, and an empty component searched stays empty. A component that keeps its words in a
  texts object (`BitDataGridStrings`) keeps them there, with a getter that falls back to `BitStrings.Current`.
- **A component's own state has no `Is`.** `Disabled`, `Vertical`, `Loading`, `Open`, `Expanded`, `Selected` - and
  the bindable pair and its uncontrolled default follow the value (`Open` / `OpenChanged` / `DefaultOpen`). Only a
  model of one item of a parent spells its flags with one (`BitDropdownOption.IsDisabled`, `BitPivotItem.IsSelected`,
  `BitNavOption.IsExpanded`), which keeps the per-item setting apart from the component's own; so does a predicate
  asked of one item at a time (`IsDateDisabled`, `IsStickyItem`). The parameters spelled with an `Is` before the rule
  (`IsOpen` on the overlays and pickers, `IsDefaultSort` on the legacy grid column, ...)
  are listed in `BitParameterNamingContractTests`, which fails on a new one; each is renamed one concept at a time,
  and the rename takes it off the list. The outliers of `Bit.BlazorUI.Legacy` stay listed: that package is not
  changed any more.

## A component's parameters are in alphabetical order

A component declares its `[Parameter]` properties in one run sorted by name, with case ignored: `Items`, `ItemSize`,
`ItemsProvider`; `OnChange` before `OnClick`. Templates, callbacks and the callback of a bindable value are sorted with
the rest, never grouped by kind. Each parameter's doc comment and attributes stay with it.

- **A new parameter goes in at its place, and a renamed one moves to its new place.** A rename that only edits the
  name in place (`IsLoading` to `Loading`) leaves the run out of order.
- **Nothing else sits inside the run.** `[CascadingParameter]`s, `[Inject]`s and fields come before it. Any other
  member comes after it, even one that serves a single parameter: a computed property, a helper, a handler.
- **A class split over partial files keeps one sorted run per file** (`BitRichTextEditor.Count.cs`,
  `BitRichTextEditor.Media.cs`). A type declared inside another has a run of its own, and so does the `@code` of a
  `.razor` file.
- **The demo page's parameter table is in the same order.** See [Demo pages](#demo-pages).

`BitParameterOrderContractTests` fails on a run out of order, in a component or in a demo page, and names the two
parameters to swap.

## Never `[EditorRequired]`

**`[EditorRequired]` is prohibited in this repo**, on every parameter of every component: the packages, the demo app,
the tests, the E2E hosts and the samples alike, public and internal (`_Bit*`) components the same.

- **No parameter is required.** A component works with any of its parameters left out, the way an HTML element works
  with any of its attributes left out. A parameter without which there is nothing to show makes the component render
  nothing (or its empty state), never a warning in the app's build (`RZ2012`, which fails an app that treats warnings
  as errors) and never an exception (see [A component never throws](#a-component-never-throws)).
- **Declare the property nullable or give it a default**, and handle the missing value where it is read - never
  `= default!` to silence the compiler about a value that can still be missing.
- **What a parameter needs to be useful goes into its doc comment** (`An iframe needs one to be accessible`), not into
  an attribute.
- **Never test for it.** No test asserts that a parameter carries `[EditorRequired]`, and none should start to.

## Every component has a root class of its own

A component's `RootElementClass` (`bit-xxx`) is also the prefix of every class it renders and styles (`bit-xxx-*`)
and of its private variables (`--bit-xxx-*`), and the bundles of all the packages are loaded on one page. Two components
sharing a root share every rule written for either: BitStepper once took `bit-stp`, BitSwipeTrap's root, and its
`.bit-stp { display: flex }` and `.bit-stp-hrz { align-items: center }` reached the swipe trap inside every
BitNavPanel, which widened and shifted the panel's content.

- **A new root is unique across every package** - core, Extras, AI and Legacy alike. Check it before using it: grep
  the packages for `bit-xxx` followed by `-`, `"`, a space or the end of the class, and for a
  `RootElementClass => "bit-xxx"`. A component written in markup rather than through `RootElementClass`
  (the loaders' `_BitLoading` shell, `BitErrorBoundary`, the legacy data grid) follows the same rule, and is listed in the
  contract test's `_markupRoots`.
- **A Legacy twin is no exception.** It ships beside the component it predates, so it takes a prefix of its own
  (`bit-mel`, `bit-mvl`, `bit-rel`), never the other one's root behind a marker class that scopes its rules: the
  other component's unscoped rules still reach it.
- **A root extends another one's only for a part of that component's family** (`BitGridItem`'s `bit-grd-itm`, the
  `BitLoading` family's `bit-ldn-*`), never by coincidence of letters, and never one of the shared state classes
  (`bit-dis`, `bit-rtl`, `bit-inv`, `bit-fam`, ...). A class a script puts on elements of several components is
  never one under a component's prefix, nor a new name of the `bit-xxx` form a future component could take as its
  root: it is a full word after a double dash (`bit--entry`, the frame a callout's entry starts from).
- **A stylesheet writes rules for its own prefix**, its family's, and those of the components it is built out of or
  hosts (BitNavPanel restyling the BitNav it renders) - never a class under another component's prefix by
  coincidence: the rule reaches that component wherever it is rendered.
- **Fixing a collision renames the newer component, or the Legacy twin whatever its age**, its stylesheet, markup,
  C#, tests, E2E tests and demo samples together, with an entry in `BreakingChanges.md`: an app's stylesheets and
  test locators are written against the classes.
- `BitRootClassContractTests` reads the root of every component of the four packages - off `RootElementClass`, and
  off the markup for the ones listed in `_markupRoots` - and fails on a root shared by two of them, on one under
  another component's prefix that is not listed as part of its family, on a component stylesheet whose component's
  root it does not know, and on a stylesheet styling a class under another component's prefix that is neither of
  its family nor listed in `_stylesheetReach`.

## Core components never render each other

A component in the core `Bit.BlazorUI` project draws everything it shows with its own markup and its own
SCSS; it never renders another public component of the library (no `<BitSpinnerLoading>` for a busy
state, no `<BitShimmer>` for a skeleton, no `<BitButton>` for an action). Every component is re-skinned on
its own - its `--bit-<Component>-*` variables, its `BitParams` cascade, its `Styles` / `Classes` - so one
rendered inside another would carry an app's restyle of the first into the second, and couple the two
components' markup, defaults and accessibility behaviour as well.

- **Draw the part locally**, under the component's own class prefix, reading the global tokens: an inline
  busy spinner is `@include spinner-ring($size, $color, $track)` from `Styles/functions.scss` - one ring
  of `$siz-spinner-stroke` turning on `$mot-duration-spinner` / `$mot-easing-spinner` over the shared
  `bit-spin` keyframes, with its forced-colors pair built in - never a hand-written copy of it (see
  `.bit-btn-spn`, `.bit-srb-spn`, `.bit-tfl-spn`). A part that goes GrayText when disabled in
  forced-colors mode includes `spinner-ring-forced-disabled` for its spinner in that block. A skeleton is
  a few bars of its own (`.bit-crd-skb`). Offer a `...Template` parameter for an app that wants a library
  component there instead - rendering one is the app's choice, never the component's default.
- **A part drawn locally is a part of the component's public surface**, since what it replaces was
  restylable through its own API: give it a `<Component>ClassStyles` member applied as
  `style="@Styles?.X" class="bit-xxx-yyy @Classes?.X"` (`Spinner`, `Skeleton` / `SkeletonBar`), the public
  `--bit-<Component>-*` variables an app would reach for (`spinner-size` / `-color` / `-track-color`,
  `skeleton-background` / `-color`) in the stylesheet's header, and both in the demo page's
  `componentSubClasses` and `componentCssVariables` tables, which `BitComponentCssVariablesContractTests`
  pins to the stylesheet.
- **Not covered**: a family's own internal shell (`_BitLoading`, which every `Bit*Loading` renders its
  drawing into), plumbing that is not a visual component (`BitCascadingValueProvider`), and a service
  whose job is to render the component it serves (`BitModalService` opening a `BitModal`).
- **`Bit.BlazorUI.Extras` is the composition layer**: its components are built out of core ones (BitMessageBox
  renders a BitTextField), which is exactly what keeps the core ones from having to be. `Bit.BlazorUI.AI` is one
  too (BitAiChat's actions are BitButtons), over the core package only - it never references Extras. So is every
  package split out of Extras (`Bit.BlazorUI.Extras.*`): over the core alone, never over
  Extras or another split.

## A component never throws

**BlazorUI is an exception-free package.** Its components behave like the HTML elements they stand beside: an
`<input>` given a `type` it does not know, a `<select>` with no options or an `<img>` with no `src` still renders
something and never takes the page down. An exception thrown out of a component's lifecycle or render breaks the
whole circuit on Blazor Server and the whole app on WebAssembly - the app's own error UI is all the user sees - so a
component of this library never throws one of its own, whatever it is given. The rule holds for every package
(core, Extras, AI) and for internal `_Bit*` components too.

- **Bad or missing input renders something, or nothing.** A missing parameter, a value of the wrong type, an
  unsupported `TValue`, a template that names an item no longer there, a parent or cascading value that is not
  there (an internal component written on its own, an input outside the `EditForm` it expects): render the
  component's empty state, a sensible fallback, or no markup at all - never an exception, in
  `SetParametersAsync`, `OnInitialized{Async}`, `OnParametersSet{Async}`, `OnAfterRender{Async}`, the render
  itself, an event handler, a `[JSInvokable]` callback or `Dispose{Async}`.
- **Validate where the value is read, not by throwing at the door.** Fall back to the default for a value out of
  range, skip the item that cannot be read, treat a null collection as an empty one - and keep the rest of the
  component working.
- **A public method of a component is a no-op on input it cannot use** (a null item, a disposed component, an index
  past the end) and returns what says so (`false`, `null`, an empty result), never an `ArgumentException`.
- **Tell the developer through the logger, not through an exception.** When the misuse is worth reporting, call
  `BitDiagnostics.ReportMisuse` (an `[Inject] private IServiceProvider` passed in) once, naming the component and
  what to do instead. It logs one warning through the app's `ILoggerFactory`, resolved optionally - an app without
  logging still works - so the app's logging setup decides where it shows: the browser console in a development
  WebAssembly app, the server log on Blazor Server. Report once per misuse, never on every render.
- **What is not covered.** An exception the app's own code throws (its `OnClick`, its `ItemsProvider`, its
  `OnChange`) is the app's, and may be let through as it is; cancellation (`OperationCanceledException` from a token
  the component was handed, `ThrowIfCancellationRequested` inside the component's own async work it catches); the
  overrides a base type forces (`Stream.Write` on a read-only stream); and plain C# APIs that are not components or
  their members (services, theme utilities, `BitCascadingValue`'s constructors) - those validate their arguments the
  .NET way. A test that wants a component to throw is a test to rewrite: assert on what it renders instead.

## The AI packages

`Bit.BlazorUI.AI` is the UI of AI apps - chat, prompt input, streaming Markdown, tool calls, agents, citations,
artifacts, structured output, generative UI - and every rule of this file holds for it as it does for Extras. What is
its own:

- **Five packages, one folder, split by what each end of an app can load.** All live under `Bit.BlazorUI.AI/`:
  `Bit.BlazorUI.AI` (the components; a Razor library), `Bit.BlazorUI.AI.Core` (the contracts, events, wire format,
  conversation, session, tools, `BitAiBuilder`, and the SSE and WebSocket client transports - a plain library with no
  UI and no ASP.NET Core), `Bit.BlazorUI.AI.Server` (`MapBitAiSse`, `MapBitAiWebSocket`, `MapBitAiApprovals`,
  `BitAiHub`, `BitAiApprovalBroker` - the only one with the ASP.NET Core shared framework, which it declares),
  `Bit.BlazorUI.AI.SignalR` (the SignalR client transport) and `Bit.BlazorUI.AI.ChatClient` (the
  `Microsoft.Extensions.AI` adapter). The UI and every satellite reference the core; nothing else references anything.
  A browser or Hybrid app must never load a type built on the server's shared framework, a server must never get a
  component, and Microsoft.Extensions.AI and the SignalR client reach only the apps that install their package -
  `BitAiPackageBoundaryTests` pins each assembly's references. So a new type goes in the package whose dependencies it
  needs and no wider one, and a convenience for another package's type is an extension method in that package
  (`ConfigureUi` in the UI, `UseSignalRTransport`, `UseChatClient`), never a member that drags its dependency into the
  core. The core opens its internals to the UI package only; the satellites stay on its public API.
- **Every type is `BitAi*`** (interfaces `IBitAi*`), in the one `Bit.BlazorUI` namespace, whichever package it is in. The
  UI package keeps `Components/`, `Markdown/` (the incremental parser and highlighter), `GenerativeUI/`, `Rendering/`,
  `Utils/` and `Extensions/`; the core keeps `Abstractions/` (contracts, events, transport) beside the conversation,
  the streaming reducer, sessions, tools, persistence and `Transports/`. Nothing references a model provider: an app
  implements `IBitAiTransport` (or uses one of the packages') and registers it through
  `AddBitBlazorUIAIServices(ai => ai.UseTransport<T>())`. A test reads a package's sources as
  `SourceFiles.Read("Bit.BlazorUI.AI.Core", ...)`, which finds the folder under `Bit.BlazorUI.AI/`.
- **The components derive from `BitAiComponentBase`**, a `BitComponentBase` that adds the options in force
  (`BitAiOptionsProvider`, else the registered `BitAiUiOptions`), their `BitAiStrings`, and `RequestRender()` - a
  re-render coalesced to one per frame interval. A component reacting to streamed changes calls that, never
  `StateHasChanged` per token. Every user-facing word goes through `BitAiStrings`.
- **Nothing of the package has to be registered for a component to render.** A WebAssembly app may lazy-load the AI
  assemblies (`BlazorWebAssemblyLazyLoad`), and then cannot call `AddBitBlazorUIAIServices` at startup, which would load
  them there. So a component reads every AI service through `BitAiComponentBase.GetAiService<T>()` - never an
  `[Inject]` or a `GetService` of its own - which takes the one the cascaded `BitAiServices` sets (a `CascadingValue`
  of it, or the chat's `Services`), else the registered one, else none and the built-in behaviour. A new optional
  service is a property of `BitAiServices` (and a type in its `Find`), never a cascade or parameter of the one
  component that reads it. A chat handed no `Session` creates its own over `BitAiServices.Transport`, so it follows
  its `UiOptions`; a tool card reads the tools of its session first. `BitAiUnregisteredServicesTests`
  renders them with the core's services alone, and `LazyAiTrimmingTests` (in the trimming suite) publishes and runs such
  an app; the Trimming page's "Lazy-loading the AI package" section is where app authors read it.
- **Its glyphs outside the core font subset come from its own subset** (`Styles/fabric.mdl2.bit.blazoui.ai.scss` and
  `wwwroot/fonts/FabMDL2.4.66.bit.BlazorUI.AI.woff2`), as Extras' `bit-icon-ex` ones do: a core component is handed
  the name as `IconName` plus `bit-icon-ai bit-icon-ai--Name` as its icon class (merged with the app's own classes
  through `BitAiIconClasses`), always as literals. A new glyph is cut into the woff2 from Bit.BlazorUI.Icons' full
  font together with its rule; `BitAiGlyphFontTests` pins the subset to the classes the sources use.
- **What it serializes of its own goes through the source-generated `BitAiJsonContext`** - the conversation snapshot
  is a persisted wire format and stays byte for byte what it was. An API that serializes a caller's type is
  `[RequiresUnreferencedCode]`/`[RequiresDynamicCode]` (messages in `BitAiTrimming`) beside a trim-safe overload
  taking a `JsonTypeInfo<T>`; no suppression stands in for either.
- **An address a model, a tool or a retrieval hands a view is never written into an `href` or a `src` as given.** It
  goes through a scheme check - `BitAiSafeUrls.Link` / `Image`, or `BitAiSourceCard`'s stricter web-only one - and an
  image through `BitAiSafeUrls.Decide`, which asks the `BitAiUiOptions.Images` policy about the address the browser would
  fetch (a relative one resolved against the base address). Markdown images, image parts, image artifacts, attachment
  chip thumbnails and source favicons all follow the policy that way.
- **What crosses the network is the wire format** (`BitAiWireSerializer`): an event is written member by member by
  `BitAiEventJsonConverter`, one JSON object told apart by its `type`, and a request is a `BitAiRequestSnapshot` of the
  same message snapshots a conversation persists. It is a contract between servers and browsers of different versions,
  so it changes by addition only - a new event or property, never a renamed or removed one - and a reader skips what it
  does not know (an unknown `type` reads as `null`). `BitAiWireContractTests` pins every event's JSON, and a new event
  type goes into the converter, `BitAiWireSamples` and the pins together. The transports built on it - SSE and
  WebSocket in the core, SignalR in its package, their server ends in `Bit.BlazorUI.AI.Server`, the
  `Microsoft.Extensions.AI` adapter in `Bit.BlazorUI.AI.ChatClient` - are tested end to end in `Components/AI/Wire`
  (the WebSocket ones on a loopback Kestrel, since the in-memory test server has no `ClientWebSocket`), and
  `AiWireFormatTrimmingTests` (in the trimming suite) round-trips the format in a trimmed and a native AOT app that
  reference the core alone.
- **The demo** has a page per component under `/components/ai/<name>` and the scenario pages under
  `/ai/scenarios/<name>` (prose pages, outside `/components/`, so the catalog does not count them), all driven by
  the scripted transports of `Demo/.../Services/AI`; the E2E host has its own (`E2EAiTransport`, a script per page).

## The packages split out of Extras

Six packages are split out of Extras - `Bit.BlazorUI.Extras.Chart` (BitChart), `Bit.BlazorUI.Extras.DataGrid`
(BitDataGrid, BitFilterBuilder), `Bit.BlazorUI.Extras.FileManager` (BitFileManager), `Bit.BlazorUI.Extras.Editors` (BitRichTextEditor, BitBlockEditor,
BitMarkdownEditor, BitMarkdownViewer and the Markdown engine), `Bit.BlazorUI.Extras.Pdf` (BitPdfViewer and its engine) and
`Bit.BlazorUI.Extras.Scheduling` (BitFullCalendar, BitResourceTimeline) - so an app pays for a heavy component only where
it uses it: a WebAssembly app can lazy-load its assembly with the pages that use it. What holds for every split
(`Bit.BlazorUI.Extras.*`):

- **A sibling folder, `src/BlazorUI/Bit.BlazorUI.Extras.<Name>/`, never one under `Bit.BlazorUI.Extras/`**, whose
  compile, TypeScript and SCSS globs would sweep it into Extras. Beside Extras, the relative imports of its stylesheets
  (`../../../Bit.BlazorUI/Styles/functions.scss`) and `SourceFiles.Read("Bit.BlazorUI.Extras.<Name>", ...)` work as they
  do for Extras. Its project has the AI UI package's shape: its own bundle and stylesheet
  (`bit.blazorui.extras.<name>.js` / `.css`), `buildTransitive` targets naming them, a `Scripts/BitBlazorUI.d.ts` of
  the core members its scripts call, a `.gitignore` of what its build writes, `InternalsVisibleTo` the tests.
- **It references the core package alone and registers nothing** - never Extras or another split, which an app would
  have to load at startup to reach it, and no service of its own (`BitExtrasPackageBoundaryTests`). The core grants it
  `InternalsVisibleTo`, both keys, as it does Extras. Its components keep their nav group (Extras) and their demo pages'
  folder; only the package the catalog names for them changes.
- **What a component that stays in Extras shares with one that moves is cut first, never referenced across.** A part
  both use that depends on the core alone moves down into the core (BitSortable, which Kanban, TileLayout and Dashboard
  render and BitBlockEditor drags on; BitVirtualize and BitImageViewer, which BitFileManager renders; the internal
  `BitItemGate` - with `[TypeForwardedTo]` in Extras for every public type of it, so nothing breaks);
  a component of Extras that rendered a moved one takes a template for it instead (BitFileManager's `PdfPreviewTemplate`,
  handed the bytes it read); a shared `JsonSerializerContext` is split, one per package. A source the template builds as
  it renders is the same one to its component (`BitPdfSource.SameDocument`), so the component keeps what it shows.
- **Each split that draws `bit-icon-ex` glyphs ships a font subset of its own**
  (`Styles/fabric.mdl2.bit.blazoui.extras.<name>.scss` and its woff2), under the classes and the font family of Extras,
  so the icon sets re-draw them all with one rule; `unicode-range` names its glyphs, or the last stylesheet linked would
  take the family over and the others' glyphs would draw nothing. A glyph is added to the rules, the range and the font.
- **Moving a component out is a break with no name changed**: a `moved` entry in `BreakingChanges.json` per public type
  of the split (`EveryPublicTypeOfASplitHasItsMove` fails on one without), Extras' regenerated `CompatibilitySuppressions.xml` (CP0001 for the moved types the baseline has), and a
  `BreakingChanges.md` entry saying what to add. The split imports `Bit.BlazorUI.PackageValidation.props` only after its
  first release.
- **Wherever the packages are listed, the split is too**: `BitPackages.ExtrasSplits` of the unit tests (every contract
  test takes its list from `BitPackages`, and `BitPackagesTests` fails on a `Bit.BlazorUI.Extras.*` project missing from
  it), the solution files, the demo's project and host pages (`App.razor`, the MAUI `index.html`), `ScssCompilerService`,
  `ComponentCatalog._packageOverrides`, the MCP server's `BlazorUIAssemblies`, the Getting started and Overview pages, the
  test hosts (Consumer, E2E, Performance, the allocation harness) and the trimming fixtures. Outside `src/BlazorUI` - the
  pack and CI workflows (`cd.nuget.packages.yml`, `cd.prerelease.nuget.packages.yml`, `ci.blazorui.yml`), the
  repository's `src/Bit.slnx`, `.github/agents/dependency-update.md` and every website or template that renders a moved
  component (the Platform website's `BitMarkdownViewer`) - it is reported, and edited only when the maintainer asks.
- **Its lazy loading is proved by a page of `Bit.BlazorUI.Tests.Trimming.LazyPackages`** and an entry in
  `LazyPackagesTrimmingTests.Pages` (Editors, Pdf and Scheduling, split first, have a fixture each that loads them in the
  router instead); `LazyPackageParts` measures it for `TrimmedSizeReportTests`, and the Trimming page's "Lazy-loading a
  package" section says what it costs. The demo's WebAssembly client marks it lazy too, so nothing the site starts with - the
  layout, `ComponentCatalog`, the home page outside a `BitLazyLoad` - names a type of it, and no public type of the demo
  derives from one: the router loads every public type as the site starts (`BitPackagesTests`).
- **A lazy package is never free at startup**: the trimmer keeps what it uses of the core and of .NET in assemblies the app
  starts with, which the Trimming page's tables state (`addedAtStartup` of `trimmed-bundle-sizes.json`). An assembly of .NET
  a split alone uses (`System.IO.Compression`, of the DataGrid and the Pdf ones) is marked beside it and named in the same
  `BitLazyLoad`, in the demo, in its fixture and in what the Trimming page says to do; a page that loads the split without
  naming it fails only where the code using it runs.

## One Escape does one thing

A field inside a dialog clears on Escape, and the dialog waits for the next press. Whoever acts on the key
claims it by preventing its default, and every surface that closes on Escape (BitDialog, BitModal, BitPanel,
the callouts, BitTooltip, BitMessage - the listeners in `Scripts/Utils.Escape.ts`, `Utils.EscapeSurfaces.ts` and
`Utils.Tooltips.ts`) leaves a claimed key alone.

- **A component that acts on Escape in .NET says so in its markup.** A Blazor `@onkeydown:preventDefault`
  holds for every key, and the handler runs too late for any listener to read its answer, so the component
  renders `data-bit-esc="claim"` on the element its `@onkeydown` listens on (or `"text"`: it acts while the
  input it is on holds text). `Utils.claimEscape` reads it on the window in the capture phase, ahead of every
  surface, and prevents the default. The value comes from one `EscapeClaim` member computed from the very state
  the handler decides on, so the key is claimed exactly when the press does something and left to the surface
  around the component otherwise (an empty field, a one-way binding, a closed list, a modified Escape).
  `BitEscapeClaimContractTests` pins the values and the surfaces; each component's tests pin its states.
- **A popup opened through `Callouts` needs no claim.** The surfaces ask `Callouts.componentContains` whether
  the key was pressed in a component whose popup is open, and leave it to that component - and so does
  `claimEscape`, so a claiming root around it (a NavPanel drawer, a dialog of the Extras) does not take the
  key away from it either. A shown tooltip is the same: `claimEscape` stops at its anchor, the way it stops at
  the nearest surface, so a claim outside the anchor never takes the tooltip's Escape.
- **One shared watch per claiming root.** A component whose own .NET keydown on its root acts on the key it
  claims there hears the presses a part inside it claimed first, too; it tells them apart through
  `BitEscapeClaimWatch` (`Utils.watchEscapeClaim`), never a copy of it.
- **No surface stops a key.** BitDialog, BitModal, BitPanel and BitCallout put no `@onkeydown:stopPropagation` on
  their roots, so the page's own Blazor handlers around one (an app's Ctrl+S) keep hearing every key while it is
  open. An outer surface tells a nested one's Escape from its own through `Utils._escapeSurfaceOwners` instead: the
  innermost surface records itself as the key bubbles through its root (`claimSurfaceEscape`), the outer ones read
  that (`isNestedSurfaceEscape`), and the ones whose .NET handler acts on Escape are told through `OnEscapeVerdict`,
  sent by the one `Utils.sendEscapeVerdicts` and taken once by a `BitEscapeVerdict` - never a copy of either. It
  answers only the presses that are not the handler's own, and the one after them, so an own press costs no round
  trip. What a watch registered after the render cannot cover - the press between a BitCallout's open render and the
  round trip that registers its popup - is claimed from the render (`data-bit-esc` on its root). A component whose .NET keydown handlers hear every key of its content leaves the keys of a surface rendered
  there alone through `Utils.isInNestedSurface` (BitDataGrid's cells, rows and headers, BitSwiper, BitCarousel).
  `BitSurfaceKeyPropagationContractTests` pins the keys reaching the page.
- **A surface that dismisses itself in its own .NET keydown handler asks the JS side first.** `BitPanel`
  (`Utils.setupEscapeGuard`) and `BitCallout` (its anchor and its content, `Utils.watchNestedEscape`) go by one
  per-press `OnEscapeVerdict`, which folds a nested surface, a claim, an open popup opened from inside (and, for the
  panel, a prevented default and an IME composition) into one answer - never a channel of their own for one of them.
  A callout names itself to `Utils.isEscapeOfOpenCallout`, since it is the innermost open callout the key closes.
- **The Escape of an IME composition is nobody's.** Every script of both packages reads it through
  `Utils.isComposingKey` (the one reading of `isComposing` and the legacy 229 key code), every listener that closes
  something leaves it alone, and `Utils.stopComposingEscape` stops it on the document element, ahead of Blazor's
  delegation, so no .NET handler hears it in any engine - a component never tests for it in C#.
  `BitEscapeClaimContractTests` pins both.
- **Nothing guesses from what the target looks like.** No selector of inputs, roles or `aria-expanded`
  decides who owns the key; a component the claim and the open popup do not cover is fixed by claiming,
  never by teaching a surface a new selector. A consumer's own control opts in the same way.

## A disabled component runs none of the page's activation handlers

`pointer-events: none` is not a disable: a screen reader activates what it announces by dispatching a
`click`, which ignores it, and a click or key of an enabled control inside a disabled component bubbles
up to its root. A natively disabled form control runs none of these, so a component whose `Disabled`
makes it unavailable splats its root with **`@attributes="DisabledAwareHtmlAttributes"`**, never
`HtmlAttributes`: while disabled it drops the page's handlers of the events an element is activated
through (`BitComponentBase.ActivationEvents` - click, dblclick, auxclick, contextmenu, mouse/pointer
down and up, touchstart/end, key down/up/press) and keeps the ones that only follow the pointer or the
focus (a hover, a focus). `BitElement` splats the same dictionary in its builder. A part whose disabled
state also follows another component's (a `BitPivotItem` of a disabled `BitPivot`) overrides
`IsActivationDisabled`, never filters by hand.

- **Its own handlers still guard `Disabled` in C#**, a group's handler checking the group's `Disabled`
  as well as the item's (`BitButtonGroup.HandleOnItemClick`): a key press, a screen reader or a script
  still delivers a click to a button that `DisabledInteractive` / `AllowDisabledFocus` keeps out of the
  `disabled` attribute, and to every link.
- **Not covered**: a component whose `Disabled` only switches one behaviour off while the content it
  hosts stays live - `BitBadge` on its host, `BitTooltip` and `BitCallout` on their anchor,
  `BitAccordion` / `BitAccordionList` (the panel stays live), `BitCarousel` / `BitSwiper` (the slides),
  `BitPivot` (the open tab's panel - its tabs are covered), `BitMap` (the overlay), a pane, panel,
  dialog (`BitMessageBox`, `BitNavPanel`) or layout - keeps `HtmlAttributes`, since what bubbles up to
  it there is an enabled control's own event. The test is whether page content inside the root is still
  usable while disabled: `BitCard`'s `pointer-events: none` on its whole root, `BitNavBar`'s on its header
  and footer, the `BitDataGrid`'s disabled controls and the `BitPdfViewer`'s `inert` regions say it is
  not, so those are covered.
- `BitDisabledActivationContractTests` renders every component that uses it with splatted handlers,
  disabled and enabled, and with an enabled control in its content, and every content host keeping
  them; a new one goes in one of its lists.

## A disabled component says so the same way everywhere

An app's stylesheets, scripts and test locators are written against the markup a disabled component
renders, so it is one contract for the whole library, and the ThemingPage's "Styling a disabled
component" section is where consumers read it:

- **The root carries `bit-dis`** while `Disabled` is set, from `BitComponentBase`'s root classes - the one
  hook for "this component is disabled", whatever element the root is.
- **A native control rendered disabled writes `disabled` and `aria-disabled="true"`**, both
  (`button`, `input`, `select`, `textarea`, `fieldset`, `option`, `optgroup`): `:disabled` and
  `[aria-disabled="true"]` each find it. The aria-disabled expression covers everything the disabled one
  does, never less (`@(X ? "true" : null)` beside `disabled="@X"`) - a string, since a bool would render
  as an empty attribute. An input the page splats `InputHtmlAttributes` onto writes
  `aria-disabled="@GetInputAriaDisabled(X)"`, which keeps the page's own value while enabled (read
  through `GetSplattedInputAttribute`, the one lookup of a splatted input attribute). A
  `type="hidden"` input is left out: nothing reaches it.
- **Both attributes read one name.** `X` is a parameter, a property or a local - negated or compared with
  `is true` / `is false` at most - never a condition written out in the tag: a compound or a call computed
  once into a local (`@{ var hideDisabled = Disabled || !CanHideColumn(col); }`, or a plain `var` in a code
  block) or a private property (`NoPages`, `PreviousPagesDisabled`) is evaluated once per control, which
  matters when it calls an app's delegate per row, and cannot drift between the two copies. aria-disabled
  may say more than that name (`(okDisabled || _isLoading) ? "true" : null`).
- **Markup built in C# follows the same rule**: a RenderTreeBuilder that writes `disabled` writes
  `aria-disabled` into the same element (`BitRichTextEditor.Toolbar.cs`, the markdown task checkbox).
- **A control kept focusable while unavailable writes `aria-disabled="true"` alone** - a loading button,
  `AllowDisabledFocus` / `DisabledInteractive`, a link, which has no `disabled` - since the native
  attribute would drop the focus to the body.
- **Never `disabled` on any other element** (HTML defines it on the form controls only), and never
  `aria-disabled` on a structural wrapper just because it is the root: the state goes on the element
  that stands for what is unavailable. `BitElement` is that element rather than a wrapper of one, so it
  writes `aria-disabled` on whatever tag it renders.
- **SCSS keys a part on both** (`&:disabled, &[aria-disabled="true"]`), the second being what reaches
  the focusable-but-unavailable controls; a whole disabled component is styled from `.bit-dis`.
- `BitDisabledMarkupContractTests` reads every package's markup - `.razor` and RenderTreeBuilder `.cs` -
  for the native-control rule, the one name and that aria-disabled covers it (resolving the locals and
  the properties a condition is computed from), and renders every component of the activation contract's
  lists, disabled and enabled, for the root class and the pairing. `BitDisabledStateBrowserTests`
  (`Tests/Performance`, one `?part=` of `/regression/disabled-state` per component) reads the live DOM
  of every engine for the same, through a runtime toggle of `Disabled` and back.

## Right-to-left rules work without `:dir()`

`:dir(rtl)` is how a stylesheet reads the direction an element is actually laid out in, inherited or not, so it
is the selector to reach for. But it arrived late (Chromium 120, Safari 16.4), the WebViews a Blazor Hybrid app
runs in can be older, and an engine that does not know a selector drops the whole rule - every other selector in
its list too. An explicit `Dir="BitDir.Rtl"` renders the `bit-rtl` class (and `dir="rtl"`), and that has to keep
working there:

- **Write the two in one forgiving `:is()`**: `.bit-mdl-tlf:is(.bit-rtl, :dir(rtl))`. An engine without `:dir()` drops
  only that alternative and keeps the class, and `:is()` (Chromium 88, Safari 14) is older than `:dir()`, so one rule
  covers both and nothing is written twice. When the class is on an ancestor, the alternative reaches it through child
  combinators only (`.bit-ttp-wrp:is(:dir(rtl), .bit-ttp.bit-rtl > *)`,
  `.bit-msg-prb:is(:dir(rtl), .bit-msg.bit-rtl > .bit-msg-prg > *)`): a descendant combinator would also reach into a
  nested instance that reads the other way, which `:dir()` gets right.
- **A class behind a descendant combinator goes inside `@supports not selector(:dir(rtl))`**, as a rule of its own with
  the same declarations, in the same at-rules (`.bit-crd.bit-rtl .bit-crd-skb::after`): there, where nothing better is
  known, reaching a nested instance is the lesser loss.
- **A `:dir()` outside `:is()` / `:where()` stands in a list of its own**, never beside a selector without it, and
  then needs one of the counterparts above as a separate rule.
- **Not covered**: what is inside `@supports selector(:dir(...))` (BitIcon), which only an engine knowing `:dir()` reads.

## A direction Dir does not name is read, never assumed

`Dir` left unset inherits the page's direction and `Dir="BitDir.Auto"` takes its content's. The stylesheets follow both
through `:dir()`, so nothing computed from the direction reads `Dir == BitDir.Rtl` and takes everything else for left to
right - the layout and the behaviour would disagree.

- **A script resolves it itself.** It is handed `ExplicitRtl` (`true` / `false` for a named direction, `null` for unset
  or Auto) and reads `Utils.isRtl(el)` when it needs it, never once when it registers (`Callouts.toggle`,
  `Swipes.setup`, `Pivot.setup`) and never on a scroll or every frame where a direction-free measure does (an offset
  taken as `Math.abs(scrollLeft)`). A position a script hands .NET is measured in the direction already
  (BitColorPicker's pointer, from the inline-start edge).
- **.NET asks at the moment it acts**: `await IsRtlAsync(_js)` (`Utils.isRtl` off the root, or the element given)
  answers a named direction without a round trip; a key handler asks through `await IsRtlArrowAsync(_js, e.Key)`, which
  answers false without asking for every key but the horizontal arrows, and only once nothing else has turned the key
  away. An arrow the user moved on from while that round trip was out (a Tab, a click took the focus elsewhere) is
  refused by the script and cancels the handler with an `OperationCanceledException`, which Blazor drops, so the
  handler never steals the focus back; a handler that still owes the key a consumer callback catches it around the part
  the key drives (BitOtpInput), and a key handler never asks through `IsRtlAsync`. A component that knows more than `Dir` says (a culture that writes right to left) overrides `ExplicitRtl` with
  `BitCssClasses.ExplicitRtl(Dir, _culture)`, and both helpers follow it. Two reads that do not depend on each other are
  sent together (BitCarousel's measurement and direction), and one a later handler of the same gesture depends on is
  kept as a task it awaits (BitNavPanel's swipe), since a JS-invoked .NET handler can run before an earlier one's round
  trip has returned.
- **What is rendered from the direction** reads a value resolved along with a measurement the component takes anyway
  (BitCarousel's `_IsRtl`, BitFullCalendar's `SetAutoDirection`, read once per change of its parameters rather than
  after every render), or is left to the stylesheet (BitSwiper's chevrons through BitIcon's `bit-ico-frt`, BitPersona's
  initials).
- **A right-to-left rule reads `:dir(rtl)`**, and the class or `[dir]` an explicit Dir renders only as its fallback
  (previous section). An input that is left to right by definition (`type="tel"` with no `dir` of its own) is never
  `:dir(rtl)`, so its rule reads the direction off its parent (`.bit-phi-fgp:dir(rtl) > .bit-phi-inp`).
  `BitComponentDirFallbackTests.EveryRtlRuleAlsoFollowsADirectionDirDoesNotName` fails on a rule that reads the class alone.
- The bUnit tests stand the browser's answer in with `TestRtl`: `Context.JSInterop.UseRtl()` (or `UseRtl(false)`),
  `SetupIsRtl()` for an answer given later or a failure, and `VerifyIsRtlInvoked()` / `VerifyIsRtlNotInvoked()`. A
  suite still calling `Setup<bool>("BitBlazorUI.Utils.isRtl", ...)` itself moves to them when it is next changed;
  `BitDirResolvedBrowserTests` (`/regression/dir-resolved`) reads the live layout and drives the keys, the pointer and
  the placement in a box that reads each way.

`BitComponentDirFallbackTests` checks this for every stylesheet of every package, mixins included (a mixin's
counterpart is looked for in the mixin itself). A rule whose explicit `Dir` is handled some other way (the root class
setting a variable the part reads, or the C# doing the turn) goes in its `CoveredOtherwise` list.

## A number in markup reads the same in every culture

Blazor writes an attribute value that is not a string with its `ToString()` in the current culture, and an interpolated
string formats its numbers the same way. A negative number comes out as `‎−1` under fa-IR and `؜-1` under
ar-SA, a decimal as `1,5` under de-DE - none of which a browser reads as a number. A roving `tabindex` of -1 is then
ignored and every day of a calendar lands in the tab order; `margin:1,5px` is dropped.

- **An attribute bound to a number that can be negative is bound to a string**: `tabindex="@(focused ? "0" : "-1")"`,
  never `? 0 : -1`; a computed one (`aria-setsize` of -1 while the size is not known) through
  `.ToString(CultureInfo.InvariantCulture)`. A number that is never negative is safe as it is.
- **A number written into a style, a CSS variable, an SVG attribute, an id or a selector goes through
  `FormattableString.Invariant($"...")`** (or `ToString(CultureInfo.InvariantCulture)`), whatever its type.
- **Text for a reader stays in the culture**: an `aria-label`, a `title`, the text an input shows, the value text of a
  slider are formatted for the person reading them.
- The unit suite runs in the machine's culture (invariant on CI), so `BitCultureInvariantMarkupContractTests` renders the
  components that write such numbers under fa-IR and ar-SA, and fails on a negative number literal bound to an attribute
  in any `.razor` of the packages. A test's expected markup is built invariantly too (`FormattableString.Invariant`),
  or it fails on the machine of everyone whose culture writes numbers differently.

## A key pressed in a bUnit test is a bUnit `Key`

`element.KeyDown(Key.Down)`, `Key.Tab + Key.Shift`, `Key.End + Key.Alt`, `Key.Enter + Key.Control`, `Key.Get(',')`,
rather than a `new KeyboardEventArgs { ... }` written by hand. A named key carries the `Code` a browser sends with it
(`Key.Space` is `" "` and `Space`), and `Key.Command` is the `MetaKey`.

- **A typed character's `Code` is the character** (`Key.Get('a')` sends `a`, where a browser sends `KeyA`). A handler
  that reads the `Code` of one (BitMarkdownEditor's shortcuts key, `Slash` whatever character the layout puts on it) is
  pressed with the browser's code: `Key.Get("?", "Slash") + Key.Control`.
- **What `Key` cannot say is still written out**: `Repeat` (the `repeat` argument of `KeyDown`), `IsComposing`, a
  `Location`, or a key built from a variable.
- A suite still building its own `KeyboardEventArgs` moves over when it is next changed.

## Demo pages

A component's demo page is
`Demo/Client/Bit.BlazorUI.Demo.Client.Core/Pages/Components/<Category>/<Component>/<Component>Demo.razor`,
hosting one or more `DemoExample` sections. A multi-API component splits them across `BitPivotItem`
tabs (`_..ItemDemo`, `_..CustomDemo`, `_..OptionDemo`), each with its own `.razor`, `.razor.cs` and
`.razor.samples.cs`.

- **`SecondaryNames` is the nav item's `Description`, exactly.** The `Description` of the component's item
  in `Shared/MainLayout.razor.NavItems.cs` is the one list of what a component is also called - the
  catalog, the search box and the MCP server read it from there - so the page's `DemoPage` passes the same
  names, in the same order and spelling, split on the commas:
  `Description = "Radio, RadioButton"` is `SecondaryNames="@(["Radio", "RadioButton"])"`. A nav item with
  no `Description` means a page with no `SecondaryNames`. A new alias goes into the nav item first and is
  then copied to the page, never added to the page alone; the words that only describe a component
  (`Data`) stay in the nav.
- **Order.** Component-specific sections first, starting with `Basic`; then the five near-identical
  look-and-feel ones, last and in this order: `Color`, `External Icons`, `Size`, `Style & Class`,
  `RTL`. A new section goes after the last component-specific one, before `Color`.
- **Numbering.** From 1, no gaps, in render order:
  `<DemoExample Title="Basic" RazorCode="@example1RazorCode" CsharpCode="@example1CsharpCode" Id="example1">`.
  `Id="exampleN"` and the `exampleNRazorCode` / `exampleNCsharpCode` fields share the `N`, and the
  fields are declared in that order. Reordering or inserting renumbers every later section, in the
  `.razor` **and** the `.razor.samples.cs`, plus any `Href="#exampleN"`.
- **A section only uses what has already been introduced.** A demo page is read from the top down, so
  a section may only use the parameters and the features its own section, or an earlier one, has
  introduced.
- **The parameter table is sorted by name, like the component's parameters.** A page's `componentParameters`, and
  `DemoPage`'s shared `_componentBaseParameters`, `_inputBaseParameters` and `_textInputBaseParameters`, list their
  rows in the order of their `Name`, with case ignored. A new row goes in at its place, and a renamed row moves to its
  new place. `BitParameterOrderContractTests` fails on a row out of order.
- **A multi-API component's tabs stay aligned**: same sections, same order, same titles, same data
  (same labels, same number of button groups per section) - only the API differs.
- **A library-wide enum's table is written once.** `BitColor`, `BitSize`, `BitVariant` and the other
  types many pages list come from `Models/DemoSharedEnums` (`DemoSharedEnums.BitColor()` in the page's
  `componentSubEnums`), with one anchor id per type. A page passes `description:` for its own line above
  the table and `.Only(...)` for the members it supports (BitPagination's eight general colors; a name
  that is not a member throws, as does naming none), and keeps a table of its own only when the members
  mean something different there (BitLoading's pixel sizes) - still under the shared table's anchor
  id, and a type of its own never under a shared one (BitPersonaSize is `persona-size-enum`). A
  default that holds on one page only goes in that page's parameter description, not in the table. A
  shared table writes nothing but its anchor id: the members and values are read off the enum in
  declaration order, and the prose is the enum's own XML documentation, which
  `MSBuild/DemoSharedEnumDocs.targets` writes into a generated half of `DemoSharedEnums` before every
  compile (a WebAssembly page has none to read) - so a table's wording is changed in the enum's doc
  comments, and a new shared table names its enum in that file as well as adding its factory. A missing
  summary only empties a cell at runtime; `DemoSharedEnumsTests` is what fails on it, and pins every
  page's anchor ids - one per type, shared or not.
- **A parameter typed with a library-wide enum links the shared table and names what it honours.**
  `BitPlacement`, `BitPosition`, `BitShape`, `BitLineStyle` and `BitSelectionMode` are shared tables
  like the rest; a page adds the one it needs to its sub-enum list and points its row at the table's
  anchor id (`Href="#placement-enum"`). Which of the values a particular parameter honours is the row's
  own `Description` - it is what the site renders and what the MCP server hands an agent, and a
  component honouring four of nine values says nothing without it.
- **The samples match what is rendered.** `RazorCode` / `CsharpCode` are what a reader copies out, so
  they carry the markup that section actually renders, including any parameter added or renamed.
- **A feature that is not one file gets one tab per file.** `RazorCode` + `CsharpCode` is one file -
  the markup with its own `@code` block - and stays how nearly every section is written. A section
  whose feature also needs an isolated stylesheet, or a code-behind worth reading beside the markup,
  adds `CodeFiles="@exampleNCodeFiles"`, a `DemoCodeFile[]` field declared with the other `exampleN`
  fields:

  ```csharp
  private readonly DemoCodeFile[] example3CodeFiles =
  [
      new("BitFooDemo.razor.scss", example3ScssCode),
      new("BitFooDemo.razor.cs", example3CodeBehind),
  ];
  ```

  The pair is then the first tab, named by `RazorCodeName` (`.razor` unless it is set), and each file
  is one more. Name a file the way it would be named on disk: the name is both the tab and what says
  which language it is in. A tab named after something other than a file (`"Program.cs additions"`)
  passes its language as the third argument. One pane draws no tab strip, so an example that has only
  `CodeFiles`, or only the pair, looks exactly as it always has.

- **A page too long for one page is split into topics**, each a page of its own. `DemoPage HasTopics
  Topic="@Topic"`, a second route `@page "/components/<name>/{Topic}"` beside the page's own and a
  `[Parameter] public string? Topic` in its code-behind; then every `DemoExample` sits inside a
  `<DemoTopic Title="..." Route="..." Description="...">` (the first is the overview, with no `Route`).
  Only the topic the address names renders: the overview carries the notes and closes with a card per
  topic, the strip under the title and the pager at the foot link them all, and the CSS variables and
  the API tables are the `/api` topic. Sections keep one numbering across the whole file (the anchors
  stay unique, so a section's address is its topic's plus `#exampleN`), and what the page renders
  beside the topics (BitCommandPalette's one modal palette) is drawn on every one. The MCP server reads
  the topic around each section as its `Tab`, with the topic's address. Reach for it past ~30
  sections whose subjects fall apart into groups; a multi-API page keeps its `BitPivot`. A topic's
  sections are written inline (BitCommandPalette) or are a component of their own inside the
  `DemoTopic` (BitChart's `<_BitChartBarDemo />`, one per chart type or feature). The component's nav item
  takes `Match = BitNavMatch.Prefix`, so it stays selected on every topic; the server lists each topic in the
  sitemap and answers an address naming no topic of the page with a 404 (`Startup/Middlewares.cs`), both off
  the same markup the MCP server reads. A link to a part of the API tables (`#css-variables-section`, a
  class-styles anchor) is written to the `/api` topic: `/components/<name>/api#<anchor>`.
  `DemoPageContractTests` pins the routes, the overview and that every section is in a topic.

## The two page shells

Every page is one column of anchored sections with the "on this page" rail beside it; only what the
sections hold differs.

- **Prose pages** (Overview, Getting started, Theming, Iconography, Trimming, Terms): `DocsArticle` +
  `DocSection` - eyebrow, title, badges, lead, sections separated by air and a hairline, then
  `DocFeedback`.
- **Component pages** (~150): `DemoPage`, the same shell by hand (`.doc-shell` / `.doc-main` /
  `.doc-head`, `DocSection`s for Notes, Introduction, Usage, API), for the two things `DocsArticle`
  does not offer - the reduced-motion class on the shell and the component-source links inside
  `DocFeedback`. Usage holds `DemoExample`s: title bar, folded source, live preview - **the source
  stays above the preview**, to be compared against what runs underneath it.

Shared by both:

- **`SideRail`** - the "on this page" rail, built purely from DOM headings marked
  `example-section-title`; nothing declares its contents in C#. `DocSection` marks its own (an `h2`,
  or an `h3` when nested in another as `Level="3"`), `DemoExample` its `h3`, `DemoPage` its cards'. It
  indents an example or subsection under its host section by the heading level the DOM read reports. A
  page too long for a flat list of chapters (Theming) groups its sections into chapters of `Level="3"`
  subsections instead of growing the flat run.
- **`ComponentCatalog`** - the one list of components, DERIVED from `MainLayout.NavItems`, so adding a
  component to the nav is all it takes. It powers the `/components` gallery, the home page's category
  grid, the header's search box, the category above a component's title, and the prev/next pager on
  every demo page. Of its own it adds a one-line summary and glyph per component, an icon and blurb
  per category, and the category's NuGet package (Extras and Theming -> `Bit.BlazorUI.Extras`, AI ->
  `Bit.BlazorUI.AI`, Legacy -> `Bit.BlazorUI.Legacy`, the rest core), with the components of the Extras group that ship
  in a package split out of Extras listed apart (`_packageOverrides`, read off their assemblies) - the card's badge, the
  gallery's group line and the component page's package tag and source link follow it; a component with no glyph falls back to its category's, so
  the map may lag the nav without leaving a card blank. `ComponentCatalog.Search` ranks matches (name,
  then alias, then the words that only describe it); the gallery uses it when a term is typed, the
  header's box always.
- **`SiteCommandPalette`** - the site's Ctrl+K, a `BitCommandPalette` in `MainLayout`: every
  component and guide of the nav, and, once something is typed, every topic and example section of
  the component pages, fetched once from the server's `api/SiteSearch/GetSections` (read off the same
  demo markup as the MCP server, which only the server carries). The CommandPalette pages leave it
  out: their own modal palette is the one they show, and an app has one. The header's search box
  keeps `/`.
- **`Styles/abstracts/_docs.scss`** - the docs layer's own tokens and mixins (rhythm, measure, focus
  ring, surfaces, scrollbars, eyebrow, display type), each either derived from a `--bit-*` token, so
  all four presets and both schemes re-skin the chrome for free, or a pure layout value the library
  has no opinion about. A scoped `.razor.scss` imports this one file.

Three rules that are easy to get wrong:

- **Scoped CSS needs an anchor.** `::deep` compiles to `[b-scope] .foo`, and the scope attribute lands
  only on plain HTML elements written in that `.razor`. A page whose root markup is all components
  (`<PageOutlet>`, `<DocsArticle>`) has nowhere for it to land, so it wraps the part it styles in a
  plain element of its own (see `.icon-browser`, `.theming-doc`). The same holds inside a `DemoExample`: a
  class styled through an unanchored `::deep` and handed only to components (`Class`, `Classes`, a template)
  matches nothing, so the section's markup sits in a plain `<div>`. `DemoScopedCssAnchorTests` fails on one
  that does not, for every `.razor.scss` of the demo client at once.
- **Prose rules stop at the section's own children.** `.doc-prose` sits on the prose pages only, but
  the same care applies wherever a wrapper can contain a live preview: a descendant selector for `ul`
  would re-indent a BitNav's list, one for `code` re-skin the Text demo's output. Every rule in that
  block is bounded with `>`.
- **Reduced motion is honoured on the component pages and ignored everywhere else.** There the
  animation is the subject, so those pages collapse the motion tokens (`.demo-reduced-motion`) and
  offer the ForceAnimation toggle to turn them back on; every other page restores the untouched
  `-full` values at `:root` and carries `bit-fam` on `.site-content`. Both halves live in
  `Styles/app.scss`, the class gated by `MainLayout._isDemoPage`.

## The MCP server

`Demo/Bit.BlazorUI.Demo.Server` hosts the library's MCP server at `/mcp`, mirroring every tool as a
plain HTTP GET under `/api/mcp/...` so each is inspectable from a browser. The tools are in
`Controllers/McpController.cs`, with `McpPrompts` and `McpResources` beside them; everything they
answer from is in `Services/Mcp`. `Tests/Bit.BlazorUI.Tests.Mcp` drives it over HTTP against the app
as actually deployed.

Nothing is written down twice: the nav (`MainLayout.NavItems`, via `ComponentCatalog`) decides which
components exist and what they are also called, the loaded assemblies which package each ships in and
what it is generic over, the demo pages the hand-written parameter tables and worked examples, the
iconography page's `IconCatalog` the glyphs with their categories and the everyday words that point at
MDL2's own (so `FindBitBlazorUIIcons` finds a house by teaching the page's search box, never by
growing a second table), the analyzer's `BreakingChanges.json` the names removed or renamed since 10.5.0
(`GetBitBlazorUIBreakingChanges`, and the `upgrade-bit-blazorui` prompt that works through them), the XML
documentation everything else. So **adding a component to the nav is
all it takes for it to appear in the catalog, the search index and the completions.**

- **Eight tools, and the count is the design** - every description is paid for in every request. A
  listing is not a tool but what a retrieval tool answers with no argument
  (`GetBitBlazorUIComponent`, `GetBitBlazorUIType`, `GetBitBlazorUIThemingGuide`); a single-item
  lookup is not a tool when one taking a set already resolves each member.
- **Markdown, never JSON, and no output schemas.** JSON repeats a table's four field names per row,
  and `UseStructuredContent` sends the payload twice (`structuredContent` and text, for clients that
  cannot read a schema).
- **The server's `instructions`** (`BlazorUIMcpInstructions`) are all it says before being asked
  anything, so they carry only what a per-tool description cannot: which tool to call first, and the
  seven rules that decide whether markup that compiles also looks right. Nothing else on the server
  restates them - the prompts point at them - and their counts are interpolated from the catalogs,
  never typed.
- **Redundancy is designed out of the answers too.** A component's own types are documented in full;
  library-wide enums are named with their values and left to `GetBitBlazorUIType`. The three inherited
  parameter sets - `BitComponentBase` (nearly every component), `BitInputBase` (the inputs),
  `BitTextInputBase` (the ones typed into) - are three lookups, not three hundred repetitions: each
  answer NAMES the parameters it takes from each as that component closes it (BitTextField's is
  `BitInputBase<string>`) and points at the set for the prose. A multi-API component's tabs are the
  same sections in another API, so the examples tool answers with the first tab and says the others
  exist. A section written over several files is fenced once per file: the markup and its `@code`
  block keep the bare `razor` and `csharp` fences the client has always been sent, and every file
  beyond them is named above its fence - the name is what says where the code goes. Never left out is
  a NAME: every library type a signature mentions is named back with its members and the call
  returning it, since a type belonging to one component is kept out of the type listing.
- **The type has the last word on what exists, the demo page on how it is described.** The tables are
  the better prose and what the site renders, but a parameter added without updating the page is
  invisible in them, and one this server does not name is one an agent will not use. So each answer is
  the table plus every `[Parameter]` on the compiled type it does not name, its default read off a
  constructed instance; likewise the public members, less what is public only to be called from
  elsewhere (`[JSInvokable]` callbacks, generated `Assign*` setters). The one part of an API with no
  type behind it is the public `--bit-<Component>-*` custom properties: the demo page's
  `componentCssVariables` table is their whole source, and the answer carries it with the one thing
  the names do not say - that they inherit, so `:root`, an ancestor and an instance's `Style` are all
  places to set one. The other part reflection alone misses is an **extension member**: one package's
  contribution to another's type is compiled into the container that declares it, so a type's answer
  carries what the packages add to it (`BlazorUIExtensionMembers`, read off the `<Extension>$` marker
  rather than off the generated names), and a container nobody writes - `BitThemePresetsExtensions` -
  is kept out of the listing and answered as a pointer to the type its members are read off.
- **What a table cannot say is derived rather than left out**: which parameters are two-way bindable
  (an `X` with an `XChanged` beside it, printed as `@bind-X`), what constrains a generic component's
  type arguments, whether a type named beside a component is a class it takes or a component that
  goes inside its markup, and the `<Component>Params` a `BitParams` ancestor sets its defaults with -
  read off the component's own `[CascadingParameter]`, so it is in neither table, and named with the
  call that lists its members rather than tabulated, since its members are the parameter table again
  as nullables.
- **A method is answered as the signature it is called with** - `PanTo(BitMapLatLng center, bool
  animate = true, bool essential = false)` - never as the delegate type a demo page writes it as
  (`Func<BitMapLatLng, bool, bool, ValueTask>`): the names, the nullable annotations and the defaults
  are read off the method, the prose stays the page's (`WithSignatures`, `BlazorUIReflection.Signature`).
  A row keeps to the overload whose parameter types it writes out, so each overload keeps its own prose,
  and an overload no row describes is listed with its own XML summary. A service's member table, an own
  type's rows and the extension members are written as signatures the same way.
- **A component's answer is narrowable.** The largest run to tens of thousands of characters, which a
  client that caps a tool's output saves to a file and shows the model the start of. So
  `GetBitBlazorUIComponent` takes `section` - a heading, or a parameter, member or CSS variable name, or
  several - and a long answer opens by naming its sections. A search hit below a component names the
  narrowed call rather than the whole reference, so a narrowed answer still opens with the generic
  constraints and the package line, and a picked row keeps its table's columns.
- **A whole answer keeps its worked examples.** One answer is capped at `BlazorUIMarkdown.MaxLength`, and the
  examples are the last section and the part an agent copies from, so a whole reference over the cap leaves out whole
  sections instead - the ones just before the examples, backwards (the own types, the library types), never the first
  table - and names them where they would have been, with the `section` call that returns each (`AppendFitted`). A
  plain cut at the cap is only the last resort, for an answer whose first table and examples alone run past it.
- **A change to a component is a change to its MCP answer.** Everything the server says about a component is read
  off the component, its own types and its demo page, so a new parameter, type, member, example or demo section
  changes the answer, and a component that grows can push it past the cap. After changing any of them, run the
  suite - `dotnet run --project Tests/Bit.BlazorUI.Tests.Mcp` (a few minutes: it builds and boots the demo server) -
  alongside the unit tests. It is a separate project that `dotnet test` of the unit suite does not run, and CI runs it.
- **A miss answers with the nearest names** (`BlazorUISuggest`, edit distance over the names less
  their shared `Bit` prefix) rather than a refusal, and never as a failed tool call.

The demo pages' `.razor` files are embedded into the **server** assembly by its .csproj - the client
would otherwise ship four megabytes to every WebAssembly visitor. Only the markup naming and ordering
the example sections is read from them; the samples and tables are reflected off the compiled page
types, where reflection cannot misread them.

## Theme tokens in component SCSS

Component stylesheets never hard-code a design-system decision; they read the global tokens declared
in `Bit.BlazorUI/Styles/theme-variables.scss` (defaults in `Styles/Fluent/*.scss`, family aliases in
`Styles/family-tokens.scss`). That is what lets the packaged Material and Cupertino presets re-skin
the whole library from one `:root[bit-theme="..."]` block.

- **Type**: `font-size` from the ramp `$tg-fs-2xs..4xl` (never `spacing(n)`, which is rhythm only);
  size classes map sm -> `$tg-fs-xs`, md -> `$tg-fs-sm`, lg -> `$tg-fs-md`. `font-weight` from
  `$tg-fw-light/regular/medium/semibold/bold`, never a literal number. Labels of interactive controls
  also set `letter-spacing: $tg-ctrl-letter-spacing`; buttons and tags add
  `text-transform: $tg-ctrl-text-transform`.
- **Shape**: the outer corner from the family alias - `$shp-radius-control` (inputs, pickers, badges,
  pagination, ...) with its sub-families `$shp-radius-button` (buttons, dialog actions),
  `$shp-radius-chip` (tags, in-field chips) and `$shp-radius-selection` (the checkbox box);
  `$shp-radius-surface` (cards, accordions, messages); `$shp-radius-popup` (callouts, menus, tooltips,
  snackbars); `$shp-radius-dialog` (dialogs, modals); `$shp-radius-sheet` (the inner corners of panels,
  square unless a preset rounds them). Two parts design systems shape apart have a primitive of their own:
  the tab-strip selection indicator `$shp-radius-tab-indicator` / `-base` and the linear progress track
  and bar `$shp-radius-progress` (square under Fluent, rounded under the Extras presets). Sub-elements use the scale
  `$shp-radius-none/xs/sm/md/lg/xl/2xl/full`. Heavier strokes (underline focus, selection indicators,
  thumb rings) use `$shp-border-width-thick`; inline spinners `$siz-spinner-stroke`.
- **Size**: control heights per size class `$siz-ctrl-sm/md/lg` (also 32px icon-button squares),
  control padding `$siz-ctrl-pad-x-sm/md/lg` / `$siz-ctrl-pad-y-sm/md/lg`, minimum control width
  `$siz-ctrl-min-width`, glyphs inside controls `$siz-icon-sm/md/lg`, checkbox box / radio ring
  `$siz-sel-sm/md/lg`, popup list row heights `$siz-item-sm/md/lg`, pivot headers `$siz-tab` with
  selection-indicator stroke `$siz-tab-indicator`, separator thickness `$siz-divider`, linear progress
  tracks `$siz-track-sm/md/lg`, switch track and knob `$siz-switch-w/h/thumb-sm/md/lg`, slider handle
  `$siz-slider-thumb-sm/md/lg`, badge height and dot `$siz-badge-sm/md/lg` / `$siz-badge-dot-sm/md/lg`,
  tag (chip) height inside its rule `$siz-chip-sm/md/lg`, scrolling popup lists `$siz-popup-max-height`.
- **Spacing & layout**: dialogs and message boxes inset their content with `$spa-dialog`, cards with
  `$spa-card-sm/md/lg`; dialog action footers lay out via `$layout-dialog-actions-direction` /
  `$layout-dialog-actions-justify` / `$layout-dialog-actions-align` (never a literal `row` /
  `flex-end` / `center` in a dialog footer - Cupertino stacks its actions full width).
- **Elevation**: `$box-shadow-card/popup/dialog/sheet/tooltip/snackbar/appbar-top/appbar-bottom` per
  surface family (plus `$box-shadow-card-hover`, the lift of a card under the pointer), never
  `$box-shadow-callout` directly.
- **Motion**: `$mot-easing` for state transitions, `$mot-easing-decelerate` / `-accelerate` for popup
  entry / exit; never a literal `ease` or `cubic-bezier` outside a looping loader keyframe. A duration
  that must survive `prefers-reduced-motion` (a color flash rather than a movement, BitModal's refusal ring)
  reads `$mot-duration-full` / `-short-full` / `-long-full`, never `--bit-mot-*-full` itself
  (`BitMotionTokenTests`). Whether motion is reduced is inherited state, the `--bit-mot-*-reduced` tokens: declared on `:root`
  under the query, withdrawn (`initial`) by `.bit-fam`, and read by every rule that substitutes the plain
  aliases again (`:root`, a scoped preset, a motion overlay, `.bit-fam`), so none of them decides it anew.
  **Reduced motion is the tokens' job alone, and a duration the page sets follows it too.** The
  `--bit-mot-duration*` tokens collapse under `prefers-reduced-motion` and `.bit-fam` (ForceAnimation)
  or an app withdrawing the `-reduced` tokens at `:root` restores them; a duration the page sets on a
  component - a public `--bit-<Component>-*-duration` variable, a duration parameter written inline as a
  private token - is read through `mot-scaled-duration(...)` (a delay through `mot-scaled-delay(...)`) from
  `Styles/functions.scss`, which scales it by `--bit-mot-duration-factor` (1, 0 under the query, restored
  with the rest), so it collapses and comes back with them. A component therefore writes **no
  `prefers-reduced-motion` query and no `.bit-fam` restore for a duration** - the per-component pair missed
  an app restoring the tokens at `:root` and had to be kept in step by hand. A JS-driven duration reads the
  same factor off its root (`BitSwiper.effectiveDuration`). What a duration cannot express stays a query of
  its own, guarded with `:not(.bit-fam):not(.bit-fam *)`: a placeholder loop that stops rather than slows
  (BitShimmer, BitTextShimmer, a skeleton), a `scroll-behavior`. `BitReducedMotionDurationContractTests`
  pins it for every stylesheet at once.
- **Opacity**: a disabled element that keeps its own colors dims with `$opa-dis`; text-bearing
  controls use the `$clr-*-dis` color tokens instead.
- **Density**: a size or inset measured in spacing units is never computed in a theme scope - one
  computed on `:root` is inherited as a length, so a density set lower down would never reach it. A
  preset declares its unitless `--bit-<token>-steps` and resets `--bit-<token>: initial`; the
  `theme-variables.scss` alias reads `var(--bit-<token>, calc(unit * density * var(--bit-<token>-steps)))`
  where a component uses it, and a value set for the token itself wins. A C# inline style that needs one
  reads it through a private property the component's stylesheet resolves from the alias (BitDialog's
  `--bit-dlg-dmw`), never as a bare `var(--bit-<token>)`. `BitThemeDensityAwareTokensTests` pins it
  against the compiled bundles.

The packaged Fluent 2, Material and Cupertino presets ship with **Bit.BlazorUI.Extras**
(`Bit.BlazorUI.Extras/Styles/Fluent2`, `.../Styles/Material`, `.../Styles/Cupertino`) as override-only
bundles (`_content/Bit.BlazorUI.Extras/styles/bit.blazorui.fluent2.css` / `...material.css` /
`...cupertino.css`, linked after the core stylesheet). They reach the core theming APIs through the
**preset extension point**, so an app uses one set of types for every preset: their names are
**extension members** on core's `BitThemePresets` / `BitThemeName` (`BitThemePresetsExtensions` /
`BitThemeNameExtensions` in Extras - container types nobody names, C# 14 `extension(T)` blocks), and
their first-paint surfaces are registered with `BitThemePresetRegistry` from
`BitExtraThemeRegistration`'s `[ModuleInitializer]`, which `BitThemeSurfaces` reads as a live view.
Reading `BitThemePresets.MaterialDark` is itself what loads the assembly and so what registers the
presets - as is calling `AddBitBlazorUIExtrasServices`, a method of that assembly, which is why it
makes no registration call of its own; an app that links a bundle but never touches Extras in C# can
call `BitExtraThemeRegistration.Register()`. An app declares its own preset with
`BitThemePresetRegistry.Register(new BitThemePreset { ... })` (`Remove` takes one back out of the
first-paint table - it does not drive `BitThemeSwitcher`, whose items are its own parameters).
**`Register` replaces and is the app's verb; a package uses `TryRegister`, which only fills gaps** -
it skips a name that is already registered or that the app has `Remove`d (removal is remembered) -
because a module initializer runs whenever the assembly happens to load, usually after `Program.cs`,
and must not undo an app's re-skin or removal. `BitThemeSwitcher` is the ready-made chrome for
picking between them.

The extension members are the form to reach for, but they cannot be everything, so **the plain
`BitExtraThemePresets` (`const`s) / `BitExtraThemeName` / `BitExtraThemeSurfaces` stay public and say
exactly the same things** - keep them in step, `BitThemePresetRegistryTests` pins that. Two reasons:
an extension member is a property, so it cannot be a `case` label, an attribute argument or a default
parameter value; and `extension(T)` needs C# 14 on the READING side too, so a consumer pinned to an
older `LangVersion` is handed `CS9202: Feature 'extensions' is not available in C# 12.0`. bit
Boilerplate's MAUI/Windows native code and host page (in bitfoundation/bitfabric) name the plain types for
that reason. Inside these projects either form compiles, because `Bit.Build.props` sets
`LangVersion=preview` (and the test csproj pins `14.0`). Their `colors.*.scss` palettes are GENERATED by the seed-derivation pipeline - regenerate with
the recipe each file's header documents, never hand-edit - while `tokens.*.scss` holds the
hand-written shape/size/typography/motion values (Fluent 2 also splits its per-scheme ambient/key
elevation into `shadows.fluent2-*.scss`). The theme tests read every packaged preset straight out of
the source tree beside the core stylesheets: the tests' `SourceFiles` (`ReadThemeStylesheet`,
`EnumerateThemeStylesheets`) addresses the Extras preset folders as siblings of `Fluent`.

A preset declares **nothing but `--bit-*` tokens** and never selects a component class. Needing to
restyle `.bit-<cmp>-*` from a preset is the signal that a design-system decision is missing from the
global token tier: add the token, let the component read it, and keep the preset a pure
`:root[bit-theme="..."]` block.

**A family alias a theme declares is declared again for an inline overlay, from the same mixin.** A
`BitThemeProvider` / `ApplyBitThemeAsync` writes only the primitives it was given, plus a
`bit-theme-overlay` attribute naming the alias groups those feed (`BitThemeMapper.FamilyAliasOverlayGroups`:
`radius`, `radius-control`, `shadow`, `tooltip`, `foreground`, the eight roles, `typography` - the dialog
title and field caption, built from any step of the type ramps - and `motion` - the plain `--bit-mot-*`
aliases of the `-full` sources `BitTheme.Motion` writes, built alike by every theme and so re-declared by one
zero-specificity rule of `motion.fluent.scss`, reading whether motion is reduced off the inherited
`--bit-mot-*-reduced` tokens that `.bit-fam` withdraws); every theme stylesheet
re-declares its OWN aliases of each group on that element through the `theme-overlay($group, $names)` mixin
of `Styles/theme-overlay.scss`, so the aliases follow the overlay as the active theme builds them - never the
core default under a preset that decided otherwise. So a group's declarations live in one mixin per theme
(`material-shadow-aliases`, `fluent-dark-shadow-aliases`, ...), included by the theme's main block and by its
overlay rule; a family alias added to a theme block without the overlay rule fails
`BitThemeFamilyAliasReSubstitutionTests` against the compiled bundles. A group's mixin carries every alias
any theme re-declares for that group, literals included, and the core one in `family-tokens.scss` carries
them all: the bare-`:root` document theme's overlay rule also matches inside a scoped region of another theme,
where only the core rule's scoped twins outrank it, so an alias the core rule leaves out carries the document
theme's recipe into the region (the same test fails on one). Every NAMED selector of the mixin - the document's
`:root[bit-theme="x"]` one and the scoped twins - also steps aside for any region of another theme nearer to the
overlay (`theme-overlay-nearest`, a `:where(:not(...))` of zero specificity), so nested regions hand an overlay
the NEAREST region's recipe rather than the later bundle's or the heavier selector's. A
new input a theme builds an alias from is a new entry in the group table - in C# and in its twin
`FAMILY_ALIAS_OVERLAY_GROUPS` in `BitTheme.ts`, from which the client's `applyTheme` derives the attribute
itself (the tests pin the two to each other, and every token an overlay rule reads to the inputs of its
groups) - and a new group is a row in that table, a rule in `family-tokens.scss` and a rule per theme that
decides it.

A component's own `--bit-<Component>-*` properties (the public surface its demo page documents as
`componentCssVariables`) are read off its root **with a fallback and never declared**, so they
inherit. A component whose popup is rendered outside that root - a callout, a menu, a panel - renders
it as a SIBLING of the root, and the callout JS reparents it to the body while it is open. So
`Callouts.moveCalloutToBody` never moves the popup on its own: it moves it into a chain of
`display: contents` copies of every ancestor it is leaving (same tag for plain structural elements,
the consumer's classes plus `bit-fam` and `bit-css-*`, inline style, CSS-isolation scopes, `bit-*` and
theme-scoping `data-*theme` / `-scheme` / `-mode` attributes, `dir`, `lang`; kept in step by a
`MutationObserver` while it is open), plus one link for the root, named by the `rootId` argument of
`BitCalloutToggleCallout`, that carries only what the consumer meant for the popup too: the custom
properties of its inline style, `bit-fam`, `bit-theme`, the theme-scoping `data-*` attributes,
CSS-isolation scopes, `dir`, `lang`. That link is built even when the popup is rendered straight into
the body. A variable set on `:root`, on an ancestor's `Style` or class, or on the `Style` /
`Styles.Root` of one instance - and a `BitThemeProvider` or `[bit-theme]` scope around it - therefore
reaches the popup the way it reaches the root, and still follows the theme while it is open. A style
of a passing state of the root (`Styles.Focused`, `Styles.Toggled`) does not: while it is applied the
root renders the style it has without it as `data-bit-popup-style` (`GetPopupStyle`), and a link copies
that instead, so the popup never flips as the focus moves between the field and the popup. What
identifies an element or makes it act is never copied (id, role, aria-*, other `data-*`, the state
`:hover` / `:focus-within` match), so a variable set through such a selector does not reach the popup.
Nor are the library's component classes, which its scripts find elements by with `closest()` (so a
popup that needs its own color and size classes, like the TimePicker's, declares them itself), nor any
class of the root: the root is not an ancestor of the popup, and a link carrying its `Class` would let
the consumer's rules for the field's subtree match the popup (use `Classes.Callout`). Another callout's
relocated popup, when an inner one is opened from it, is copied for its classes alone - never its inline
style, which holds that callout's own placement and the sizing its parameters write (a DropMenu's `Width`
as `--bit-DropMenu-callout-width`), and which an inner popup of the same kind would read as its own; a
component that writes private sizing variables onto its popup still resets them in that popup's own rule
(`.bit-clo-cal`), since a closed inner popup sits under the outer one in the page too. The flip side of
copying an ancestor's classes is deliberate, as the same classes are what carry a class-declared
variable, an inherited text style or a `::deep` rule into the popup: a page's descendant selectors
(`.card div`) match the popup again, as they would in place, so `general.scss` pins only the relocated
parts' `position: fixed`; and an app's `closest('.its-class')` from inside the popup finds the inert copy
rather than nothing. A responsive panel stays in its chain until its exit transition has run. Such a
component resolves its variables in one mixin that both the root and the popup include, and copies
nothing in C#: a popup's open call passes `rootId: _Id`, except one opened from inside another popup,
which inherits through that one's chain, and the TimePicker's, which is rendered INSIDE its root and so
inherits it as an ancestor. The exceptions are parts that sit beside the root but are never relocated -
the calendar of a `Standalone` date picker or date range picker, the dial of a `Standalone` circular time
picker - which get no chain, so they still have the public declarations of `Style` / `Styles.Root`
copied onto them (`BitPublicCssVariables`, `GetStandaloneStyles` / `GetCalloutStyle`).

**A public variable set on an instance reaches every instance nested inside it, and that is the rule.**
The public variables are the cascading tier: `:root`, a `[bit-theme]` scope, an ancestor and one
instance's `Style` all set them the same way, so a Card in a Card, an Element in an Element, a Text in a
Text inherits the outer one's value like any inherited property. Neither way of stopping that is used:
re-declaring them at the component boundary (`.bit-x .bit-x { --bit-X-foo: initial; }`) or registering
them with `@property { inherits: false; }` cuts off `:root` and every ancestor along with the outer
instance, and so global theming with it - `inherits: false` is for private variables only (BitIcon's
`--bit-ico-*`, `--bit-focus-ring-own`, `--bit-stk-zin`). What is meant for one instance alone goes through
the per-instance tier: a parameter (published as a private variable the root resets, below), which never
inherits, or the real property on `Style` / `Styles.X` / `Classes.X`, which stays on that one instance only
when the property itself does not inherit - `Style="opacity: 1"` keeps one disabled BitElement undimmed
without reaching a disabled one inside it, where `--bit-Element-disabled-opacity: 1` would reach both, while
an inherited property (`color`, `font-family`, `line-height`) set there reaches the nested instances that do
not set it themselves, exactly as the variable would. The docs say so where it matters: a stylesheet header
or demo page says a value on an instance's `Style` restyles "that one alone" only for a component that
cannot contain another of its kind; a nestable one says the value also reaches the instances inside it;
and a `componentCssVariables` row whose typical value means "for me only" (a `disabled-opacity` of 1, a
Grid's column count) names the per-instance way.

**A parameter written on the component wins over the public variable that restyles what it sets** -
the variables restyle the default, never a choice, so `:root { --bit-Badge-background: gray }` leaves
`<BitBadge Color="BitColor.Error">` red. Three things make that hold:

- **An unset parameter publishes nothing.** The `_ =>` arm of a `Color` / `Size` / `Shape` switch is
  `string.Empty`, and a value parameter (`Height`, `Gap`) writes no inline property while it is null: a
  class that always carried the default would be indistinguishable from one that was asked for. A value
  from a `BitParams` ancestor counts as set.
- **The root rule resets what those classes publish**, so an instance nested in another one's content
  never inherits the outer one's choice; the classes come later in the file at the same weight and still
  win on the root that carries them. The reset is never written by hand: one list per component,
  `$bdg-private-properties: clr, clr-txt, ...;`, declared above the rule, drives it with
  `@each $name in $bdg-private-properties { --bit-bdg-#{$name}: initial; }`, so a new private variable is
  one name added to the list. A component writing the same variables on a sibling of its root (a callout)
  keeps a second list for it (`$srb-cal-private-properties`).
- **Every read ranks private, then public, then default**:
  `var(--bit-bdg-clr, var(--bit-Badge-background, #{$clr-pri}))`, never
  `var(--bit-Badge-background, var(--bit-bdg-clr))` - the last fallback being the token the unset
  parameter stands for (the primary role, the medium size). A state the component is in (disabled, a
  dot) is read before all three, as before.

What a parameter does not paint stays the variable's: the transparent background of an Outline badge is
the Variant's recipe rather than the Color's, so `--bit-Badge-background` still fills it under an
explicit `Color`. The demo page's `componentCssVariables` row says which parameter wins over each
variable ("The Color parameter wins over it."), and the stylesheet test pins the order - no
`var(--bit-<Component>-..., var(--bit-<prefix>-` left where the private one is a parameter's, plus the
resets on the root. `BitBadge` and `BitShimmer` are the reference implementations. Every private property a
role or size class publishes, or the component writes into an inline style, has to be declared again by the
component's own rules - in its list, or by the root rule at the default the unset parameter stands for;
`BitComponentPrivatePropertyResetTests` fails on one that is not, on a list no `@each` resets, and on a listed
name nothing uses any more, for every stylesheet at once - a component that never had a list included. What a
class publishes counts as reset only by the rules of the element it lands on (a callout's list resets nothing
on the root), and a name the C# puts together (`$"--bit-stc-ai{suffix}"`) stands for every name of the
stylesheet it can spell, so a helper that writes one variable is handed its whole name
(`GetVar("--bit-grd-span", ...)`). `SourceFiles.GetPrivatePropertyLists` is the one reader of the lists, and a
strict one: two names with no comma between them fail there, since Sass compiles them to one name holding a
space, which the browser drops. A variant rule giving one slot the value `initial`
(`.bit-drm-otl { --bit-drm-rst-bg: initial; }`) is a value, not a reset, and stays written out.

The lists reset with `initial`, which every private variable gets. Registering one as
`@property { syntax: "*"; inherits: false; }` (no `initial-value`, so the guaranteed-invalid value sends every
`var()` of it to its fallback) goes further and keeps an ancestor's value away from the root altogether - but a
variable that does not inherit cannot be read by the parts inside the root that sets it. So the line is drawn per
variable, not per component:

- **Read only by the root itself** (its shadow, its border width): registered as well as reset. The component
  keeps a second list of those names - `$crd-root-only-properties` beside `$crd-private-properties` - and
  registers it with `@each $name in $... { @property --bit-xxx-#{$name} { ... } }`; every name stays in the
  private list too, whose `initial` reset is the fallback for a browser without `@property`. `BitIcon`
  registers its whole list, since nothing inside an icon reads its variables.
- **Read by a descendant** (a card's title size, its image height, its inset; a badge's offsets, which its
  positioned indicator reads off the root): never registered, only reset - registering one would cut its own
  parts off from it.

A name moves to the root-only list only once no selector reading it matches anything but the root.

**A variant reads its own tier of the public variables ahead of the shared one.** Filled, outlined and text
looks are styled apart by nearly every design system, so a variable all three read cannot re-skin one of them
from `:root` without the others: a neutral hairline for outline buttons would ring every filled one too. So every
public variable a component reads in the rules of one variant has a twin for it - `--bit-<Component>-fill-X`,
`-outline-X`, `-text-X`, whatever the variant class is called (`bit-drm-tex`, `bit-crd-vot`) - read right ahead
of it there and falling back to it at once:
`var(--bit-btn-clr, var(--bit-Button-outline-border-color, var(--bit-Button-border-color, <default>)))`. The
twin sits between the private variable a parameter publishes and the shared one, so an explicit `Color` still
wins over both; a chain falling back from one public variable to another (hover to rest) puts the twin ahead of
each. A part with a variant axis of its own names its twins the same way (`--bit-TagsInput-outline-tag-background`).
A rule of two variants, or of none (the root, a mixin body), never reads a shared variable that has twins - it
is split per variant, or the literal `var()` chain is passed into the mixin from each variant's rule, since a
name put together with Sass interpolation is invisible to the contract tests. A variable whose meaning is the
same in every variant - a role input the variants all derive from (`--bit-FileInput-color`) - is no variant's
and stays shared; one that a variant rule reads all the same (`--bit-Card-border-width`, the one rule every card
draws whoever asks for it) is named in the test's `SharedByEveryLook`, never hidden from it behind a Sass variable.
A component whose unset `Variant` renders no class (`BitDropMenu`) owns a fourth look in its root rules: each
variant hands its twins in through a private slot the root reads ahead of the shared variable
(`var(--bit-drm-rst-brd-p, var(--bit-DropMenu-border-color, ...))`), and the test's `RootOwnsTheUnsetLook` names it. `BitButton` is the reference; `BitComponentVariantVariablesContractTests` fails on a variant
read without its twin, a twin not falling back to its shared variable, and a shared rule reading one with
twins, for every stylesheet at once (the variant classes are read off the `BitVariant` arms of the C#).
The tier must not take away what the shared variable could do before it:

- **Resolve a twin on the element that paints it, never on the root.** A private slot a variant computes
  (`--bit-chg-card-bg`, `--bit-otp-bg`, `--bit-mnb-hov-bg`) is fixed where it is declared, so one declared on the
  root is out of reach of a variable set on a part's own style (an item's `Style`, `Styles.Input`,
  `Styles.ChevronDownButton`). Declare it on the part (`.bit-otp-otl .bit-otp-inp`), or on the root and each part
  that reads it (`.bit-mnb-fil, .bit-mnb-fil > .bit-mnb-opb, ...`).
- **A variant qualifier adds no weight to a part's rule.** A single class an app hands a part through `Class` /
  `Classes` outweighed the shared rule and must keep doing so: qualify with `:where(.bit-x-fil)`, never a second
  class. Nor does it go through the markup with a child combinator - an app may wrap a part (an option in a tooltip's
  anchor); a part that needs its variant renders a class of its own for it (BitButtonGroup's `bit-btg-ifl`).
- **A rule matching parts of more than one variant reads no tier.** BitTimeline's Text plate also matches an item
  that overrides its variant, so it reads what the item's own variant resolved (`--bit-tln-dot-ico-clr-bg`).
- **FixedColor fixes the variant's on-color**: a Fill button's resting foreground, an Outline or Text one's hover
  foreground - never `--bit-X-outline-color` / `-text-color`, which is the role's color and vanishes on the hover fill.
  `--bit-X-fixed-color` (and its twins) is read ahead of it, so a theme's hover color need not recolor the fixed ones.

`BitVariantVariablesBrowserTests` (`Tests/Performance`, `/regression/variant-variables`) checks every twin of these
components in every engine - its own variant alone, the shared one through it, the twin winning - and each rule above.

**A state moves a variable, never the paint.** A `:hover` / `:active` / `:focus*` rule outranks the single class
an app hands a part through `Class` / `Classes`, so one that set `color`, `background`, `border-color`, `fill`
or `stroke` itself would take the part back exactly while the user is pointing at it. The state rule keeps its
selector and assigns a private variable instead (`--bit-acb-sbg: <the hover value>`); the part's own base rule
resets it (`initial`, so a nested instance never inherits an outer one's hover) and the rule at rest paints from
it with the rest value as the fallback (`background-color: var(--bit-acb-sbg, <rest value>)`). Both sit on the
element that is painted, never an ancestor. Still painting directly, by design: a disabled state (read before
anything else), `@media (forced-colors: active)` blocks, the browser's `::-webkit-scrollbar` parts, and the
controls BitMap's providers draw (their own stylesheets, loaded later, paint those states at the same weight).
`BitSplitter` is the reference; `BitComponentStatePaintTests` fails on a state that paints, for every stylesheet
at once.

A component that renders a core one and wants a default other than the core one's (BitMessageBox's neutral
buttons) never passes it as the parameter, which would make it a choice that outranks an app's variables. It
leaves the parameter unset and adds the core component's host-default class instead (`bit-btn-dft-<role>`,
`bit-tag-dft-<role>`, `bit-mnb-dft-<role>`), read after the public variables as the last fallback. A quiet button drawn in the **Fill**
variant (BitAiEmptyState's suggestions) needs more, since the fill an app gives its primary buttons would make it one of
them: next to the host-default class it carries a class of the component's own, held in `:where()`, with
`quiet-button-colors` (`Styles/functions.scss`), which reads its colors from public variables of the component instead of the `--bit-Button-*` ones.

Adding a preset means touching all of: its `Styles/<Name>/` folder and bundle entry point,
`Bit.BlazorUI.Extras/compilerconfig.json` and the csproj `BuildCss` target, `BitExtraThemePresets`,
`BitExtraThemeName` and the two extension containers (`BitThemePresetsExtensions` /
`BitThemeNameExtensions`),
`BitExtraThemeRegistration` (the surfaces), `BitThemeSwitcher.DefaultDesignSystems`, the tests' `SourceFiles.ExtrasPresetFolders`
and the palette/derivation test `DataRow`s, the demo host pages
(`Demo/Bit.BlazorUI.Demo.Server/Components/App.razor`, the MAUI `index.html`), `ScssCompilerService`,
its `theme-overlay` rules for every family alias group it declares, and the ThemingPage docs.

Adding a global token means touching all of: `theme-variables.scss` (the `$` alias), the package's
`scss/_bit-css-variables.scss` (the `$bit-*` variable an app's own Sass imports, read the way the `$` alias reads it), a
`Styles/Fluent/*.scss` default (or `family-tokens.scss` for an alias), the `BitTheme` model class,
`BitCss.var.cs`, `BitThemeMapper` (`MapToCssVariables`, `Merge`, `Normalize*`),
`BitThemeSerialization.EnsureNestedObjects` for a new branch, and the ThemingPage docs; the theme
contract tests in `Tests/Bit.BlazorUI.Tests/Utils/Theme` fail on any drift between them.
