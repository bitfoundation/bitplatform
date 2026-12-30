# Component allocation benchmark

This console benchmark measures what it costs a page to have many instances of a component: the bytes allocated
and the time taken to create and first render them, the bytes they keep alive while they are on the page, and the
bytes and time of rendering them again with a new `Class` and `Style`, which resets both builders so every instance
builds its class and style strings again. It was written to measure the class and style builders
(`ElementAttributeBuilder`, `BitCssParts`), but the numbers are those of the whole component.

Each sample renders `--instances` copies of one component side by side under a renderer of its own
(`BenchRenderer`), which runs the full lifecycle - parameters, `OnInitialized`, the render tree, the diff and
`OnAfterRender` - and sends the batches nowhere. Interop calls are answered at once with default values
(`NullJsRuntime`), so nothing here is a browser's cost, and a component that renders more once the browser has measured
it (a virtualized list, a map, an editor) is measured only as far as it gets without one. The components and the
parameters each gets are listed in `Scenario.cs` and the files of the groups below.

- **Create: allocated** - managed bytes allocated by the process while the instances are created and first
  rendered, per instance. This includes the renderer's own buffers, which grow the same for every revision.
- **Create: retained** - the bytes a full blocking collection still finds alive once they are rendered, per instance:
  what a page holds for as long as they are on it.
- **Rebuild: allocated / time** - rendering all of them again with a new `Class` and `Style`. It is the first render after the
  creation, so a part that was rendered once until then allocates the second of the two buffers Blazor keeps for it here,
  and one that was rendered twice while it was created does not.

Every value is the median of the samples, per instance. The allocation figures are exact and repeat to within a
percent between runs. The times are a rough guide only: one process, no pinning, a first render of a thousand
instances, and run-to-run spreads of tens of percent are normal. Do not read a timing difference that a repeated,
alternated run does not confirm. This is a manual diagnostic, with no assertions and no place in CI.

Build and run from this directory, where `src/global.json` selects the repository SDK:

```powershell
dotnet build -c Release -p:GeneratePackageOnBuild=false
dotnet bin/Release/net11.0/Bit.BlazorUI.Tests.ComponentAllocations.dll
```

Options: `--instances N` (default 1000), `--samples N` (15), `--warmups N` (5), `--params` (below), `--json <path>` to also
write every median as JSON, and component names (`BitButton BitStack`) or group names (`core`, `items`, `extras`, `ai`,
below) to run only those. With no names it runs the 22 leaf components of `Scenario.cs`, exactly as before the groups
were added.

`coverage` lists the public components of the three packages that no scenario renders directly, which is what to add when
a component is new:

```powershell
dotnet bin/Release/net11.0/Bit.BlazorUI.Tests.ComponentAllocations.dll coverage
```

`--params` renders the instances inside a `BitParams` holding one params object of every params type of the core package
(`ParamsSet.cs`), the way an app's global one does, and adds two measures of what a change to it costs, the host
rendering the `BitParams` again with its content the very same fragment, so the change reaches the instances through
what the `BitParams` cascades alone:

- **Other params: allocated / time** - the params object of a component the page does not render changes, which no
  instance needs to render again for.
- **Own params: allocated / time** - the params object the instances read changes, which every one of them renders
  again for.

It measures the components whose params type is one of those: a scenario of a generic, an Extras or an AI component stops
the run with a message saying so.

## The groups

Four groups of scenarios run only when they, or their group, are named:

- **`core`** (`CoreScenarios.cs`): the other components of the core package, from the pickers to the layout parts. The
  ones that open something are measured closed and, where what opens is the cost, open as well (`BitDatePicker[open]`).
- **`items`** (`ItemScenarios.cs`): `BitDropdown[200]` (closed, one item selected), `BitNav[200]`,
  `BitChoiceGroup[200]`, `BitListBox[200]`, `BitTimeline[200]` and `BitBasicList[200]`, each instance with the same list of
  200 items, and the ones a page shows a handful of items in, with 10 (`BitMenuButton[10]`). The rebuild pass hands every
  instance that list again with a new `Class` and `Style`, which is a parent re-render over the same items.
- **`extras`** (`ExtrasScenarios.cs`): `BitDataGrid[200x6]` (200 rows, 6 `Field` columns, the same `Items` in the
  rebuild pass, so a parent re-render with the same items) and `BitChart[line 3000]` (a line chart of 3,000 points,
  whose scene is kept through the rebuild pass: the same `Data`, `Type` and `Options` draw the same scene, so only a
  parent that builds one of them inline has it recomputed), the same grid with a filter tree of 10 conditions that keeps every
  row (`BitDataGrid[200x6, advanced filter]`), then the other components of the package. These need
  `Bit.BlazorUI.Extras`, which the harness references through `BlazorUIExtrasProject` (below), and run with its services
  registered.
