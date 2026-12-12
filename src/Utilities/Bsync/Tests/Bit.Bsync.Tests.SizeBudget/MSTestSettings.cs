using Microsoft.VisualStudio.TestTools.UnitTesting;

// The probes are published one at a time: WebAssembly publishes are memory-hungry, and they share the libraries' outputs.
[assembly: DoNotParallelize]
