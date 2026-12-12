using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Engines;
using BenchmarkDotNet.Running;
using Bit.Bsync;

internal static class SqliteConnectionPools
{
    public static void ReleaseAll(string directory)
    {
        foreach (var file in Directory.EnumerateFiles(directory, "*.db"))
        {
            BsyncSqliteStorePool.Release(file);
        }
    }
}