- **`ai`** (`AiScenarios.cs`): the components of `Bit.BlazorUI.AI` over finished content - a message, a tool call, a chat
  of 20 messages - and none of the streaming, which `BitAiChatBrowserTests` of the browser suite measures. The harness
  references the package through `BlazorUIAIProject` (below).

Many are far heavier per instance than a button, so they have instance counts of their own - 200 for `core`, 50 for
`items`, 10 or 100 for `extras` and `ai` - and a row run with a count other than the run's says so
(`BitNav[200] (x50)`). The figures are still per instance, so per 200 items, per grid or per chart. `--instances N` sets
the count of every scenario of the run. The fewer the instances, the rougher the times.

```powershell
dotnet bin/Release/net11.0/Bit.BlazorUI.Tests.ComponentAllocations.dll core items
dotnet bin/Release/net11.0/Bit.BlazorUI.Tests.ComponentAllocations.dll extras ai
dotnet bin/Release/net11.0/Bit.BlazorUI.Tests.ComponentAllocations.dll BitDropdown[200] BitButton
```

## Micro-benchmarks

`micro` runs the micro-benchmarks of `MicroBenchmarks.cs` instead of the scenarios:

- reading an item's property by name through `ObjectExtensions.GetValueFromProperty` (internal to Bit.BlazorUI, called
  through a delegate to it) and through the internal `GetValue` of a `BitNameSelectorPair` - what the components call,
  over the typed getter it makes once for the item's type - against a getter compiled from an expression (typed, and
  returning `object` as a cache of getters per type and name would) and a direct lambda - for a `string` property and a
  `bool` one;
- one parameter pass of `BitButton` through its generated `SetParametersAsync`: five parameters (`Class`, `Style`,
  `ChildContent`, `Title`, `IconName`) handed to an attached instance, with `Class` changing between calls and with
  nothing changing, against a plain `ComponentBase` with the same five parameters (the framework's reflection-based
  pass). Each call includes the render the pass causes, as it does in an app.

```powershell
dotnet bin/Release/net11.0/Bit.BlazorUI.Tests.ComponentAllocations.dll micro [--iterations N] [--rounds N]
```

It is a Stopwatch loop rather than BenchmarkDotNet, which builds and runs a project of its own per benchmark and would
build the library again beside the harness. Each benchmark runs a warm-up round and then `--rounds` rounds (default 9)
of `--iterations` calls (default 1,000,000 for the getters, a fiftieth of that for the parameter passes) on one thread,
and reports the median time and bytes allocated per call. The allocations (`GC.GetAllocatedBytesForCurrentThread`) are
exact; the times are a guide, as above. They run on CoreCLR: the WebAssembly interpreter can rank them differently.

## Comparing two revisions

`BlazorUIProject` points the harness at the core project of another checkout, `BlazorUIExtrasProject` at its Extras
project and `BlazorUIAIProject` at its AI one, so both revisions are measured by the same harness. Point all three at the
same checkout: the other two reference the core one beside them. Check the baseline out in a worktree outside this one, build each into a folder of
its own, and run them one after the other, alternating the order:

```powershell
git worktree add --detach C:/outside-checkout/baseline develop
dotnet build -c Release -p:GeneratePackageOnBuild=false -p:BlazorUIProject=C:/outside-checkout/baseline/src/BlazorUI/Bit.BlazorUI/Bit.BlazorUI.csproj -p:BlazorUIExtrasProject=C:/outside-checkout/baseline/src/BlazorUI/Bit.BlazorUI.Extras/Bit.BlazorUI.Extras.csproj -p:BlazorUIAIProject=C:/outside-checkout/baseline/src/BlazorUI/Bit.BlazorUI.AI/Bit.BlazorUI.AI/Bit.BlazorUI.AI.csproj -o C:/outside-checkout/bench-baseline
dotnet build -c Release -p:GeneratePackageOnBuild=false -o C:/outside-checkout/bench-after

dotnet C:/outside-checkout/bench-baseline/Bit.BlazorUI.Tests.ComponentAllocations.dll --json C:/outside-checkout/baseline-1.json
dotnet C:/outside-checkout/bench-after/Bit.BlazorUI.Tests.ComponentAllocations.dll --json C:/outside-checkout/after-1.json
dotnet C:/outside-checkout/bench-after/Bit.BlazorUI.Tests.ComponentAllocations.dll --json C:/outside-checkout/after-2.json
dotnet C:/outside-checkout/bench-baseline/Bit.BlazorUI.Tests.ComponentAllocations.dll --json C:/outside-checkout/baseline-2.json

git worktree remove C:/outside-checkout/baseline
```

The first line of the output names the assembly that was measured; check that the two runs name different ones.
The harness only uses what both revisions have - the components of `Scenario.cs` and the files of the groups and their
parameters, and for `micro` the internal `ObjectExtensions.GetValueFromProperty` - so
a baseline that lacks a component or a parameter fails for that component alone and needs it taken out of the list.
