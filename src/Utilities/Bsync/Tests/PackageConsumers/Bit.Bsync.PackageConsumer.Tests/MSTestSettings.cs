using Microsoft.VisualStudio.TestTools.UnitTesting;

// Test classes run in parallel, as they did under xunit; classes that share process-wide state are [DoNotParallelize].
[assembly: Parallelize(Scope = ExecutionScope.ClassLevel)]
