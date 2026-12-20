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

Options: `--instances N` (default 1000), `--samples N` (15), `--warmups N` (5), `--params`, `--json <path>` to also write
every median as JSON, and component names (`BitButton BitStack`) to run only those.

`--params` renders the instances inside a `BitParams` holding one params object of every params type of the core package
(`ParamsSet.cs`), the way an app's global one does, and adds two measures of what a change to it costs, the host
rendering the `BitParams` again with its content the very same fragment, so the change reaches the instances through
what the `BitParams` cascades alone:

- **Other params: allocated / time** - the params object of a component the page does not render changes, which no
  instance needs to render again for.
- **Own params: allocated / time** - the params object the instances read changes, which every one of them renders
  again for.

## Comparing two revisions

`BlazorUIProject` points the harness at the core project of another checkout, so both revisions are measured by the
same harness. Check the baseline out in a worktree outside this one, build each into a folder of its own, and run them
one after the other, alternating the order:

```powershell
git worktree add --detach C:/outside-checkout/baseline develop
dotnet build -c Release -p:GeneratePackageOnBuild=false -p:BlazorUIProject=C:/outside-checkout/baseline/src/BlazorUI/Bit.BlazorUI/Bit.BlazorUI.csproj -o C:/outside-checkout/bench-baseline
dotnet build -c Release -p:GeneratePackageOnBuild=false -o C:/outside-checkout/bench-after

dotnet C:/outside-checkout/bench-baseline/Bit.BlazorUI.Tests.ComponentAllocations.dll --json C:/outside-checkout/baseline-1.json
dotnet C:/outside-checkout/bench-after/Bit.BlazorUI.Tests.ComponentAllocations.dll --json C:/outside-checkout/after-1.json
dotnet C:/outside-checkout/bench-after/Bit.BlazorUI.Tests.ComponentAllocations.dll --json C:/outside-checkout/after-2.json
dotnet C:/outside-checkout/bench-baseline/Bit.BlazorUI.Tests.ComponentAllocations.dll --json C:/outside-checkout/baseline-2.json

git worktree remove C:/outside-checkout/baseline
```

The first line of the output names the assembly that was measured; check that the two runs name different ones.
The harness only uses what both revisions have (the components of `Scenario.cs` and their parameters), so a baseline
that lacks a component or a parameter fails for that component alone and needs it taken out of the list.
