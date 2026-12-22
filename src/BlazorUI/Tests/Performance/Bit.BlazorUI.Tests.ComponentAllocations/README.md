# Component allocation benchmark

This console benchmark measures what it costs a page to have many instances of a component: the bytes allocated
and the time taken to create and first render them, the bytes they keep alive while they are on the page, and the
bytes and time of rendering them again with a new `Class` and `Style`, which resets both builders so every instance
builds its class and style strings again. It was written to measure the class and style builders
(`ElementAttributeBuilder`, `BitCssParts`), but the numbers are those of the whole component.

Each sample renders `--instances` copies of one component side by side under a renderer of its own
(`BenchRenderer`), which runs the full lifecycle - parameters, `OnInitialized`, the render tree, the diff and
`OnAfterRender` - and sends the batches nowhere. Interop calls are answered at once with default values
(`NullJsRuntime`), so nothing here is a browser's cost. The components and the parameters each gets are listed in
`Scenario.cs`.

- **Create: allocated** - managed bytes allocated by the process while the instances are created and first
  rendered, per instance. This includes the renderer's own buffers, which grow the same for every revision.
- **Create: retained** - the bytes a full blocking collection still finds alive once they are rendered, per instance:
  what a page holds for as long as they are on it.
- **Rebuild: allocated / time** - rendering all of them again with a new `Class` and `Style`.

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
write every median as JSON, and component names (`BitButton BitStack`) or group names (`items`, `extras`, below) to run
only those. With no names it runs the 22 leaf components of `Scenario.cs`, exactly as before the groups were added.

`--params` renders the instances inside a `BitParams` holding one params object of every params type of the core package
(`ParamsSet.cs`), the way an app's global one does, and adds two measures of what a change to it costs, the host
rendering the `BitParams` again with its content the very same fragment, so the change reaches the instances through
what the `BitParams` cascades alone:

- **Other params: allocated / time** - the params object of a component the page does not render changes, which no
  instance needs to render again for.
- **Own params: allocated / time** - the params object the instances read changes, which every one of them renders
  again for.

It measures the components whose params type is one of those: a scenario of a generic or an Extras component stops the
run with a message saying so.

## Item and Extras scenarios

Two groups of heavier scenarios run only when they, or their group, are named:

- **`items`** (`ItemScenarios.cs`): `BitDropdown[200]` (closed, one item selected), `BitNav[200]` and
  `BitChoiceGroup[200]`, each instance with the same list of 200 items. The rebuild pass hands every instance that list
  again with a new `Class` and `Style`, which is a parent re-render over the same items.
- **`extras`** (`ExtrasScenarios.cs`): `BitDataGrid[200x6]` (200 rows, 6 `Field` columns, the same `Items` in the
  rebuild pass, so a parent re-render with the same items) and `BitChart[line 3000]` (a line chart of 3,000 points, which
  recomputes its whole scene in every parameter pass). These need `Bit.BlazorUI.Extras`, which the harness references
  through `BlazorUIExtrasProject` (below), and run with its services registered.

They are far heavier per instance than a button, so each group has an instance count of its own - 50 for `items`, 10
for `extras` - and a row run with a count other than the run's says so (`BitNav[200] (x50)`). The figures are still per
instance, so per 200 items, per grid or per chart. `--instances N` sets the count of every scenario of the run.

```powershell
dotnet bin/Release/net11.0/Bit.BlazorUI.Tests.ComponentAllocations.dll items
dotnet bin/Release/net11.0/Bit.BlazorUI.Tests.ComponentAllocations.dll extras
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

`BlazorUIProject` points the harness at the core project of another checkout, and `BlazorUIExtrasProject` at its
Extras project, so both revisions are measured by the same harness. Point both at the same checkout: the Extras project
references the core one beside it. Check the baseline out in a worktree outside this one, build each into a folder of
its own, and run them one after the other, alternating the order:

```powershell
git worktree add --detach C:/outside-checkout/baseline develop
dotnet build -c Release -p:GeneratePackageOnBuild=false -p:BlazorUIProject=C:/outside-checkout/baseline/src/BlazorUI/Bit.BlazorUI/Bit.BlazorUI.csproj -p:BlazorUIExtrasProject=C:/outside-checkout/baseline/src/BlazorUI/Bit.BlazorUI.Extras/Bit.BlazorUI.Extras.csproj -o C:/outside-checkout/bench-baseline
dotnet build -c Release -p:GeneratePackageOnBuild=false -o C:/outside-checkout/bench-after

dotnet C:/outside-checkout/bench-baseline/Bit.BlazorUI.Tests.ComponentAllocations.dll --json C:/outside-checkout/baseline-1.json
dotnet C:/outside-checkout/bench-after/Bit.BlazorUI.Tests.ComponentAllocations.dll --json C:/outside-checkout/after-1.json
dotnet C:/outside-checkout/bench-after/Bit.BlazorUI.Tests.ComponentAllocations.dll --json C:/outside-checkout/after-2.json
dotnet C:/outside-checkout/bench-baseline/Bit.BlazorUI.Tests.ComponentAllocations.dll --json C:/outside-checkout/baseline-2.json

git worktree remove C:/outside-checkout/baseline
```

The first line of the output names the assembly that was measured; check that the two runs name different ones.
The harness only uses what both revisions have - the components of `Scenario.cs`, `ItemScenarios.cs` and
`ExtrasScenarios.cs` and their parameters, and for `micro` the internal `ObjectExtensions.GetValueFromProperty` - so
a baseline that lacks a component or a parameter fails for that component alone and needs it taken out of the list.
