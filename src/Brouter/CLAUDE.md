# bit Brouter

Guidance for the bit Brouter library (`Bit.Brouter`, `Bit.Brouter.Generators`), its demo, samples and tests. Coding style
comes from the `.editorconfig` at the root of the `src` folder ([../CLAUDE.md](../CLAUDE.md)).

## Never `[EditorRequired]`

**`[EditorRequired]` is prohibited in this repo**, on every parameter of every component: the library, its demo,
samples, tests and test hosts alike, public and internal components the same.

- **No parameter is required.** A component works with any of its parameters left out, the way an HTML element works
  with any of its attributes left out: a parameter without which there is nothing to show makes the component render
  nothing (or its empty state), never a warning in the app's build (`RZ2012`, which fails an app that treats warnings
  as errors).
- **What a parameter needs to be useful goes into its doc comment**, not into an attribute, and no test asserts that a
  parameter carries `[EditorRequired]`. The MCP server's API catalog has no "required" flag for parameters either.
