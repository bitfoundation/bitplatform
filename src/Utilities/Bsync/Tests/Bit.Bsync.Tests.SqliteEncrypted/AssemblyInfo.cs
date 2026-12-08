using Microsoft.VisualStudio.TestTools.UnitTesting;

// Microsoft.Data.Sqlite's connection pools are process-wide, and several tests clear or inspect them.
[assembly: DoNotParallelize]
